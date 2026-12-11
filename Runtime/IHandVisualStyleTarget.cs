using System.Collections.Generic;
using UnityEngine;

namespace ControllerHandKit
{
    /// <summary>
    /// One rendered hand a <see cref="HandVisualStyleProfile"/> can be applied to.
    ///
    /// The kit never touches a renderer, a material or a shader directly: it hands named colour and
    /// float slots to this seam and the adapter decides what a "slot" is on its framework's hand
    /// shader. That is what lets the same profile drive a Meta hand mesh here and something else in
    /// the next project without the profile changing.
    ///
    /// ⚠ THE STYLE MUST NOT BE WRITTEN INTO A PACKAGE-CACHE MATERIAL. The stock hand material lives
    /// under <c>Library/PackageCache</c>, which is regenerated on reimport — every edit made there
    /// is silently thrown away, usually on somebody else's machine. The kit's editor tooling
    /// creates its OWN material asset inside the kit folder and assigns that; this runtime seam is
    /// for live tweaks on top of it, not for authoring.
    /// </summary>
    public interface IHandVisualStyleTarget
    {
        /// <summary>A human name for reports — "which hand did this actually recolour?"</summary>
        string Describe { get; }

        /// <summary>
        /// False once the underlying renderer has gone. Hands are rebuilt with the rig, so a
        /// resolved target is only good for as long as the scene that produced it.
        /// </summary>
        bool IsValid { get; }

        /// <summary>Write one named colour slot. Unknown names are ignored, not an error.</summary>
        void SetColor(string property, Color value);

        /// <summary>Write one named float slot. Unknown names are ignored, not an error.</summary>
        void SetFloat(string property, float value);

        /// <summary>
        /// Enable exactly these shader keywords and leave every other keyword alone.
        ///
        /// ⚠ Keywords are the half of a hand shader that fails silently: the gradient, fresnel and
        /// outline features are compiled out unless their keyword is on, so a profile whose colours
        /// are all perfect renders as a flat untinted mesh with nothing logged.
        /// </summary>
        void EnableKeywords(IReadOnlyList<string> keywords);
    }
}
