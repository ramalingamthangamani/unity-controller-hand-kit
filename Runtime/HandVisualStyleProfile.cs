using UnityEngine;

namespace ControllerHandKit
{
    /// <summary>
    /// The look of a rendered hand, as DATA.
    ///
    /// The stock hand that ships with an XR SDK is a styled asset — the one this kit was written
    /// against is pink, translucent and glossy — and in a clinical simulator that reads as a cartoon
    /// hand rather than as a gloved one. The fix is not a code change per project: it is a profile
    /// asset per project, which is why every slot here is authored rather than compiled.
    ///
    /// ⚠ THE PROFILE IS NOT THE MATERIAL. It is the source the kit's editor tooling writes a real
    /// material asset FROM, and the source a live tweak pushes through
    /// <see cref="IHandVisualStyleTarget"/>. The material asset has to exist because the SDK's own
    /// hand material lives in the package cache, which is wiped on reimport — every edit made there
    /// is silently thrown away, usually on somebody else's machine.
    ///
    /// House profile-SO pattern: a component with no profile assigned falls back to
    /// <see cref="CreateRuntimeFallback"/>, so these field initialisers — not a second copy of the
    /// numbers in a MonoBehaviour — are the single source of the defaults.
    /// ⚠ Never <c>CreateInstance</c> from <c>OnValidate</c>; it runs during deserialization.
    /// </summary>
    [CreateAssetMenu(
        fileName = "HandVisualStyleProfile",
        menuName = "Controller Hand Kit/Hand Visual Style Profile",
        order = 0)]
    public class HandVisualStyleProfile : ScriptableObject
    {
        // ── Fill ────────────────────────────────────────────────────────────────

        [Header("Fill  (⚠ not every hand shader has these — see the gradient below)")]
        [Tooltip("The main hand colour. White reads as a surgical glove; the stock SDK value is a " +
                 "pink skin tone, which is the one thing that makes a controller-driven hand look " +
                 "like a toy rather than like the wearer's own.\n\n" +
                 "⚠ THE HAND SHADER SHIPPING TODAY DOES NOT DECLARE THIS SLOT — it colours the " +
                 "hand from the GRADIENT pair below, and the primary/secondary/base slots survive " +
                 "only as orphaned values inside the old stock material. They are kept here " +
                 "because other hand shaders (and older revisions of this one) do use them, and a " +
                 "slot the shader lacks is skipped rather than written. If editing this changes " +
                 "nothing on screen, that is why — the tooling reports every slot it skipped.")]
        [SerializeField] private Color _primaryColor = Color.white;

        [Tooltip("The second fill colour the hand shader blends toward across the mesh. Keep it " +
                 "at or near the primary unless a two-tone glove is wanted — a large gap between " +
                 "them reads as dirt on the hand.")]
        [SerializeField] private Color _secondaryColor = Color.white;

        [Tooltip("The shader's plain base colour slot. Written alongside the primary because " +
                 "which of the two a given hand shader actually samples depends on its keywords, " +
                 "and a profile that sets only one recolours some hands and not others.")]
        [SerializeField] private Color _baseColor = Color.white;

        // ── Gradient ────────────────────────────────────────────────────────────

        [Header("Gradient (wrist to fingertip)")]
        [Tooltip("Top of the gradient. A hand painted one flat white loses all of its form under " +
                 "theatre lighting — a few percent between top and bottom is what keeps knuckles " +
                 "and fingers readable without tinting the glove.")]
        [SerializeField] private Color _topColor = new Color(0.98f, 0.98f, 0.99f, 1f);

        [Tooltip("Bottom of the gradient, toward the wrist. Slightly darker than the top for the " +
                 "same reason.")]
        [SerializeField] private Color _bottomColor = new Color(0.86f, 0.87f, 0.89f, 1f);

        // ── Silhouette ──────────────────────────────────────────────────────────

        [Header("Silhouette")]
        [Tooltip("Outline colour. ⚠ This is the ONLY thing separating a white hand from a pale " +
                 "surgical drape, so it is deliberately DARKER than the fill rather than lighter. " +
                 "Match it to the fill and the hand vanishes over the drapes with nothing logged.")]
        [SerializeField] private Color _outlineColor = new Color(0.45f, 0.46f, 0.48f, 1f);

        [Tooltip("Outline opacity. 0 removes the silhouette entirely — see the warning above.")]
        [Range(0f, 1f)]
        [SerializeField] private float _outlineOpacity = 1f;

        [Tooltip("Outline width in metres. The stock value is about 1.4 mm; wider reads as a " +
                 "cartoon ink line, narrower disappears at arm length on a mobile render scale.")]
        [Range(0f, 0.01f)]
        [SerializeField] private float _outlineWidth = 0.0018f;

        // ── Wrist ───────────────────────────────────────────────────────────────

