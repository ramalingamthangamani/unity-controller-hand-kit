using Oculus.Interaction.Input.Visuals;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta
{
    /// <summary>
    /// One Meta <see cref="ControllerVisual"/>, hidden the only way that actually holds.
    ///
    /// This is the whole of the kit's Meta-specific knowledge about controller meshes, and it is
    /// three lines because <see cref="ControllerVisualSuppression"/> owns the reasoning. What is
    /// Meta-specific is only the shape of the SDK's own API:
    ///
    /// <list type="bullet">
    /// <item><c>ForceOffVisibility</c> is <c>public bool { get; set; }</c> — an auto-property with
    /// no <c>[SerializeField]</c>. It cannot be stored in a scene, so ticking it in the inspector
    /// looks like it works and is gone by the next load. A runtime setter is the only thing that
    /// holds, which is why this kit is a component at all.</item>
    /// <item><c>UpdateVisibility</c> calls <c>_root.SetActive(true)</c> EVERY FRAME while the
    /// controller is connected, so deactivating the mesh by hand is undone before it is seen —
    /// unless the component is disabled first.</item>
    /// <item><c>_root</c> is private with no getter, but it is the visual's own child, so walking
    /// children reaches it without reflection and without hard-coding the SDK's
    /// "OVRControllerPrefab" name — the string that changes between SDK versions.</item>
    /// </list>
    /// </summary>
    public sealed class MetaControllerVisualHider : IControllerVisualHider
    {
        private readonly ControllerVisual _visual;

        public MetaControllerVisualHider(ControllerVisual visual)
        {
            _visual = visual;
        }

        public string Describe => _visual == null ? "<destroyed>" : _visual.name;

        public bool IsValid => _visual != null;

        public void SetControllerVisualHidden(bool hidden)
        {
            if (_visual == null) return;

            // Step 1 — the SDK's own flag. Necessary and, on its own, not sufficient: the visual
            // only acts on it inside HandleUpdated, which runs off the controller's WhenUpdated
            // event, so whether the mesh disappears this frame depends on that event firing again
            // after this ran.
            _visual.ForceOffVisibility = ControllerVisualSuppression.ForceOffVisibility(hidden);

            // Step 2 — remove the only thing that can turn the mesh back on. OnDisable
            // unsubscribes, so nothing re-activates the root after this.
            _visual.enabled = ControllerVisualSuppression.VisualComponentEnabled(hidden);

            // Step 3 — and now deactivating the children is final.
            bool active = ControllerVisualSuppression.MeshRootActive(hidden);
            Transform t = _visual.transform;
            for (int i = 0; i < t.childCount; i++)
                t.GetChild(i).gameObject.SetActive(active);
        }
    }
}
