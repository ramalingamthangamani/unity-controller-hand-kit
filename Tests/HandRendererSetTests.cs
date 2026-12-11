using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace ControllerHandKit.Tests
{
    /// <summary>
    /// The mesh-selection rule behind <see cref="HandRendererSet"/>.
    ///
    /// WHY THIS SUITE EXISTS. A hand visual on the shipping XR SDK owns TWO complete hand meshes
    /// and switches between them in <c>Awake</c> from a compile-time define. Every one of these
    /// tests pins a case where reading active state instead would style the mesh nobody sees,
    /// report success, and leave the wearer looking at a stock-material hand — the fault is
    /// invisible without a headset and logs nothing at all, which is exactly the kind of rule that
    /// has to be decidable at the desk.
    /// </summary>
    public class HandRendererSetTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
                if (go != null) Object.DestroyImmediate(go);

            _spawned.Clear();
        }

        [Test]
        public void Both_mesh_sets_under_one_hand_are_returned_even_though_only_one_is_active()
        {
            GameObject visual = NewHandVisualWithBothMeshSets(
                out SkinnedMeshRenderer legacy, out SkinnedMeshRenderer openXr);

            List<SkinnedMeshRenderer> found = HandRendererSet.Under(visual.transform);

            Assert.Contains(legacy, found,
                "The active mesh set was dropped, which is the ordinary case.");
            Assert.Contains(openXr, found,
                "The INACTIVE mesh set was dropped. That is the regression this rule exists for: " +
                "the SDK's hand visual activates one mesh root and deactivates the other in Awake " +
                "from a compile-time define, so the set authored inactive at the desk is routinely " +
                "the one that draws in the headset. Styling only the active one recolours a hand " +
                "nobody sees and reports full success.");
            Assert.AreEqual(2, found.Count, "Exactly the two hand meshes were expected.");
        }

        [Test]
        public void A_mesh_nested_under_several_inactive_parents_is_still_found()
        {
            var root = NewGameObject("HandVisual");
            var branch = NewChild(root.transform, "OpenXRLeftHand", active: false);
            var deeper = NewChild(branch.transform, "Wrapper", active: false);
            SkinnedMeshRenderer renderer = NewMesh(deeper.transform, "LeftHand", active: true);

            Assert.Contains(renderer, HandRendererSet.Under(root.transform),
                "Depth must not change the answer — the search is over the whole subtree, and an " +
                "SDK is free to nest its mesh one level deeper in the next version.");
        }

        [Test]
        public void A_hand_visual_that_draws_nothing_returns_an_empty_set_rather_than_throwing()
        {
            var root = NewGameObject("HandVisual");
            NewChild(root.transform, "NoMeshHere", active: true);

            Assert.IsEmpty(HandRendererSet.Under(root.transform),
                "A hand visual with no mesh under it renders nothing. The caller has to be able " +
                "to report that as a miss, which it cannot do if this throws.");
        }

        [Test]
        public void A_null_root_is_no_work_rather_than_a_crash()
        {
            Assert.IsEmpty(HandRendererSet.Under(null),
                "A sweep must survive one destroyed hand and carry on to the other — refusing " +
                "halfway leaves the left hand styled and the right hand stock, which reads as a " +
                "shader bug rather than as a missing reference.");
        }

        [Test]
        public void The_renderer_on_the_root_itself_counts_as_one_of_the_hand_meshes()
        {
            var root = NewGameObject("HandVisual");
            SkinnedMeshRenderer onRoot = root.AddComponent<SkinnedMeshRenderer>();

            Assert.Contains(onRoot, HandRendererSet.Under(root.transform),
                "GetComponentsInChildren includes the root, and a rig that puts the mesh directly " +
                "on the visual must not be silently skipped.");
        }

        // ── helpers ─────────────────────────────────────────────────────────────

        /// <summary>
        /// The shape that matters: one hand visual, a legacy mesh root authored ACTIVE and an
        /// OpenXR mesh root authored INACTIVE — the live rig's exact authoring.
        /// </summary>
        private GameObject NewHandVisualWithBothMeshSets(
            out SkinnedMeshRenderer legacy, out SkinnedMeshRenderer openXr)
        {
            var visual = NewGameObject("OVRHandVisualLeft");

            var legacyRoot = NewChild(visual.transform, "OculusHand_L", active: true);
            legacy = NewMesh(legacyRoot.transform, "l_handMeshNode", active: true);

            var openXrRoot = NewChild(visual.transform, "OpenXRLeftHand", active: false);
            openXr = NewMesh(openXrRoot.transform, "LeftHand", active: true);

            return visual;
        }

        private GameObject NewGameObject(string name)
        {
            var go = new GameObject(name);
            _spawned.Add(go);
            return go;
        }

        private static GameObject NewChild(Transform parent, string name, bool active)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(active);
            return go;
        }

        private static SkinnedMeshRenderer NewMesh(Transform parent, string name, bool active)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.SetActive(active);
            return go.AddComponent<SkinnedMeshRenderer>();
        }
    }
}
