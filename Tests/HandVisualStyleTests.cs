using System.Collections.Generic;
using ControllerHandKit.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace ControllerHandKit.Tests
{
    /// <summary>
    /// The style layer's rules, tested without a renderer.
    ///
    /// WHY THESE ARE WORTH TESTING AT ALL. Every fault this layer can have is invisible from
    /// outside a headset: a slot missed leaves one colour of a seven-colour hand shader at the
    /// stock pink and reads as a lighting problem; a keyword left off compiles the feature out so
    /// all seven land correctly and nothing changes on screen; a fully transparent profile draws
    /// nothing, which looks exactly like tracking having dropped out. All of it is decidable from
    /// the profile alone — so it is decided here, in half a second, rather than on a device.
    /// </summary>
    public class HandVisualStyleTests
    {
        private HandVisualStyleProfile _profile;

        [SetUp]
        public void SetUp() => _profile = HandVisualStyleProfile.CreateRuntimeFallback();

        [TearDown]
        public void TearDown()
        {
            if (_profile != null) Object.DestroyImmediate(_profile);
        }

        // ── the defaults are the product ────────────────────────────────────────

        [Test]
        public void The_default_profile_is_a_white_opaque_glove()
        {
            Assert.AreEqual(Color.white, _profile.PrimaryColor,
                "The default fill is the whole reason this kit exists: the stock hand is a pink " +
                "skin tone, and in a clinical simulator that reads as a toy rather than as the " +
                "wearer's own gloved hand.");

            Assert.AreEqual(1f, _profile.Opacity, 1e-5f);
            Assert.AreEqual(1f, _profile.GlobalOpacity, 1e-5f,
                "BOTH opacities have to be 1 for a solid glove. Setting only one leaves the hand " +
                "translucent, which looks like the profile did not take at all.");
        }

        [Test]
        public void The_outline_is_darker_than_the_fill()
        {
            float fill = _profile.PrimaryColor.grayscale;
            float outline = _profile.OutlineColor.grayscale;

            Assert.Less(outline, fill,
                "The outline is the ONLY thing separating a white hand from a pale surgical " +
                "drape. Lighten it to match the fill and the hand silhouette disappears over the " +
                "drapes — with nothing logged, because the material is exactly what it was asked " +
                "to be.");
        }

        [Test]
        public void The_gradient_has_some_range_so_the_hand_keeps_its_form()
        {
            Assert.AreNotEqual(_profile.TopColor, _profile.BottomColor,
                "A hand painted one flat white loses knuckles and fingers under theatre lighting. " +
                "A few percent between top and bottom is what keeps it readable without tinting " +
                "the glove.");
        }

        [Test]
        public void The_default_profile_asks_for_no_shader_keywords()
        {
            CollectionAssert.IsEmpty(_profile.Keywords,
                "Empty is the measured default, not a gap. The hand shader this kit was written " +
                "against declares exactly one local keyword and it is not a colour feature — the " +
                "three keywords still sitting on the SDK's own stock hand material are orphans " +
                "from an older revision of that shader, which select nothing and which Unity " +
                "files under invalid keywords. Shipping them as a default would propagate dead " +
                "data that reads like a requirement.");
        }

        [Test]
        public void A_keyword_the_shader_never_declares_is_refused_rather_than_written()
        {
            Assert.IsFalse(HandMaterialFactory.ShaderDeclaresKeyword(null, "_ANYTHING"));

            Shader shader = HandMaterialFactory.FindHandShader();
            if (shader == null) Assert.Ignore("No hand shader installed in this project.");

            Assert.IsFalse(HandMaterialFactory.ShaderDeclaresKeyword(shader, "_COLORGRADIENT_ON"),
                "This is the check that stops the kit copying the stock material's dead keywords " +
                "forward. Material.EnableKeyword never refuses an unknown name — it stores it as " +
                "an invalid keyword that selects nothing, forever, with no error.");
        }

        [Test]
        public void The_keyword_list_handed_out_is_a_copy()
        {
            var so = new UnityEditor.SerializedObject(_profile);
            SerializedPropertySetKeyword(so, "AUTHORED");

            string[] first = _profile.Keywords;
            Assert.AreEqual(1, first.Length);
            first[0] = "MUTATED";

            CollectionAssert.DoesNotContain(_profile.Keywords, "MUTATED",
                "Keywords must be handed out as a copy. A caller that trimmed the list it was " +
                "given would be editing the profile ASSET, from code, with no undo entry and no " +
                "sign in the inspector until somebody reopens it.");
        }

        // ── the mapping ─────────────────────────────────────────────────────────

        [Test]
        public void Every_colour_the_profile_holds_reaches_a_named_slot()
        {
            IReadOnlyList<ColorSlot> slots = HandVisualStyleApplier.ColorSlots(_profile);

            var byName = new Dictionary<string, Color>();
            foreach (ColorSlot slot in slots) byName[slot.Property] = slot.Value;

            Assert.AreEqual(_profile.PrimaryColor,
                byName[HandVisualStyleApplier.ColorPrimaryProperty]);
            Assert.AreEqual(_profile.SecondaryColor,
                byName[HandVisualStyleApplier.ColorSecondaryProperty]);
            Assert.AreEqual(_profile.BaseColor,
                byName[HandVisualStyleApplier.ColorProperty]);
            Assert.AreEqual(_profile.TopColor,
                byName[HandVisualStyleApplier.ColorTopProperty]);
            Assert.AreEqual(_profile.BottomColor,
                byName[HandVisualStyleApplier.ColorBottomProperty]);
            Assert.AreEqual(_profile.OutlineColor,
                byName[HandVisualStyleApplier.OutlineColorProperty]);
            Assert.AreEqual(_profile.GlowColor,
                byName[HandVisualStyleApplier.GlowColorProperty]);

            Assert.AreEqual(7, slots.Count,
                "One slot per authored colour. A profile field with no slot is an authored value " +
                "that silently does nothing — the inspector shows it, the hand ignores it.");
        }

        [Test]
        public void The_wrist_fade_is_authored_and_reaches_its_own_slot()
        {
            var byName = new Dictionary<string, float>();
            foreach (FloatSlot slot in HandVisualStyleApplier.FloatSlots(_profile))
                byName[slot.Property] = slot.Value;

            Assert.IsTrue(byName.ContainsKey(HandVisualStyleApplier.WristFadeProperty),
                "The wrist fade has to be a WRITTEN slot, not a shader default left where it " +
                "fell. A freshly created material takes the shader's own 0.5 for this property, " +
                "which is neither the SDK's stock value nor anything anybody authored — and " +
                "nothing in the project reports it.");

            Assert.AreEqual(0f, byName[HandVisualStyleApplier.WristFadeProperty], 1e-5f,
                "0 matches the SDK's own stock hand material. ⚠ READ THE SIGN BEFORE CHANGING " +
                "IT: the shader takes saturate(fingerGlowMask.a + wristFade), so 0 is the value " +
                "that ALLOWS the wrist to fade and 1 is the one that forces it opaque. With no " +
                "mask assigned — which is this kit's material — the alpha saturates to 1 at every " +
                "value and the field is inert, so neither number can be blamed for a wrist that " +
                "still fades.");

            Assert.AreEqual(5, HandVisualStyleApplier.FloatSlots(_profile).Count,
                "One slot per authored scalar. A profile field with no slot is an authored value " +
                "that silently does nothing.");
        }

        [Test]
        public void A_null_profile_maps_to_nothing_rather_than_throwing()
        {
            Assert.IsEmpty(HandVisualStyleApplier.ColorSlots(null));
            Assert.IsEmpty(HandVisualStyleApplier.FloatSlots(null),
                "A missing profile is an authoring gap the caller reports — not an exception " +
                "halfway through a scene sweep that leaves one hand styled and the other not.");
        }

        [Test]
        public void An_invisible_profile_is_refused_rather_than_applied()
        {
            Assert.IsFalse(HandVisualStyleApplier.WouldRenderNothing(_profile));

            Assert.IsTrue(HandVisualStyleApplier.WouldRenderNothing(null));

            var transparent = HandVisualStyleProfile.CreateRuntimeFallback();
            try
            {
                var so = new UnityEditor.SerializedObject(transparent);
                so.FindProperty("_opacity").floatValue = 0f;
                so.ApplyModifiedPropertiesWithoutUndo();

                Assert.IsTrue(HandVisualStyleApplier.WouldRenderNothing(transparent),
                    "A zero-opacity profile draws NOTHING, which inside a headset is " +
                    "indistinguishable from hand tracking having dropped out. The caller has to " +
                    "be given the chance to say so instead of rendering an invisible hand.");
            }
            finally
            {
                Object.DestroyImmediate(transparent);
            }
        }

        // ── the seam ────────────────────────────────────────────────────────────

        [Test]
        public void Applying_a_profile_writes_keywords_first_then_every_slot()
        {
            var target = new RecordingTarget();

            int written = HandVisualStyleApplier.Apply(target, _profile);

            Assert.AreEqual(12, written, "7 colours + 5 scalars.");
            Assert.AreEqual("keywords", target.Order[0],
                "Keywords must be enabled BEFORE the colours: writing a colour into a shader " +
                "feature that is still compiled out is the failure that leaves a perfectly " +
                "authored profile changing nothing at all.");
        }

        [Test]
        public void Applying_to_an_invalid_target_writes_nothing()
        {
            var target = new RecordingTarget { Valid = false };

            Assert.AreEqual(0, HandVisualStyleApplier.Apply(target, _profile),
                "Hands are rebuilt with the rig, so a resolved target is only good for the scene " +
                "that produced it. A stale one must be skipped, not written through.");
            Assert.IsEmpty(target.Order);
        }

        // ── the editor factory's refusals ───────────────────────────────────────

        [Test]
        public void The_factory_names_at_least_one_hand_shader_to_look_for()
        {
            CollectionAssert.IsNotEmpty(HandMaterialFactory.HandShaderNames,
                "The material must keep the SDK's OWN hand shader, resolved by name from the " +
                "installed package — never a copied shader file and never a substitute lit " +
                "shader, which renders a hand that is wrong in a dozen small ways nobody can name.");
        }

        [Test]
        public void Describing_a_missing_material_says_nothing_rather_than_throwing()
        {
            Assert.IsEmpty(HandMaterialFactory.DescribeMaterial(null));
        }

        /// <summary>
        /// Author one keyword onto a profile through its serialized field — the same route the
        /// inspector uses, so the test exercises the asset rather than a setter written for it.
        /// </summary>
        private static void SerializedPropertySetKeyword(
            UnityEditor.SerializedObject profile, string keyword)
        {
            UnityEditor.SerializedProperty keywords = profile.FindProperty("_keywords");
            keywords.arraySize = 1;
            keywords.GetArrayElementAtIndex(0).stringValue = keyword;
            profile.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── a target that only remembers ────────────────────────────────────────

        private class RecordingTarget : IHandVisualStyleTarget
        {
            public readonly List<string> Order = new List<string>();
            public readonly List<string> Keywords = new List<string>();

            public bool Valid = true;

            public string Describe => "recording target";
            public bool IsValid => Valid;

            public void SetColor(string property, Color value) => Order.Add(property);

            public void SetFloat(string property, float value) => Order.Add(property);

            public void EnableKeywords(IReadOnlyList<string> keywords)
            {
                Order.Add("keywords");
                Keywords.AddRange(keywords);
            }
        }
    }
}
