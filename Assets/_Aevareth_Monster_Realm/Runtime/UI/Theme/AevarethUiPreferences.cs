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
            }
        }

        private static void SetFlag(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static float ClampVolume(float value) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 1f : Mathf.Clamp01(value);
    }
}
