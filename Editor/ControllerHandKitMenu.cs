using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ControllerHandKit.EditorTools
{
    /// <summary>
    /// The kit's menu, under <b>Tools ▸ Controller Hand Kit</b>.
    ///
    /// <list type="bullet">
    /// <item><b>Create White Hand Material</b> — creates (or updates in place) the kit's own style
    /// profile and the material generated from it. Idempotent: the asset GUIDs survive, so every
    /// scene already pointing at the material keeps pointing at it.</item>
    /// <item><b>Export Package…</b> — writes <c>Assets/ControllerHandKit</c> out as a
    /// <c>.unitypackage</c>, without dependencies, so the folder lands in the next project as a
    /// package rather than dragging this project's assets along.</item>
    /// </list>
    ///
    /// The scene-side items (apply the style, audit the rig) live in the Meta adapter's editor
    /// assembly, because they are the only two that have to name a rig's component types — and
    /// that assembly is skipped whole in a project with no Meta SDK, which is what stops the kit
    /// from breaking a project it was supposed to be invisible to.
    /// </summary>
    public static class ControllerHandKitMenu
    {
        public const string MenuRoot = "Tools/Controller Hand Kit/";
        private const string RuntimeAssembly = "ControllerHandKit";
        private const string FallbackRoot = "Assets/ControllerHandKit";

        public static string PackageFolder()
        {
            foreach (string guid in AssetDatabase.FindAssets(RuntimeAssembly + " t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) != RuntimeAssembly) continue;

                // <root>/Runtime/ControllerHandKit.asmdef
                string runtime = Path.GetDirectoryName(path);
                return Path.GetDirectoryName(runtime)?.Replace('\\', '/');
            }

            return FallbackRoot;
        }

        public static string ProfilePath => ResolveAssetPath("Profiles/WhiteGloveHandStyle.asset");
        public static string MaterialPath => ResolveAssetPath("Materials/WhiteGloveHand.mat");

        private static string ResolveAssetPath(string relative)
        {
            string root = PackageFolder();
            string candidate = root + "/" + relative;
            if (File.Exists(candidate) || AssetDatabase.LoadMainAssetAtPath(candidate) != null)
                return candidate;

            // UPM packages in Library/PackageCache are read-only; newly created assets go under Assets/.
            return root.StartsWith("Packages/") ? FallbackRoot + "/" + relative : candidate;
        }

        // ─────────────────────────────────────────────────────────────────────────────
        //  Assets
        // ─────────────────────────────────────────────────────────────────────────────

        [MenuItem(MenuRoot + "Create White Hand Material", false, 20)]
        public static void CreateWhiteHandMaterial()
        {
            HandVisualStyleProfile profile = HandMaterialFactory.EnsureProfile(ProfilePath);
            if (profile == null)
            {
                Debug.LogError($"[ControllerHandKit] Could not create a style profile at " +
                               $"{ProfilePath}, so there is nothing to build a material from.");
                return;
            }

            Material material = HandMaterialFactory.EnsureMaterial(MaterialPath, profile);
            if (material == null) return;   // EnsureMaterial has already said why.

            if (HandVisualStyleApplier.WouldRenderNothing(profile))
            {
                Debug.LogWarning(
                    $"[ControllerHandKit] '{profile.name}' has zero opacity or a fully transparent " +
                    "fill. The material was written faithfully and will draw NOTHING — which in a " +
                    "headset is indistinguishable from tracking having dropped out.", profile);
            }

            Selection.activeObject = material;
            EditorGUIUtility.PingObject(material);

            Debug.Log(
                "[ControllerHandKit] White hand assets ready.\n" +
                $"  profile   {ProfilePath}\n" +
                $"  material  {MaterialPath}\n" +
                "Next: Tools ▸ Controller Hand Kit ▸ Apply Hand Style To Open Scene, once per " +
                "scene that owns a rig. ⚠ The material must be a KIT asset like this one — the " +
                "SDK's own hand material lives in the package cache, where every edit is wiped on " +
                "the next reimport with nothing logged.", material);
        }

        [MenuItem(MenuRoot + "Select Hand Style Profile", false, 21)]
        public static void SelectProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<HandVisualStyleProfile>(ProfilePath);

            if (profile == null)
            {
                Debug.LogWarning($"[ControllerHandKit] No profile at {ProfilePath} yet — run " +
                                 "Create White Hand Material first.");
                return;
            }

            Selection.activeObject = profile;
            EditorGUIUtility.PingObject(profile);
        }

        // ─────────────────────────────────────────────────────────────────────────────
        //  Export
        // ─────────────────────────────────────────────────────────────────────────────

        [MenuItem(MenuRoot + "Export Controller Hand Kit Package…", false, 40)]
        private static void ExportPackage()
        {
            string packageFolder = PackageFolder();
            if (!AssetDatabase.IsValidFolder(packageFolder))
            {
                Debug.LogError($"[ControllerHandKit] {packageFolder} does not exist — nothing to " +
                               "export.");
                return;
            }

            string[] expectedContents =
            {
                packageFolder + "/Runtime",
                packageFolder + "/Editor",
                packageFolder + "/Adapters/Meta",
                packageFolder + "/Adapters/Meta/Editor",
                packageFolder + "/Tests",
            };

            var missing = new List<string>();
            foreach (string folder in expectedContents)
                if (!AssetDatabase.IsValidFolder(folder)) missing.Add(folder);

            if (missing.Contains(packageFolder + "/Runtime"))
            {
                Debug.LogError($"[ControllerHandKit] {packageFolder}/Runtime is missing. Exporting " +
                               "now would produce a package that cannot compile — the adapter, the " +
                               "editor tooling and the tests all reference it.");
                return;
            }

            string defaultDirectory = Directory.GetParent(Application.dataPath)?.FullName ?? string.Empty;
            string path = EditorUtility.SaveFilePanel("Export Controller Hand Kit", defaultDirectory,
                                                      "ControllerHandKit", "unitypackage");
            if (string.IsNullOrEmpty(path)) return;

            // Recurse only — no dependencies, deliberately. A package that drags host assets along
            // is not a package: it arrives in the next project carrying somebody else's scene.
            AssetDatabase.ExportPackage(new[] { packageFolder }, path, ExportPackageOptions.Recurse);

            if (missing.Count > 0)
            {
                Debug.LogWarning("[ControllerHandKit] Exported without these folders, which do not " +
                                 "exist in this project:\n  " + string.Join("\n  ", missing));
            }

            Debug.Log(
                $"[ControllerHandKit] Exported {packageFolder} to {path}\n" +
                "In the next project: import it, run Create White Hand Material, then Apply Hand " +
                "Style To Open Scene once per scene that owns a rig. ⚠ The material ships as a " +
                "kit asset but its SHADER is resolved by name from the installed SDK — a project " +
                "without that SDK gets a loud refusal rather than a pink hand.");

            EditorUtility.RevealInFinder(path);
        }
    }
}
