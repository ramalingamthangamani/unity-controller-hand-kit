using System.Collections.Generic;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta
{
    /// <summary>
    /// The kit's drop-on component for a Meta rig: hides the controller meshes so the
    /// controller-driven HANDS are the only thing the wearer sees holding a tool, and optionally
    /// pushes a white-glove style onto those hands.
    ///
    /// WHY THIS IS A COMPONENT AND NOT A CHECKBOX — the SDK's own visibility flag cannot be stored
    /// in a scene, and the visual re-activates its mesh every frame. The full reasoning, and the
    /// three-step recipe that actually holds, is in <see cref="ControllerVisualSuppression"/>; the
    /// Meta half of it is in <see cref="MetaControllerVisualHider"/>. This class is only the wiring
    /// between them, which is the point: everything above it is portable and everything below it is
    /// one small file to rewrite for another SDK.
    ///
    /// WHERE IT GOES. On whatever object in the rig owns "controllers drive hands" — hosting it
    /// there means every scene that instances that object is covered with no per-scene wiring to
    /// forget. ⚠ In a project where the rig is unpacked in some scenes and a prefab instance in
    /// others, a prefab edit reaches only the instances: check every scene, or rebuild the copies
    /// from their builder.
    /// </summary>
    [AddComponentMenu("Controller Hand Kit / Meta Controller Visual Suppressor")]
    public class MetaControllerVisualSuppressor : ControllerHandVisualDriver
    {
        [Header("Scope")]
        [Tooltip("Optional. Restrict the hand search to this rig's subtree. Leave empty in a " +
                 "project with one rig; set it where a second, inactive stand-in rig can be " +
                 "loaded alongside the live one.")]
        [SerializeField] private Transform _rigRoot;

        protected override IReadOnlyList<IControllerVisualHider> CollectControllerVisuals() =>
            MetaLiveHandResolver.ControllerVisualHiders();

        protected override IReadOnlyList<IHandVisualStyleTarget> CollectHandVisuals() =>
            MetaLiveHandResolver.HandStyleTargets(_rigRoot);
    }
}
