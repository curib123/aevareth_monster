using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aevareth.UI
{
    /// <summary>
    /// Applies the effective graphics tier: URP render scale (UI stays at native resolution because the
    /// canvases are overlay/camera-independent of the 3D scale) and the frame-rate cap. Driven by AppRoot.
    /// </summary>
    public static class GraphicsQualityService
    {
        private static GraphicsGovernor _governor;
        private static GraphicsTier _applied = (GraphicsTier)(-1);
        private static int _appliedFps = -1;
        private static float _originalScale = -1f;
        private static int _critical;
        private static bool _subscribed;

        public static event Action<GraphicsTier> TierChanged;

        /// <summary>Overrides device detection in tests. Null uses the real device.</summary>
        public static GraphicsDeviceInfo? DeviceOverride;

        public static GraphicsTier Tier { get; private set; } = GraphicsTier.High;
        public static GraphicsPreset Preset => GraphicsPreset.For(Tier);
        public static bool IsAuto => AevarethUiPreferences.GraphicsMode == GraphicsQualityMode.Auto;

        /// <summary>Particle density multiplier for the active tier; reduced-flash halves nothing here, callers combine.</summary>
        public static float ParticleDensity => Preset.ParticleDensity;

        /// <summary>Quality changes are deferred while any cinematic holds this.</summary>
        public static void BeginCritical() => _critical++;
        public static void EndCritical() { if (_critical > 0) _critical--; }

        public static void Tick(float unscaledDelta)
        {
            Ensure();
            if (IsAuto && _governor != null && _governor.Sample(unscaledDelta, _critical > 0))
                Apply(_governor.Tier);
        }

        /// <summary>Re-reads the saved choice, e.g. after the Settings panel changed it.</summary>
        public static void Refresh()
        {
            Ensure();
            var mode = AevarethUiPreferences.GraphicsMode;
            Apply(mode == GraphicsQualityMode.Auto ? _governor.Tier : (GraphicsTier)((int)mode - 1));
        }

        public static void Release()
        {
            if (_subscribed) { AevarethUiPreferences.Changed -= Refresh; _subscribed = false; }
            RestoreScale();
            _governor = null; _applied = (GraphicsTier)(-1); _appliedFps = -1;
        }

        private static void Ensure()
        {
            if (_governor != null) return;
            var ceiling = GraphicsCapability.Ceiling(DeviceOverride ?? GraphicsDeviceInfo.Read());
            // Auto starts one step below the ceiling when uncertain so a weak guess never hurts first impressions.
            var start = ceiling == GraphicsTier.High ? GraphicsTier.Medium : ceiling;
            _governor = new GraphicsGovernor(start, ceiling);
            if (!_subscribed) { AevarethUiPreferences.Changed += Refresh; _subscribed = true; }
            var mode = AevarethUiPreferences.GraphicsMode;
            Apply(mode == GraphicsQualityMode.Auto ? start : (GraphicsTier)((int)mode - 1));
        }

        private static void Apply(GraphicsTier tier)
        {
            var preset = GraphicsPreset.For(tier);
            int fps = AevarethUiPreferences.FpsLimit > 0 ? AevarethUiPreferences.FpsLimit : preset.TargetFps;
            bool changed = tier != _applied;
            Tier = tier;
            if (changed || fps != _appliedFps)
            {
                Application.targetFrameRate = fps;
                _appliedFps = fps;
            }
            if (changed)
            {
                SetScale(preset.RenderScale);
                _applied = tier;
                TierChanged?.Invoke(tier);
            }
        }

        private static void SetScale(float scale)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                if (_originalScale < 0f) _originalScale = urp.renderScale;
                urp.renderScale = scale;
            }
        }

        private static void RestoreScale()
        {
            if (_originalScale >= 0f && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = _originalScale;
            _originalScale = -1f;
        }
    }
}
