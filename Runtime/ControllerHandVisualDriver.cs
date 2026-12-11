using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ControllerHandKit
{
    /// <summary>
    /// The one component a project drops on a rig: hides the controller meshes and styles the hands
    /// that replace them, at start and again on every scene load.
    ///
    /// It is ABSTRACT because the two things it needs — "which controller visuals are in this
    /// scene" and "which hands are the live ones" — are the only framework-specific questions in
    /// the whole kit. A subclass in <c>Adapters/</c> answers them; everything about WHEN the sweep
    /// runs, what it does, and how loudly it says what it found lives here and is shared.
    ///
    /// ⚠ START, NOT AWAKE. The SDK's visual components resolve their own fields in <c>Awake</c> and
    /// there is nothing to win by racing them. The flag is only read inside their update, so any
    /// time before the first frame is early enough.
    ///
    /// ⚠ A SWEEP, NOT SERIALIZED REFERENCES. The visuals and hands live inside a rig that is built
    /// per scene and is not this component's to hold references into — and in this project the rig
    /// is <c>DontDestroyOnLoad</c> and outlives the scene that authored it. The sweep runs once at
    /// start and once per scene load, never per frame.
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class ControllerHandVisualDriver : MonoBehaviour
    {
        [Header("Controller meshes")]
        [Tooltip("Untick to let the controller meshes render again — the honest way to get them " +
                 "back, since the SDK's own flag cannot be saved and so cannot be un-set by hand " +
                 "either. Takes effect on the next apply (a scene load, or Play).")]
        [SerializeField] private bool _hideControllerMeshes = true;

        [Header("Hand style")]
        [Tooltip("Style pushed onto the live hands at runtime. Leave empty to make no runtime " +
                 "change at all — the material assigned in the scene by the kit's editor tooling " +
                 "is the primary route, and this is the live tweak on top of it.")]
        [SerializeField] private HandVisualStyleProfile _handStyle;

        [Header("Timing")]
        [Tooltip("Re-apply whenever another scene is loaded. ⚠ Leave this ON in any project that " +
                 "loads scenes additively: a rig arriving later brings controller visuals that " +
                 "did not exist when this started, and they would render their meshes in that " +
                 "scene only — which reads as a per-scene wiring mistake rather than as timing.")]
        [SerializeField] private bool _reapplyOnSceneLoad = true;

        [Tooltip("Log one line per apply naming what was found and changed. On by default: every " +
                 "failure this component guards against is invisible, so a sweep that found zero " +
                 "controller visuals has to be able to say so.")]
        [SerializeField] private bool _logResult = true;

        private HandVisualStyleProfile _runtimeFallback;

        /// <summary>
        /// The controller meshes to hide. Return an empty set rather than null if there are none —
        /// "none found" is a legitimate answer that this class reports, not an error.
        /// </summary>
        protected abstract IReadOnlyList<IControllerVisualHider> CollectControllerVisuals();

        /// <summary>
        /// The LIVE hands, and only those. ⚠ A rig routinely carries hand visuals that are not
        /// hands — ghost copies used as pointer reticles, parked under inactive branches. Styling
        /// them costs nothing visible and hides the fact that the real hands were missed, so the
        /// resolver must be structural (active in hierarchy, has a renderer, under the interaction
        /// rig) and never "every hand-shaped component in the scene".
        /// </summary>
        protected abstract IReadOnlyList<IHandVisualStyleTarget> CollectHandVisuals();

        public bool HideControllerMeshes
        {
            get => _hideControllerMeshes;
            set => _hideControllerMeshes = value;
        }

        /// <summary>
        /// The style in force. Falls back to a runtime instance ONLY when a subclass asks for one
        /// via <see cref="StyleOrFallback"/> — an unassigned profile here means "do not restyle at
        /// runtime", which is different from "restyle with defaults" and is the safer default for
        /// a component added to a rig whose hands somebody else already authored.
        /// </summary>
        public HandVisualStyleProfile HandStyle
        {
            get => _handStyle;
            set => _handStyle = value;
        }

        private void Start() => Apply();

        private void OnEnable()
        {
            if (_reapplyOnSceneLoad) SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (_runtimeFallback != null) Destroy(_runtimeFallback);
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (ControllerVisualSuppression.ShouldReapplyOnSceneLoad(
                    _reapplyOnSceneLoad, isActiveAndEnabled))
            {
                Apply();
            }
        }

        /// <summary>
        /// Hide the controller meshes and, if a style profile is assigned, push it onto the live
        /// hands. Public so a project can re-run it after building a rig of its own.
        /// </summary>
        public void Apply()
        {
            IReadOnlyList<IControllerVisualHider> visuals = CollectControllerVisuals();
            int hidden = ControllerVisualSuppression.Apply(visuals, _hideControllerMeshes);

            int handsStyled = 0;
            int slots = 0;

            if (_handStyle != null)
            {
                if (HandVisualStyleApplier.WouldRenderNothing(_handStyle))
                {
                    Debug.LogWarning(
                        $"[ControllerHandKit] '{_handStyle.name}' has zero opacity or a fully " +
                        "transparent fill, so applying it would leave invisible hands — which " +
                        "looks exactly like hand tracking having dropped out. Skipped.", this);
                }
                else
                {
                    foreach (IHandVisualStyleTarget hand in CollectHandVisuals())
                    {
                        int written = HandVisualStyleApplier.Apply(hand, _handStyle);
                        if (written <= 0) continue;

                        handsStyled++;
                        slots = written;
                    }
                }
            }

            if (!_logResult) return;

            if (hidden == 0)
            {
                Debug.LogWarning(
                    "[ControllerHandKit] Found NO controller visuals to hide. Either the rig is " +
                    "not loaded yet, or this project does not draw controllers at all. If the " +
                    "controllers are visible in the headset, the resolver is looking in the " +
                    "wrong place — this is the one failure that is silent otherwise.", this);
            }
            else
            {
                Debug.Log(
                    $"[ControllerHandKit] {(_hideControllerMeshes ? "Hid" : "Restored")} " +
                    $"{hidden} controller visual(s); styled {handsStyled} hand(s)" +
                    (handsStyled > 0 ? $" ({slots} slots each)." : "."), this);
            }
        }

        /// <summary>
        /// The assigned profile, or a runtime default created once and destroyed with this
        /// component. For subclasses and tooling that genuinely need a style rather than the
        /// option of none. ⚠ Never call from <c>OnValidate</c>.
        /// </summary>
        protected HandVisualStyleProfile StyleOrFallback()
        {
            if (_handStyle != null) return _handStyle;

            if (_runtimeFallback == null)
                _runtimeFallback = HandVisualStyleProfile.CreateRuntimeFallback();

            return _runtimeFallback;
        }
    }
}