        [Header("Wrist")]
        [Tooltip("How much the hand shader BLOCKS its own wrist fade. ⚠ READ THE SIGN: the shader " +
                 "computes the hand's alpha as saturate(fingerGlowMask.a + wristFade), so 1 forces " +
                 "an opaque wrist and 0 hands the whole decision to the mask — 0 is the value that " +
                 "ALLOWS the fade, not the one that removes it.\n\n" +
                 "0 here matches the SDK's own stock hand material, deliberately. ⚠ AND ON THIS " +
                 "KIT'S MATERIAL IT IS INERT EITHER WAY: the kit material assigns no finger glow " +
                 "mask, so the sampler falls back to the shader's declared default (white, alpha " +
                 "1) and the saturate pins the alpha at 1 for EVERY value of this field. The " +
                 "shader's own property default is 0.5, which is why a freshly created material " +
                 "carried 0.5 and why nobody could have seen a difference. If a wrist fade has to " +
                 "be removed for real, the levers are this field at 1 AND a mask; if the stock " +
                 "soft wrist is wanted back, assign the SDK's mask texture and leave this at 0.")]
        [Range(0f, 1f)]
        [SerializeField] private float _wristFade = 0f;

        // ── Glow ────────────────────────────────────────────────────────────────

        [Header("Glow")]
        [Tooltip("Colour of the shader's finger/pinch glow, where the hand shader has one. Left " +
                 "white so a glow authored elsewhere is not tinted by this profile.")]
        [SerializeField] private Color _glowColor = Color.white;

        // ── Opacity ─────────────────────────────────────────────────────────────

        [Header("Opacity")]
        [Tooltip("Per-hand opacity. The stock hand is translucent (0.79), which is a passthrough " +
                 "idea: in a fully virtual theatre it makes the glove look like a ghost and lets " +
                 "the instrument show through the fingers holding it.")]
        [Range(0f, 1f)]
        [SerializeField] private float _opacity = 1f;

        [Tooltip("Global opacity multiplier the hand shader applies on top of the per-hand one. " +
                 "Both must be 1 for a solid glove — setting only one leaves the hand translucent " +
                 "and looks like the profile did not take.")]
        [Range(0f, 1f)]
        [SerializeField] private float _globalOpacity = 1f;

        // ── Keywords ────────────────────────────────────────────────────────────

        [Header("Shader keywords")]
        [Tooltip("Keywords that must be ON for the slots above to be sampled at all — some hand " +
                 "shaders compile their gradient, fresnel or outline out unless a keyword is set, " +
                 "and a perfectly authored profile then renders as a flat untinted mesh with no " +
                 "error anywhere.\n\n" +
                 "⚠ EMPTY IS THE RIGHT DEFAULT, AND IT WAS MEASURED, NOT ASSUMED. The hand shader " +
                 "this kit was written against declares exactly ONE local keyword, and it is not " +
                 "a colour feature. The stock hand MATERIAL still carries three keywords from an " +
                 "older revision of that shader — they are orphans: the shader no longer names " +
                 "them, so they select nothing and Unity files them under invalid keywords. " +
                 "Copying them into a new material propagates dead data that reads like a " +
                 "requirement. Add a keyword here only after checking the shader declares it.")]
        [SerializeField] private string[] _keywords = new string[0];

        public Color PrimaryColor => _primaryColor;
        public Color SecondaryColor => _secondaryColor;
        public Color BaseColor => _baseColor;
        public Color TopColor => _topColor;
        public Color BottomColor => _bottomColor;
        public Color OutlineColor => _outlineColor;
        public float OutlineOpacity => _outlineOpacity;
        public float OutlineWidth => _outlineWidth;
        public float WristFade => _wristFade;
        public Color GlowColor => _glowColor;
        public float Opacity => _opacity;
        public float GlobalOpacity => _globalOpacity;

        /// <summary>
        /// Never null, and never the serialized array itself — a caller that trimmed the list it
        /// was handed would be editing the asset, from code, with no undo entry.
        /// </summary>
        public string[] Keywords => _keywords == null ? new string[0] : (string[])_keywords.Clone();

        /// <summary>
        /// The fallback a component uses when no profile asset is assigned, so the kit behaves
        /// correctly the moment a component is added rather than silently doing nothing.
        ///
        /// <c>HideAndDontSave</c> because it is not an asset and must never be written to one; the
        /// owner destroys it in <c>OnDestroy</c>. ⚠ Never call this from <c>OnValidate</c> —
        /// <c>OnValidate</c> runs during deserialization, where creating objects is not allowed.
        /// </summary>
        public static HandVisualStyleProfile CreateRuntimeFallback()
        {
            HandVisualStyleProfile profile = CreateInstance<HandVisualStyleProfile>();
            profile.name = "HandVisualStyleProfile (runtime default)";
            profile.hideFlags = HideFlags.HideAndDontSave;
            return profile;
        }
    }
}
