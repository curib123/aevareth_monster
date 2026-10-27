using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Uses the existing presentation preference keys without changing journey saves.</summary>
    public static class AevarethUiPreferences
    {
        public const string MutedKey = "Aevareth.Presentation.Muted";
        public const string ReducedMotionKey = "Aevareth.Presentation.ReducedMotion";
        public const string ReducedFlashKey = "Aevareth.Presentation.ReducedFlash";
        public const string UiVolumeKey = "Aevareth.Presentation.UiVolume";
        public const string MusicVolumeKey = "Aevareth.Presentation.MusicVolume";
        public const string WorldSfxVolumeKey = "Aevareth.Presentation.WorldSfxVolume";
        public static event Action Changed;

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
