using System.Collections.Generic;
using UnityEngine;

namespace ControllerHandKit
{
    /// <summary>
    /// Which renderers make up ONE rendered hand.
    ///
    /// ⚠ A HAND VISUAL CAN OWN MORE THAN ONE MESH, ONLY ONE OF THEM IS SWITCHED ON, AND THE CHOICE
    /// IS MADE IN <c>Awake</c> BY A COMPILE-TIME DEFINE RATHER THAN BY AUTHORING. The XR SDK this
    /// kit was written against carries two complete hand meshes under every hand visual — a legacy
    /// set and a newer one — and its visual component activates one root and deactivates the other
    /// on the frame the scene loads. So the branch that is active AT THE DESK is not necessarily
    /// the branch that draws IN THE HEADSET, and a scene tool reading active state sees the wrong
    /// one of the two.
    ///
    /// That is why this returns INACTIVE renderers too, and why that does not contradict the
    /// ghost-hand rule applied one level up. The two filters answer different questions:
    /// <list type="bullet">
    /// <item><b>Is this hand visual a real hand</b>, or a ghost parked under a switched-off
    /// interactor branch? Decided by the VISUAL's own <c>activeInHierarchy</c> — that, and only
    /// that, is the ghost filter.</item>
    /// <item><b>Given a real hand, which of its meshes carries the style?</b> ALL of them, because
    /// which one ends up drawing is not this layer's decision to read.</item>
    /// </list>
    ///
    /// Styling only the mesh that happens to be active is the exact bug this exists to prevent: it
    /// succeeds, reports two hands styled, and leaves the hands that actually render wearing the
    /// stock material — with nothing logged anywhere, because by its own lights nothing went wrong.
    /// </summary>
    public static class HandRendererSet
    {
        /// <summary>
        /// Every hand mesh under <paramref name="visualRoot"/>, active or not, in hierarchy order.
        ///
        /// A null root returns an empty list rather than throwing: a hand visual that has lost its
        /// mesh is an authoring gap the caller should report against the whole sweep, not a crash
        /// halfway through one that leaves the left hand styled and the right hand not.
        /// </summary>
        public static List<SkinnedMeshRenderer> Under(Transform visualRoot)
        {
            var found = new List<SkinnedMeshRenderer>();
            if (visualRoot == null) return found;

            // includeInactive: true — see the class summary. This one argument is the whole fix.
            visualRoot.GetComponentsInChildren(true, found);

            // A destroyed-but-not-yet-collected renderer compares null and would be styled into a
            // NullReferenceException three frames later, far from here.
            for (int i = found.Count - 1; i >= 0; i--)
                if (found[i] == null) found.RemoveAt(i);

            return found;
        }
    }
}
