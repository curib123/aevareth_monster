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
        private static int _originalFps = int.MinValue;
        private static float _holdUntil = -1f;
        private static bool _subscribed;

        public static event Action<GraphicsTier> TierChanged;

        /// <summary>Overrides device detection in tests. Null uses the real device.</summary>
        public static GraphicsDeviceInfo? DeviceOverride;

        public static GraphicsTier Tier { get; private set; } = GraphicsTier.High;
        public static GraphicsPreset Preset => GraphicsPreset.For(Tier);
        public static bool IsAuto => AevarethUiPreferences.GraphicsMode == GraphicsQualityMode.Auto;

        /// <summary>Secondary-particle multiplier for the active tier (1 on High). Callers combine it with reduced-flash rules.</summary>
        public static float ParticleDensity => Preset.ParticleDensity;

        /// <summary>Ambient world-particle multiplier for the active tier (1 on High).</summary>
        public static float EnvironmentDensity => Preset.EnvironmentDensity;

        /// <summary>
        /// The URP asset is shared project state in the Editor, so render scale is applied only in players unless a test opts in.
        /// Frame cap and every VFX density still follow the tier in the Editor.
        /// </summary>
        public static bool ApplyRenderScaleInEditor;

        /// <summary>
        /// Defers Auto changes for a cinematic (a skill cast or a capture). Time-bounded rather than counted, so a sequence
        /// interrupted without cleanup can never freeze quality; each new cinematic extends the hold.
        /// </summary>
        public static void HoldChanges(float seconds)
        {
            if (seconds > 0f) _holdUntil = Mathf.Max(_holdUntil, Time.unscaledTime + seconds);
        }

        public static bool ChangesHeld => Time.unscaledTime < _holdUntil;

        public static void Tick(float unscaledDelta)
        {
            Ensure();
            if (IsAuto && _governor != null && _governor.Sample(unscaledDelta, ChangesHeld))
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
            if (_originalFps != int.MinValue) Application.targetFrameRate = _originalFps;
            _originalFps = int.MinValue;
            _holdUntil = -1f;
            // Without a running app (Editor previews, EditMode), casts show their full authored quality.
            Tier = GraphicsTier.High;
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
                if (_originalFps == int.MinValue) _originalFps = Application.targetFrameRate;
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
            if (Application.isEditor && !ApplyRenderScaleInEditor) return;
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
