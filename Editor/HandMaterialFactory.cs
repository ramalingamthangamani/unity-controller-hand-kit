using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ControllerHandKit.EditorTools
{
    /// <summary>
    /// Creates and updates the kit's own hand material from a <see cref="HandVisualStyleProfile"/>.
    ///
    /// ⚠ THE MATERIAL HAS TO BE A KIT ASSET, AND THIS IS THE WHOLE REASON THIS FILE EXISTS. The
    /// hand material that ships with an XR SDK lives under <c>Library/PackageCache</c>, which Unity
    /// regenerates on reimport: every edit made there is thrown away, with no warning, usually on
    /// the machine of whoever pulls the project next. It looks like the recolour "didn't save".
    ///
    /// ⚠ IT MUST KEEP THE SDK'S OWN HAND SHADER, resolved by name from the installed package —
    /// never a copy of the shader file, and never a swap to a standard lit shader. The hand shader
    /// is what draws the wrist fade, the outline and the finger glow, and it already has explicit
    /// forward passes for the scriptable pipeline. Swapping it produces a hand that renders and is
    /// wrong in a dozen small ways nobody can name.
    ///
    /// Idempotent by construction: an existing material at the path is UPDATED in place, so the
    /// GUID survives and every scene reference to it keeps working. Re-running the menu item is
    /// always safe and never leaves a second copy behind.
    /// </summary>
    public static class HandMaterialFactory
    {
        /// <summary>
        /// Hand shader names to try, best first.
        ///
        /// A list rather than a constant because the shader is the one thing here that belongs to
        /// somebody else's package: the name has moved between SDK versions, and a hard-coded
        /// single name turns a working project into a refusal after a package update. Refusing
        /// loudly is still the right answer if none of them resolve — silently falling back to a
        /// standard shader would produce a hand that renders, so nobody would look here.
        /// </summary>
        public static readonly string[] HandShaderNames =
        {
            "Interaction/OculusHand",
            "Oculus/OculusHand",
        };

        /// <summary>
        /// Resolve the hand shader, or null. Kept separate from the write so a caller (and a test)
        /// can ask the question without creating anything.
        /// </summary>
        public static Shader FindHandShader()
        {
            foreach (string name in HandShaderNames)
            {
                Shader shader = Shader.Find(name);
                if (shader != null) return shader;
            }

            return null;
        }

        /// <summary>
        /// Create or update the material at <paramref name="assetPath"/> from
        /// <paramref name="profile"/>. Returns the material, or null if it refused — and it says
        /// why in the console when it does.
        /// </summary>
        public static Material EnsureMaterial(string assetPath, HandVisualStyleProfile profile)
        {
            if (string.IsNullOrEmpty(assetPath) || profile == null)
            {
                Debug.LogError("[ControllerHandKit] EnsureMaterial needs both a path and a profile.");
                return null;
            }

            Shader shader = FindHandShader();
            if (shader == null)
            {
                Debug.LogError(
                    "[ControllerHandKit] Could not resolve a hand shader by name (tried: " +
                    string.Join(", ", HandShaderNames) + "). The kit deliberately resolves the " +
                    "SDK's OWN shader from the installed package rather than shipping a copy — a " +
                    "copied shader drifts out of step with the SDK and a substitute lit shader " +
                    "renders a hand that is wrong in a dozen small ways nobody can name. Install " +
                    "the interaction SDK, or add the correct shader name to " +
                    nameof(HandShaderNames) + ".");
                return null;
            }

            EnsureFolderFor(assetPath);

            Material material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool created = material == null;

            if (created)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else if (material.shader != shader)
            {
                // Re-pointing rather than recreating: the GUID is what every scene reference is,
                // and a delete-and-recreate would silently unassign the material from both hands.
                material.shader = shader;
            }

            var skipped = new List<string>();
            int written = WriteProfileInto(material, profile, skipped);

            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();

            Debug.Log(
                $"[ControllerHandKit] {(created ? "Created" : "Updated")} hand material at " +
                $"{assetPath} from profile '{profile.name}' (shader '{shader.name}'). " +
                $"{written} slot(s) written.",
                material);

            if (skipped.Count > 0)
            {
                // Reported, never silent. A slot the shader does not declare is accepted by
                // Unity's setter and then discarded, so without this line an authored colour that
                // changes nothing on screen is indistinguishable from one that changed something
                // too subtle to see — and the person editing the profile has no way to tell.
                Debug.LogWarning(
                    $"[ControllerHandKit] Shader '{shader.name}' does not declare these, so the " +
                    "profile values for them were NOT written and editing them will change " +
                    "nothing:\n  " + string.Join("\n  ", skipped) +
                    "\nThat is expected for this shader — it colours the hand from the gradient " +
                    "pair — and the slots are kept in the profile because other hand shaders do " +
                    "use them. Nothing to fix unless a colour you expected is on the list.",
                    material);
            }

            return material;
        }

        /// <summary>
        /// Push every slot the profile drives into a material.
        ///
        /// Slots the shader does not have are skipped rather than written — Unity accepts a write
        /// to an unknown property and then discards it, so without the check a mis-spelt slot is
        /// indistinguishable from a correct one.
        /// </summary>
        public static int WriteProfileInto(
            Material material, HandVisualStyleProfile profile, List<string> skipped = null)
        {
            if (material == null || profile == null) return 0;

            int written = 0;

            // Keywords first: where a shader gates a colour feature behind one, a material with
            // perfect colours and no keyword renders as a flat untinted mesh and looks like the
            // write failed.
            //
            // ⚠ ONLY KEYWORDS THE SHADER ACTUALLY DECLARES. Unity accepts EnableKeyword for a name
            // its shader has never heard of and files it under "invalid keywords" on the material,
            // where it sits forever selecting nothing. That is exactly what the SDK's own stock
            // hand material carries — three keywords left behind by an older revision of the
            // shader — and copying them into a new material propagates dead data that reads like
            // a requirement.
            foreach (string keyword in profile.Keywords)
            {
                if (string.IsNullOrEmpty(keyword)) continue;

                if (!ShaderDeclaresKeyword(material.shader, keyword))
                {
                    skipped?.Add($"keyword {keyword}");
                    continue;
                }

                material.EnableKeyword(keyword);
            }

            foreach (ColorSlot slot in HandVisualStyleApplier.ColorSlots(profile))
            {
                if (!material.HasProperty(slot.Property))
                {
                    skipped?.Add($"colour {slot.Property}");
                    continue;
                }

                material.SetColor(slot.Property, slot.Value);
                written++;
            }

            foreach (FloatSlot slot in HandVisualStyleApplier.FloatSlots(profile))
            {
                if (!material.HasProperty(slot.Property))
                {
                    skipped?.Add($"scalar {slot.Property}");
                    continue;
                }

                material.SetFloat(slot.Property, slot.Value);
                written++;
            }

            return written;
        }

        /// <summary>
        /// Whether the shader's own keyword space contains this name — the only honest way to ask,
        /// because <c>Material.EnableKeyword</c> never refuses one it does not know.
        /// </summary>
        public static bool ShaderDeclaresKeyword(Shader shader, string keyword)
        {
            if (shader == null || string.IsNullOrEmpty(keyword)) return false;

            foreach (UnityEngine.Rendering.LocalKeyword declared in shader.keywordSpace.keywords)
                if (declared.name == keyword) return true;

            return false;
        }

        /// <summary>
        /// Create or return the profile asset at <paramref name="assetPath"/>. An existing profile
        /// is returned UNCHANGED — a menu item that reset somebody's authored colours every time it
        /// ran would be a trap, and the material can always be regenerated from whatever the
        /// profile now says.
        /// </summary>
        public static HandVisualStyleProfile EnsureProfile(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;

            var existing = AssetDatabase.LoadAssetAtPath<HandVisualStyleProfile>(assetPath);
            if (existing != null) return existing;

            EnsureFolderFor(assetPath);

            HandVisualStyleProfile profile = ScriptableObject.CreateInstance<HandVisualStyleProfile>();
            AssetDatabase.CreateAsset(profile, assetPath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ControllerHandKit] Created hand style profile at {assetPath}. Its field " +
                      "defaults are a white surgical glove; edit it and re-run Create White Hand " +
                      "Material to regenerate the material from it.", profile);

            return profile;
        }

        /// <summary>
        /// Create every missing folder on the way to an asset path.
        /// <c>AssetDatabase.CreateAsset</c> into a folder that does not exist fails with a message
        /// that names the asset, not the folder — which reads as a broken menu item.
        /// </summary>
        public static void EnsureFolderFor(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return;

            string[] parts = assetPath.Replace('\\', '/').Split('/');
            if (parts.Length < 2) return;

            string current = parts[0];
            for (int i = 1; i < parts.Length - 1; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        /// <summary>
        /// The slots a report should show for a material, in the profile's own order — used by the
        /// rig auditor so "the hands are still pink" can be answered by reading numbers rather
        /// than by putting a headset on.
        /// </summary>
        public static List<string> DescribeMaterial(Material material)
        {
            var lines = new List<string>();
            if (material == null) return lines;

            lines.Add($"material '{material.name}'  shader '{material.shader?.name}'");

            foreach (string property in new[]
                     {
                         HandVisualStyleApplier.ColorProperty,
                         HandVisualStyleApplier.ColorPrimaryProperty,
                         HandVisualStyleApplier.ColorSecondaryProperty,
                         HandVisualStyleApplier.ColorTopProperty,
                         HandVisualStyleApplier.ColorBottomProperty,
                         HandVisualStyleApplier.OutlineColorProperty,
                     })
            {
                if (!material.HasProperty(property)) continue;
                lines.Add($"    {property} = {material.GetColor(property)}");
            }

            foreach (string property in new[]
                     {
                         HandVisualStyleApplier.OpacityProperty,
                         HandVisualStyleApplier.GlobalOpacityProperty,
                         HandVisualStyleApplier.WristFadeProperty,
                     })
            {
                if (!material.HasProperty(property)) continue;
                lines.Add($"    {property} = {material.GetFloat(property)}");
            }

            return lines;
        }
    }
}
