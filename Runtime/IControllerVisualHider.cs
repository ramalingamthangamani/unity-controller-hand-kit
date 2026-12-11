namespace ControllerHandKit
{
    /// <summary>
    /// One controller mesh that can be shown or hidden.
    ///
    /// WHY THIS IS AN INTERFACE AND NOT A REFERENCE TO THE SDK'S OWN COMPONENT. The component that
    /// draws a controller belongs to whichever XR framework the host project happens to use, and
    /// this kit's whole claim is that it does not care. The adapter wraps that component and this
    /// is the only shape the kit ever sees.
    ///
    /// ⚠ THE CONTRACT IS "MAKE IT STAY HIDDEN", NOT "SET A FLAG". On the Meta Interaction SDK the
    /// obvious lever — <c>ForceOffVisibility</c> — is an auto-property with no backing serialized
    /// field, so it cannot be stored in a scene and is gone by the next load; and the visual's own
    /// update calls <c>SetActive(true)</c> on its mesh root every frame while the controller is
    /// connected, so deactivating the mesh by hand is undone before anyone sees it. An
    /// implementation that only writes the flag looks correct and does nothing. It must do
    /// whatever it takes, and be safe to call again — see
    /// <see cref="ControllerVisualSuppression"/> for the three-step recipe that actually holds.
    /// </summary>
    public interface IControllerVisualHider
    {
        /// <summary>
        /// A human name for reports and errors. A suppression sweep that says "hid 2 visuals"
        /// without saying WHICH is indistinguishable from one that hid the wrong two.
        /// </summary>
        string Describe { get; }

        /// <summary>True while this hider still points at something that exists.</summary>
        bool IsValid { get; }

        /// <summary>
        /// Hide or show the controller mesh, durably. Called once at start and once per scene
        /// load — never per frame — so it must leave the mesh in a state that survives the
        /// framework's own next update.
        /// </summary>
        void SetControllerVisualHidden(bool hidden);
    }
}
