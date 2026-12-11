using System.Collections.Generic;
using NUnit.Framework;

namespace ControllerHandKit.Tests
{
    /// <summary>
    /// The suppression recipe, pinned.
    ///
    /// WHY A THREE-LINE POLICY GETS ITS OWN TEST FILE. Hiding a controller mesh takes three actions
    /// and <b>any two of them look like they worked</b> — the mesh disappears for a frame, or for
    /// one session, or in the editor but not on device. Nothing logs in any of those cases. These
    /// tests say, in a form the compiler can check, which three and in which sense, so a future
    /// simplification that drops one has to argue with a failing test rather than with a memory.
    /// </summary>
    public class ControllerVisualSuppressionTests
    {
        [Test]
        public void Hiding_sets_the_visibility_flag_disables_the_component_and_deactivates_the_mesh()
        {
            Assert.IsTrue(ControllerVisualSuppression.ForceOffVisibility(true),
                "Step 1 — the SDK's own flag. Necessary, and on its own not sufficient: it is only " +
                "read inside the visual's update, which runs off a controller event.");

            Assert.IsFalse(ControllerVisualSuppression.VisualComponentEnabled(true),
                "Step 2 — the component must be DISABLED. Left enabled it re-activates its own " +
                "mesh root every frame while the controller is connected, undoing step 3 before " +
                "anybody sees it.");

            Assert.IsFalse(ControllerVisualSuppression.MeshRootActive(true),
                "Step 3 — and only now is deactivating the mesh final.");
        }

        [Test]
        public void Showing_is_the_exact_inverse_of_hiding_in_all_three_steps()
        {
            Assert.IsFalse(ControllerVisualSuppression.ForceOffVisibility(false));
            Assert.IsTrue(ControllerVisualSuppression.VisualComponentEnabled(false));
            Assert.IsTrue(ControllerVisualSuppression.MeshRootActive(false));

            // This is the property that makes unticking the switch an honest way to get the
            // controllers back. Without it the scene reaches a state it can never return from,
            // because the SDK's flag cannot be un-set by hand either — it is not serializable.
        }

        [Test]
        public void The_sweep_reruns_on_scene_load_only_while_the_component_is_live()
        {
            Assert.IsTrue(ControllerVisualSuppression.ShouldReapplyOnSceneLoad(true, true));
            Assert.IsFalse(ControllerVisualSuppression.ShouldReapplyOnSceneLoad(false, true));
            Assert.IsFalse(ControllerVisualSuppression.ShouldReapplyOnSceneLoad(true, false),
                "A disabled suppressor must not keep sweeping. Its own switch is the only way a " +
                "project has of turning the behaviour off.");
        }

        [Test]
        public void Every_hider_in_the_set_is_told_the_same_thing()
        {
            var left = new FakeHider();
            var right = new FakeHider();

            int touched = ControllerVisualSuppression.Apply(
                new List<IControllerVisualHider> { left, right }, true);

            Assert.AreEqual(2, touched);
            Assert.IsTrue(left.Hidden);
            Assert.IsTrue(right.Hidden);
        }

        [Test]
        public void A_stale_hider_is_skipped_rather_than_stopping_the_sweep()
        {
            var stale = new FakeHider { Valid = false };
            var live = new FakeHider();

            int touched = ControllerVisualSuppression.Apply(
                new List<IControllerVisualHider> { stale, null, live }, true);

            Assert.AreEqual(1, touched);
            Assert.IsTrue(live.Hidden,
                "A sweep that dies on the first entry destroyed with its scene leaves every " +
                "controller mesh after it visible — in one scene only, which reads as the " +
                "suppressor having been forgotten there rather than as an exception.");
        }

        [Test]
        public void A_null_set_is_no_work_rather_than_a_crash()
        {
            Assert.AreEqual(0, ControllerVisualSuppression.Apply(null, true));
        }

        private class FakeHider : IControllerVisualHider
        {
            public bool Valid = true;
            public bool Hidden;

            public string Describe => "fake";
            public bool IsValid => Valid;

            public void SetControllerVisualHidden(bool hidden) => Hidden = hidden;
        }
    }
}
