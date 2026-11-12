using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class SkillAuthoredSequence
    {
        /// <summary>
        /// An elemental shader glow drawn just behind one existing sprite track. Every sample copies that track's current
        /// frame, visibility, position, size, rotation, scale and opacity, so the glow can never drift from the original
        /// animation; only its strength curve and tint are its own. The original frames are never recoloured or replaced.
        /// </summary>
        [Serializable]
        public sealed class GlowTrack
        {
            [Tooltip("Authored glow Image (shared 'Aevareth/UI/Skill Elemental Glow' material), placed just before its source in the hierarchy.")]
            public Image Image;
            public SkillGlowLayer Layer;
            [Tooltip("Index of the existing sprite track this glow mirrors frame-for-frame.")]
            public int Source;
            [Tooltip("Glow strength over the cast's normalized time, sampled from the battle clock: buildup, release, contact, fade.")]
            public AnimationCurve Intensity = AnimationCurve.Linear(0, 0, 1, 0);
            public Color Tint = Color.white;
            [Tooltip("Glow size relative to the source frame. 1 keeps the frame's own outline.")]
            [Range(1f, 1.3f)] public float Spread = 1f;
        }

        [Tooltip("Elemental shader glows mirroring existing sprite tracks. Presentation only.")]
        public GlowTrack[] Glows = Array.Empty<GlowTrack>();
        [Tooltip("Glows draw at this Unity quality level and above (0 Very Low .. 5 Ultra); 1 turns them off only at Very Low. Android builds default to Medium (2).")]
        [Range(0, 5)] public int GlowMinimumQuality = 1;

        private void SampleGlows(float time, float duration, bool reduced, bool softFlash)
        {
            bool quality = QualitySettings.GetQualityLevel() >= GlowMinimumQuality;
            // The elemental motion follows the battle clock; Reduced Motion and Reduced Flash hold it still.
            float clock = reduced || softFlash ? 0f : Mathf.Max(0f, time * duration);
            foreach (var glow in Glows)
            {
                if (glow.Image == null) continue;
                var source = glow.Source >= 0 && glow.Source < Sprites.Length ? Sprites[glow.Source] : null;
                var image = source?.Image;
                float strength = 0f;
                if (quality && image != null && image.enabled && image.sprite != null && (glow.Layer == null || glow.Layer.CanRender))
                    strength = Mathf.Clamp01(glow.Intensity.Evaluate(time)) * Mathf.Clamp01(image.color.a) * (softFlash ? .45f : 1f);
                bool visible = strength > .002f;
                glow.Image.enabled = visible;
                if (!visible) continue;
                glow.Image.sprite = image.sprite;
                RectTransform from = image.rectTransform, to = glow.Image.rectTransform;
                to.anchoredPosition = from.anchoredPosition;
                to.sizeDelta = from.sizeDelta * Mathf.Max(1f, glow.Spread);
                to.localRotation = from.localRotation;
                to.localScale = from.localScale;
                Color tint = glow.Tint;
                tint.a *= strength;
                glow.Image.color = tint;
                if (glow.Layer != null) glow.Layer.SetClock(clock);
            }
        }

        private void ResetGlows()
        {
            foreach (var glow in Glows)
            {
                if (glow.Image == null) continue;
                glow.Image.enabled = false;
                if (glow.Layer != null) glow.Layer.SetClock(0f);
            }
        }
    }
}
