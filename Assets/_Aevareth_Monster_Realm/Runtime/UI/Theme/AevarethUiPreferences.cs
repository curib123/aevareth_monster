using System;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Uses the existing presentation preference keys without changing journey saves.</summary>
    public static class AevarethUiPreferences
    {
        public static string MutedKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.Muted");
        public static string ReducedMotionKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.ReducedMotion");
        public static string ReducedFlashKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.ReducedFlash");
        public static string UiVolumeKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.UiVolume");
        public static string MusicVolumeKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.MusicVolume");
        public static string WorldSfxVolumeKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.WorldSfxVolume");
        public static string GraphicsModeKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.GraphicsMode");
        public static string FpsLimitKey { get; } = JourneySavePaths.PreferenceKey("Aevareth.Presentation.FpsLimit");
        public static event Action Changed;

        /// <summary>Auto (0) unless the player picked a preset; unknown stored values fall back to Auto.</summary>
        public static GraphicsQualityMode GraphicsMode
        {
            get
            {
                int v = PlayerPrefs.GetInt(GraphicsModeKey, 0);
                return v >= 0 && v <= 3 ? (GraphicsQualityMode)v : GraphicsQualityMode.Auto;
            }
            set { PlayerPrefs.SetInt(GraphicsModeKey, (int)value); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        /// <summary>0 follows the preset; otherwise a frame-rate cap in FPS.</summary>
        public static int FpsLimit
        {
            get { int v = PlayerPrefs.GetInt(FpsLimitKey, 0); return v < 0 ? 0 : Mathf.Min(v, 240); }
            set { PlayerPrefs.SetInt(FpsLimitKey, Mathf.Clamp(value, 0, 240)); PlayerPrefs.Save(); Changed?.Invoke(); }
        }

        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MutedKey, 0) != 0;
            set => SetFlag(MutedKey, value);
        }

        public static bool ReducedMotion
        {
            get => PlayerPrefs.GetInt(ReducedMotionKey, 0) != 0;
            set => SetFlag(ReducedMotionKey, value);
        }

        public static bool ReducedFlash
        {
            get => PlayerPrefs.GetInt(ReducedFlashKey, 0) != 0;
            set => SetFlag(ReducedFlashKey, value);
        }

        public static float UiVolume
        {
            get => ClampVolume(PlayerPrefs.GetFloat(UiVolumeKey, 1f));
            set
            {
                PlayerPrefs.SetFloat(UiVolumeKey, ClampVolume(value));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float MusicVolume
        {
            get => ClampVolume(PlayerPrefs.GetFloat(MusicVolumeKey, .35f), .35f);
            set => SetVolume(MusicVolumeKey, value, .35f);
        }

        public static float WorldSfxVolume
        {
            get => ClampVolume(PlayerPrefs.GetFloat(WorldSfxVolumeKey, .8f), .8f);
            set => SetVolume(WorldSfxVolumeKey, value, .8f);
        }

        private static void SetVolume(string key, float value, float fallback)
        {
            PlayerPrefs.SetFloat(key, ClampVolume(value, fallback));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void SetFlag(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static float ClampVolume(float value, float fallback = 1f) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : Mathf.Clamp01(value);
    }
}
