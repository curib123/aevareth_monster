using System;
using Aevareth.Core;
using UnityEngine;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.Globalization;
using System.Runtime.InteropServices;
#endif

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
        public static event Action Changed;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        static AevarethUiPreferences()
        {
#if UNITY_EDITOR
            if (JourneySavePaths.IsTestSession) return;
            const string root = @"Software\Unity\UnityEditor\";
#else
            const string root = @"Software\";
#endif
            if (!JourneySavePaths.UsesLegacyDesktopIdentity(Application.companyName, Application.productName)) return;
            string path = root + JourneySavePaths.LegacyDesktopCompany + @"\";
            string previousPath = path + JourneySavePaths.PreviousProductTitle;
            string originalPath = path + JourneySavePaths.LegacyDesktopProduct;
            bool imported = false;
            foreach (string key in new[] { MutedKey, ReducedMotionKey, ReducedFlashKey, UiVolumeKey, MusicVolumeKey, WorldSfxVolumeKey })
            {
                if (PlayerPrefs.HasKey(key)) continue;
                if (!TryReadLegacyPreference(previousPath, key, out int value) &&
                    !TryReadLegacyPreference(originalPath, key, out value)) continue;
                if (key == MutedKey || key == ReducedMotionKey || key == ReducedFlashKey)
                    PlayerPrefs.SetInt(key, value);
                else PlayerPrefs.SetFloat(key, BitConverter.Int32BitsToSingle(value));
                imported = true;
            }
            if (imported) PlayerPrefs.Save();
        }

        private static bool TryReadLegacyPreference(string path, string key, out int value)
        {
            // Unity's Windows PlayerPrefs append a DJB2-XOR hash to each value name.
            uint hash = 5381;
            foreach (char character in key) hash = unchecked((hash * 33) ^ character);
            string name = key + "_h" + hash.ToString(CultureInfo.InvariantCulture);
            var currentUser = new IntPtr(unchecked((int)0x80000001));
            const uint registryDword = 0x00000010;
            uint size = sizeof(int);
            return RegGetValueW(currentUser, path, name, registryDword, IntPtr.Zero, out value, ref size) == 0;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegGetValueW(IntPtr key, string path, string name, uint flags, IntPtr type,
            out int value, ref uint size);
#endif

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
