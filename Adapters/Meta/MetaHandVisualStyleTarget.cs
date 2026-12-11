using System.Collections.Generic;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta
{
    /// <summary>
    /// One rendered hand mesh, wrapped so a <see cref="HandVisualStyleProfile"/> can be pushed onto
    /// it at runtime.
    ///
    /// ⚠ THIS WRITES TO MATERIAL INSTANCES, NOT TO THE SHARED MATERIAL. Touching
    /// <c>sharedMaterial</c> from play mode edits the ASSET — and if that asset is the SDK's own
    /// stock hand material it lives under <c>Library/PackageCache</c>, where the edit is wiped on
    /// the next reimport with nothing logged. Reading <c>renderer.materials</c> instantiates a
    /// per-renderer copy, which is the correct scope for a live tweak: it dies with the scene and
    /// cannot corrupt an asset.
    ///
    /// ⚠ UNKNOWN SLOTS ARE IGNORED, DELIBERATELY. A hand shader from a different SDK version has a
    /// different set of properties, and a target that threw on the first unrecognised name would
    /// refuse to style a hand it could have styled nine tenths of. <c>HasProperty</c> is the check,
    /// so a missing slot is a no-op rather than a Unity warning per frame.
    /// </summary>
    public sealed class MetaHandVisualStyleTarget : IHandVisualStyleTarget
    {
        private readonly Renderer _renderer;
        private readonly string _label;

        public MetaHandVisualStyleTarget(Renderer renderer, string label = null)
        {
            _renderer = renderer;
            _label = label;
        }

        public string Describe =>
            _renderer == null ? "<destroyed>" : (_label ?? _renderer.name);

        public bool IsValid => _renderer != null;

        public void SetColor(string property, Color value)
        {
            if (_renderer == null || string.IsNullOrEmpty(property)) return;

            foreach (Material material in _renderer.materials)
            {
                if (material == null || !material.HasProperty(property)) continue;
                material.SetColor(property, value);
            }
        }

        public void SetFloat(string property, float value)
        {
            if (_renderer == null || string.IsNullOrEmpty(property)) return;

            foreach (Material material in _renderer.materials)
            {
                if (material == null || !material.HasProperty(property)) continue;
                material.SetFloat(property, value);
            }
        }

        public void EnableKeywords(IReadOnlyList<string> keywords)
        {
            if (_renderer == null || keywords == null) return;

            foreach (Material material in _renderer.materials)
            {
                if (material == null) continue;

                foreach (string keyword in keywords)
                {
                    if (string.IsNullOrEmpty(keyword)) continue;
                    material.EnableKeyword(keyword);
                }
            }
        }
    }
}
