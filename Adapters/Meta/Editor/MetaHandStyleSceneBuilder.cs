using System.Collections.Generic;
using System.Text;
using ControllerHandKit.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta.EditorTools
{
    /// <summary>
    /// <b>Tools ▸ Controller Hand Kit ▸ Apply Hand Style To Open Scene.</b>
    ///
    /// Assigns the kit's white hand material to the rig's LIVE hands and makes sure the scene
    /// carries a suppressor so the controller meshes stay hidden underneath them.
    ///
    /// ⚠ THE HANDS ARE RESOLVED STRUCTURALLY, NEVER BY NAME OR BY SWEEPING EVERY HAND VISUAL. A
    /// Meta rig carries ghost hands under its distance-grab reticles — four of them in one scene of
    /// the project this was written for, against two real hands. Recolouring all six succeeds
    /// loudly while possibly having missed both live hands: the number in the log goes UP as the
    /// thing you wanted stops happening. <see cref="MetaLiveHandResolver"/> owns that rule.
    ///
    /// ⚠ IT ASSIGNS A MATERIAL, IT DOES NOT EDIT ONE. The stock hand material lives in the package
    /// cache and is regenerated on reimport; the kit's material is an asset inside the kit folder,
    /// which is the only version of this that survives a fresh clone.
    ///
    /// ⚠ IT NEVER TOUCHES THE HAND'S GameObject — no reparenting, no replacing, no renaming. Other
    /// systems hang off those exact objects and off the rig's anchor names, and every one of them
    /// fails silently when the object it resolved by name is gone.
    ///
    /// It changes the OPEN scene only, and it refuses loudly when it finds no rig — because a
    /// builder that reports success on an empty scene is how a scene ends up shipped unstyled.
    /// </summary>
    public static class MetaHandStyleSceneBuilder
    {
        [MenuItem(ControllerHandKitMenu.MenuRoot + "Apply Hand Style To Open Scene", false, 60)]
        public static void ApplyToOpenScene()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ControllerHandKitMenu.MaterialPath);
            if (material == null)
            {
                Debug.LogError(
                    $"[ControllerHandKit] No material at {ControllerHandKitMenu.MaterialPath}. Run " +
                    "Tools ▸ Controller Hand Kit ▸ Create White Hand Material first — this item " +
                    "assigns the kit's material, it never edits the SDK's own (that one lives in " +
                    "the package cache and every edit to it is wiped on reimport).");
                return;
            }

            List<LiveHand> hands = MetaLiveHandResolver.LiveHands();
            if (hands.Count == 0)
            {
                Debug.LogError(
                    "[ControllerHandKit] Found NO live hand visuals in the open scene, so nothing " +
                    "was changed. Either no interaction rig is loaded here, or every hand visual " +
                    "in it is inactive — which is exactly what the ghost reticle hands are, and " +
                    "styling those instead of the real hands is the mistake this refusal exists " +
                    "to prevent. Open the scene that owns the rig and run it again.");
                return;
            }

            var report = new StringBuilder();
            report.AppendLine($"[ControllerHandKit] Applied '{material.name}' in scene " +
                              $"'{EditorSceneManager.GetActiveScene().name}':");

            int changed = 0;

            foreach (LiveHand hand in hands)
            {
                SkinnedMeshRenderer renderer = hand.Renderer;

                Undo.RecordObject(renderer, "Apply Controller Hand Kit style");

                // Every slot, not just element 0: a hand mesh with two submeshes styled on one of
                // them is a hand that is half pink, which reads as a shader bug.
                Material[] slots = renderer.sharedMaterials;
                bool touched = false;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == material) continue;
                    slots[i] = material;
                    touched = true;
                }

                if (touched)
                {
                    renderer.sharedMaterials = slots;
                    EditorUtility.SetDirty(renderer);
                    changed++;
                }

                report.AppendLine($"  {(touched ? "set " : "kept")}  {Path(renderer.transform)}");
            }

            MetaControllerVisualSuppressor suppressor = EnsureSuppressor(hands, report);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            report.AppendLine($"  {changed} renderer(s) re-materialled, {hands.Count} live hand " +
                              "mesh(es) found.");
            report.AppendLine("  ⚠ Expect TWO meshes per hand, not one: this SDK ships a legacy " +
                              "hand and an OpenXR hand under a single visual and picks between " +
                              "them in Awake from a compile-time define. A run that reports only " +
                              "one mesh per hand is the silent-miss bug back again.");
            report.AppendLine("  ⚠ Nothing was reparented or renamed — the rig's anchor names and " +
                              "hand GameObjects are load-bearing for other systems.");
            report.AppendLine("  Next: run Report Rig Hand Policy to confirm the rig is in policy, " +
                              "and repeat this item in every OTHER scene that owns a rig (a prefab " +
                              "edit does not reach an unpacked copy).");

            Debug.Log(report.ToString(), suppressor);
        }

        /// <summary>
        /// Make sure exactly one suppressor exists, and say where it went.
        ///
        /// It is placed on the ROOT of the rig that owns the live hands: hosting it there means the
        /// component travels with the rig — including through a <c>DontDestroyOnLoad</c> rig that
        /// outlives the scene that authored it — rather than being per-scene wiring to forget.
        /// </summary>
        private static MetaControllerVisualSuppressor EnsureSuppressor(
            List<LiveHand> hands, StringBuilder report)
        {
            MetaControllerVisualSuppressor existing =
                Object.FindFirstObjectByType<MetaControllerVisualSuppressor>(
                    FindObjectsInactive.Include);

            if (existing != null)
            {
                report.AppendLine($"  kept  suppressor on {Path(existing.transform)}");
                return existing;
            }

            Transform root = hands[0].Visual.transform.root;

            var added = Undo.AddComponent<MetaControllerVisualSuppressor>(root.gameObject);
            EditorUtility.SetDirty(added);

            report.AppendLine($"  ADDED suppressor on {Path(root)}");
            report.AppendLine("        (the controller meshes cannot be hidden from the inspector: " +
                              "the SDK's own flag is an unserializable auto-property, and the " +
                              "visual re-activates its mesh every frame. A runtime component is " +
                              "the only thing that holds.)");

            return added;
        }

        private static string Path(Transform t)
        {
            if (t == null) return "<null>";

            var stack = new Stack<string>();
            for (Transform current = t; current != null; current = current.parent)
                stack.Push(current.name);

            return string.Join("/", stack);
        }
    }
}
