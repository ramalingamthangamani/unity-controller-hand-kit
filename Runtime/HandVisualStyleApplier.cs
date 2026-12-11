using System.Collections.Generic;
using UnityEngine;

namespace ControllerHandKit
{
    /// <summary>One named colour the profile wants written.</summary>
    public readonly struct ColorSlot
    {
        public readonly string Property;
        public readonly Color Value;

        public ColorSlot(string property, Color value)
        {
            Property = property;
            Value = value;
        }

        public override string ToString() => $"{Property} = {Value}";
    }

    /// <summary>One named scalar the profile wants written.</summary>
    public readonly struct FloatSlot
    {
        public readonly string Property;
        public readonly float Value;

        public FloatSlot(string property, float value)
        {
            Property = property;
            Value = value;
        }

        public override string ToString() => $"{Property} = {Value}";
    }

    /// <summary>
    /// Turns a <see cref="HandVisualStyleProfile"/> into the named slots a hand shader actually
    /// reads, and pushes them at an <see cref="IHandVisualStyleTarget"/>.
    ///
    /// WHY THE MAPPING IS A PURE FUNCTION AND NOT A FEW LINES INSIDE THE ADAPTER. Every fault this
    /// layer can have is silent: a slot spelled wrong writes nothing and logs nothing; a slot
    /// missed leaves one colour of a seven-colour hand shader at the stock pink, which reads as a
    /// lighting problem; a keyword left off compiles the gradient out so all seven colours land
    /// correctly and change nothing on screen. None of that is visible without a headset — but all
    /// of it is decidable from the profile alone, which is why <see cref="ColorSlots"/> and
    /// <see cref="FloatSlots"/> take no scene, touch no renderer, and are covered by tests.
    ///
    /// ⚠ THE SLOT NAMES BELONG TO THE HAND SHADER, NOT TO THIS KIT. They match the hand shader
    /// that shipped with the XR SDK this was written against. A different hand shader is a
    /// different set of names — that is a job for the adapter, which may ignore any slot it does
    /// not recognise (see <see cref="IHandVisualStyleTarget.SetColor"/>: unknown names are ignored,
    /// never an error, because an adapter that threw on the first unknown slot would refuse to
    /// style a hand it could have styled 90% of).
    /// </summary>
    public static class HandVisualStyleApplier
    {
        // The shader slots, named once. A literal repeated at the call site is the spelling
        // mistake that writes nothing and says nothing.
        public const string ColorProperty = "_Color";
        public const string ColorPrimaryProperty = "_ColorPrimary";
        public const string ColorSecondaryProperty = "_ColorSecondary";
        public const string ColorTopProperty = "_ColorTop";
        public const string ColorBottomProperty = "_ColorBottom";
        public const string OutlineColorProperty = "_OutlineColor";
        public const string GlowColorProperty = "_GlowColor";

        public const string OpacityProperty = "_Opacity";
        public const string GlobalOpacityProperty = "_GlobalOpacity";
        public const string OutlineOpacityProperty = "_OutlineOpacity";
        public const string OutlineWidthProperty = "_OutlineWidth";
        public const string WristFadeProperty = "_WristFade";

        /// <summary>
        /// Every colour slot the profile drives, in a fixed order so a report reads the same way
        /// twice. Null profile returns an empty list rather than throwing: a missing profile is an
        /// authoring gap the caller should report, not a crash halfway through a scene sweep that
        /// leaves one hand styled and the other not.
        /// </summary>
        public static IReadOnlyList<ColorSlot> ColorSlots(HandVisualStyleProfile profile)
        {
            if (profile == null) return new ColorSlot[0];

            return new[]
            {
                new ColorSlot(ColorProperty, profile.BaseColor),
                new ColorSlot(ColorPrimaryProperty, profile.PrimaryColor),
                new ColorSlot(ColorSecondaryProperty, profile.SecondaryColor),
                new ColorSlot(ColorTopProperty, profile.TopColor),
                new ColorSlot(ColorBottomProperty, profile.BottomColor),
                new ColorSlot(OutlineColorProperty, profile.OutlineColor),
                new ColorSlot(GlowColorProperty, profile.GlowColor),
            };
        }

        /// <summary>Every scalar slot the profile drives, same contract as <see cref="ColorSlots"/>.</summary>
        public static IReadOnlyList<FloatSlot> FloatSlots(HandVisualStyleProfile profile)
        {
            if (profile == null) return new FloatSlot[0];

            return new[]
            {
                new FloatSlot(OpacityProperty, profile.Opacity),
                new FloatSlot(GlobalOpacityProperty, profile.GlobalOpacity),
                new FloatSlot(OutlineOpacityProperty, profile.OutlineOpacity),
                new FloatSlot(OutlineWidthProperty, profile.OutlineWidth),
                new FloatSlot(WristFadeProperty, profile.WristFade),
            };
        }

        /// <summary>
        /// True when this profile is worth applying at all. A profile whose fill is fully
        /// transparent, or whose opacity is zero, produces an invisible hand — which is a real
        /// authoring mistake that looks exactly like tracking having dropped out, so the caller is
        /// given the chance to say so instead of rendering nothing.
        /// </summary>
        public static bool WouldRenderNothing(HandVisualStyleProfile profile)
        {
            if (profile == null) return true;

            return profile.Opacity <= 0f
                   || profile.GlobalOpacity <= 0f
                   || profile.PrimaryColor.a <= 0f;
        }

        /// <summary>
        /// Push the profile onto one target. Returns the number of slots written, so a caller can
        /// say "styled 2 hands, 11 slots each" rather than "done".
        ///
        /// Keywords are enabled BEFORE the colours, deliberately — writing a colour into a feature
        /// that is still compiled out is the exact failure mode described on the class summary,
        /// and doing it in this order means a target that only ever reads keywords at assignment
        /// time still sees them.
        /// </summary>
        public static int Apply(IHandVisualStyleTarget target, HandVisualStyleProfile profile)
        {
            if (target == null || !target.IsValid || profile == null) return 0;

            target.EnableKeywords(profile.Keywords);

            int written = 0;

            foreach (ColorSlot slot in ColorSlots(profile))
            {
                target.SetColor(slot.Property, slot.Value);
                written++;
            }

            foreach (FloatSlot slot in FloatSlots(profile))
            {
                target.SetFloat(slot.Property, slot.Value);
                written++;
            }

            return written;
        }
    }
}
