using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.Input.Visuals;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta
{
    /// <summary>One live hand: the visual component and the mesh it actually draws.</summary>
    public readonly struct LiveHand
    {
        public readonly HandVisual Visual;
        public readonly SkinnedMeshRenderer Renderer;

        public LiveHand(HandVisual visual, SkinnedMeshRenderer renderer)
        {
            Visual = visual;
            Renderer = renderer;
        }

        public bool IsValid => Visual != null && Renderer != null;

        public string Describe =>
            Visual == null ? "<destroyed>" : $"{Visual.name} → {Renderer.name}";
    }

    /// <summary>
    /// Finds the hands that are really on the wearer, and the controller meshes that need hiding.
    ///
    /// ⚠ "RECOLOUR EVERY HandVisual IN THE SCENE" IS WRONG, AND IT IS WRONG IN THE DIRECTION THAT
    /// LOOKS RIGHT. A Meta interaction rig carries hand visuals that are not hands: the distance-grab
    /// reticles each hold a full ghost hand, parked under branches that are switched off. In the
    /// project this kit was written for there are FOUR of them in one scene, against two real hands.
    /// A sweep that styles all six succeeds loudly and can still have missed both live hands — the
    /// count in the log goes UP as the thing you wanted stops happening.
    ///
    /// So liveness is decided STRUCTURALLY, not by name and not by count:
    /// <list type="number">
    /// <item><b>Active in the hierarchy.</b> This is the check that removes the reticle ghosts, and
    /// it is the reason the resolver must never pass <c>FindObjectsInactive.Include</c> for hands
    /// (it must for controller visuals, which are a different problem — a controller mesh parked
    /// inactive today is one that reappears the moment its branch is switched on).</item>
    /// <item><b>Draws something.</b> A hand visual with no skinned mesh under it renders nothing,
    /// so styling it changes nothing and hides the miss.</item>
    /// <item><b>Optionally under a named rig root</b>, for a project with more than one rig loaded
    /// — this one has a live rig plus an inactive dev stand-in.</item>
    /// </list>
    /// </summary>
    public static class MetaLiveHandResolver
    {
        /// <summary>
        /// Every controller visual currently loaded, INCLUDING inactive ones.
        ///
        /// Inactive is included on purpose and is the opposite of the rule for hands: an inactive
        /// controller visual is one that renders its mesh the moment its branch is switched on,
        /// which in a rig that gates branches by hand-versus-controller happens the first time the
        /// wearer puts a controller down.
        /// </summary>
        public static List<ControllerVisual> ControllerVisuals()
        {
            var found = new List<ControllerVisual>();
            found.AddRange(Object.FindObjectsByType<ControllerVisual>(
                FindObjectsInactive.Include, FindObjectsSortMode.None));
            return found;
        }

        /// <summary>Controller visuals wrapped for the kit's suppression policy.</summary>
        public static List<IControllerVisualHider> ControllerVisualHiders()
        {
            var hiders = new List<IControllerVisualHider>();
            foreach (ControllerVisual visual in ControllerVisuals())
                hiders.Add(new MetaControllerVisualHider(visual));
            return hiders;
        }

        /// <summary>
        /// The live hands in the loaded scenes, ONE ENTRY PER MESH rather than per hand — a hand
        /// visual that ships two mesh sets contributes two, sharing one visual. Callers style or
        /// report renderers, so counting meshes is the count that matches what they do.
        /// <paramref name="rigRoot"/> is optional: pass one to scope the search when more than one
        /// rig can be loaded at once.
        /// </summary>
        public static List<LiveHand> LiveHands(Transform rigRoot = null)
        {
            var live = new List<LiveHand>();

            // Inactive EXCLUDED — see the class summary. This is the whole ghost-reticle filter.
            HandVisual[] all = Object.FindObjectsByType<HandVisual>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            foreach (HandVisual visual in all)
            {
                if (visual == null || !visual.gameObject.activeInHierarchy) continue;
                if (rigRoot != null && !visual.transform.IsChildOf(rigRoot)) continue;

                // EVERY mesh under this hand, including inactive ones — see
                // HandRendererSet for why, and why that is not the ghost filter being weakened.
                foreach (SkinnedMeshRenderer renderer in HandRendererSet.Under(visual.transform))
                    live.Add(new LiveHand(visual, renderer));
            }

            return live;
        }

        /// <summary>Live hands wrapped as style targets.</summary>
        public static List<IHandVisualStyleTarget> HandStyleTargets(Transform rigRoot = null)
        {
            var targets = new List<IHandVisualStyleTarget>();
            foreach (LiveHand hand in LiveHands(rigRoot))
                targets.Add(new MetaHandVisualStyleTarget(hand.Renderer, hand.Describe));
            return targets;
        }

        /// <summary>
        /// Every mesh a hand visual can draw with — BOTH of them, on an SDK that ships two.
        ///
        /// ⚠ The SDK keeps its renderers in PRIVATE fields with a private property, so there is no
        /// supported getter to call. Searching the visual's own subtree reaches them without
        /// reflection — and without depending on which of the SDK's two renderer fields (the legacy
        /// one or the OpenXR one) happens to be the populated one in this version, which is exactly
        /// the kind of detail that changes under a package update and fails silently.
        ///
        /// ⚠ THIS USED TO RETURN ONE RENDERER AND EXCLUDE INACTIVE ONES, AND THAT WAS THE BUG. The
        /// visual component switches between its two mesh roots in <c>Awake</c>, driven by a
        /// compile-time define — so the mesh authored active in the scene is the one a desk tool
        /// sees, and the OTHER one is what the wearer looks at. Styling by active state therefore
        /// recoloured the mesh nobody sees and reported full success. <see cref="HandRendererSet"/>
        /// owns the rule and the reasoning; the ghost filter lives in <see cref="LiveHands"/>,
        /// where it belongs, and is untouched by this.
        /// </summary>
        public static List<SkinnedMeshRenderer> ResolveRenderers(HandVisual visual)
        {
            return visual == null
                ? new List<SkinnedMeshRenderer>()
                : HandRendererSet.Under(visual.transform);
        }
    }
}
