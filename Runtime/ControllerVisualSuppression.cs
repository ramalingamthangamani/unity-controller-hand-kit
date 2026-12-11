using System.Collections.Generic;

namespace ControllerHandKit
{
    /// <summary>
    /// The policy behind "hide the controller mesh so the hand is the only thing the wearer sees".
    ///
    /// WHY THERE IS A POLICY AT ALL, RATHER THAN ONE LINE IN A COMPONENT. Hiding a controller model
    /// on the framework this kit was written against takes THREE actions, and any two of them look
    /// like they worked:
    ///
    /// <list type="number">
    /// <item><b>Set the visibility flag.</b> The SDK exposes one — and it is an auto-property with
    /// no serialized backing field, so it cannot be stored in a scene. Ticking it in the inspector
    /// appears to work and is gone by the next load. It also only takes effect inside the visual's
    /// own update, which runs off a controller event, so whether the mesh actually disappears
    /// depends on that event firing again after this ran.</item>
    /// <item><b>Disable the visual component.</b> That removes the only thing that can turn the
    /// mesh back on: the component reactivates its mesh root every frame while the controller is
    /// connected, so with the component still enabled step 3 is undone before anyone sees it.</item>
    /// <item><b>Deactivate the mesh root.</b> Only final once step 2 has happened.</item>
    /// </list>
    ///
    /// Each step is expressed here as a pure predicate over the one switch a user actually sets, so
    /// the recipe is provable without a headset, and so an adapter for another framework has
    /// something to implement rather than something to guess. <b>Show is the exact inverse of hide
    /// in all three</b> — which is the property that makes unticking the switch an honest way to
    /// get the controllers back, rather than a state the scene can never return from.
    /// </summary>
    public static class ControllerVisualSuppression
    {
        /// <summary>Step 1 — what the SDK's own visibility flag should be set to.</summary>
        public static bool ForceOffVisibility(bool hideControllerMeshes) => hideControllerMeshes;

        /// <summary>
        /// Step 2 — whether the visual component stays enabled. Hiding means DISABLING it, because
        /// an enabled visual re-activates its own mesh root every frame and would undo step 3.
        /// </summary>
        public static bool VisualComponentEnabled(bool hideControllerMeshes) => !hideControllerMeshes;

        /// <summary>
        /// Step 3 — whether the visual's child mesh roots stay active. Walking the children is
        /// deliberate: the mesh root is a private field with no getter, but it is the visual's own
        /// child, so children are reachable without reflection and without hard-coding the SDK's
        /// prefab name — which is the string that changes between SDK versions.
        /// </summary>
        public static bool MeshRootActive(bool hideControllerMeshes) => !hideControllerMeshes;

        /// <summary>
        /// Whether a sweep should run again when another scene finishes loading.
        ///
        /// ⚠ THIS IS NOT OPTIONAL IN AN ADDITIVE PROJECT. A rig that arrives in a later scene
        /// brings its own controller visuals, which did not exist when this component started —
        /// without the re-sweep they render their meshes, in one scene only, which reads as the
        /// suppressor having been forgotten in that scene rather than as a timing rule.
        /// </summary>
        public static bool ShouldReapplyOnSceneLoad(bool reapplyEnabled, bool componentActive) =>
            reapplyEnabled && componentActive;

        /// <summary>
        /// Apply the policy to a set of hiders. Returns how many were actually touched — an
        /// invalid hider (its visual has been destroyed with its scene) is skipped rather than
        /// throwing, because a sweep that dies on the first stale entry leaves the rest visible.
        /// </summary>
        public static int Apply(IEnumerable<IControllerVisualHider> hiders, bool hideControllerMeshes)
        {
            if (hiders == null) return 0;

            int touched = 0;

            foreach (IControllerVisualHider hider in hiders)
            {
                if (hider == null || !hider.IsValid) continue;

                hider.SetControllerVisualHidden(hideControllerMeshes);
                touched++;
            }

            return touched;
        }
    }
}
