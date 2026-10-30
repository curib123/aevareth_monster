using System;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Import only the new soundtrack and non-skill library; original UI/skill imports stay untouched.</summary>
    public sealed class GameAudioImportPolicy : AssetPostprocessor
    {
        public const string MusicRoot = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/Music/";
        public const string SfxRoot = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Audio/Sfx/";
        private void OnPreprocessAudio()
        {
            bool music = assetPath.StartsWith(MusicRoot, StringComparison.Ordinal);
            if (!music && !assetPath.StartsWith(SfxRoot, StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter;
            var settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = .65f;
            settings.preloadAudioData = !music;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 48000;
            importer.defaultSampleSettings = settings;
            importer.SetOverrideSampleSettings("Android", settings);
            importer.forceToMono = !music;
            importer.loadInBackground = music;
        }
    }
}
