using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// One import policy for every live skill cue (the five cast phases of each production skill and the
    /// persistent-status hit/exit cues): 48 kHz mono PCM, decompressed on load, loaded only when its cast
    /// starts. Short combat cues then play without a decode stall and with sample-exact transients (their
    /// beats are baked against the animation, tools/audio/render-skill-sfx.py). Force To Mono stays off (the
    /// masters are mono), so Unity never rescales them (its Normalize option only acts while forcing to mono).
    /// Explicit and idempotent: only importer settings change; GUIDs and references stay.
    /// </summary>
    public static class SkillCueImportAuthoring
    {
        public const string CatalogPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Skills/ElementalSkillPresentations.asset";

        /// <summary>The clips the saved skill prefabs actually play, in a stable order.</summary>
        public static IReadOnlyList<AudioClip> LiveCues()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(CatalogPath) ??
                throw new InvalidOperationException("Missing the skill presentation catalog.");
            var clips = new List<AudioClip>();
            foreach (var skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id) ?? throw new InvalidOperationException("No presentation for " + skill.Id);
                for (int phase = 0; phase < 4; phase++) clips.Add(prefab.Cue(phase));
                clips.Add(prefab.RecoveryCue);
                if (prefab.ComboImpactCue != null) clips.Add(prefab.ComboImpactCue);
                clips.AddRange(prefab.ImpactStrikeCues);
                clips.AddRange(prefab.BlockStrikeCues);
                var aura = prefab.GetComponentInChildren<SkillStatusPresentation>(true)?.Aura;
                if (aura != null && (aura.HasShieldOrbit || aura.HasWaterBuff))
                {
                    clips.Add(aura.HitCue);
                    clips.Add(aura.ExitCue);
                    continue;
                }
                foreach (var art in prefab.GetComponentsInChildren<SkillPersistentArtwork>(true))
                {
                    clips.Add(art.HitCue);
                    clips.Add(art.ExitCue);
                }
            }
            if (clips.Any(clip => clip == null)) throw new InvalidOperationException("A skill prefab is missing a cue.");
            return clips.Distinct().ToArray();
        }

        public static bool Conforms(AudioImporter importer)
        {
            var settings = importer.defaultSampleSettings;
            return !importer.forceToMono && !importer.loadInBackground &&
                settings.loadType == AudioClipLoadType.DecompressOnLoad &&
                settings.compressionFormat == AudioCompressionFormat.PCM &&
                settings.sampleRateSetting == AudioSampleRateSetting.PreserveSampleRate &&
                !settings.preloadAudioData &&
                !importer.ContainsSampleSettingsOverride("Android");
        }

        [MenuItem("Tools/Aevareth/Skills/Apply Skill Cue Import Settings")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession: true);
            int changed = 0;
            var paths = LiveCues().Select(AssetDatabase.GetAssetPath).ToArray();
            foreach (string path in paths)
            {
                if (ConfigureClip(path)) changed++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("SKILL_CUE_IMPORT cues=" + paths.Length + " changed=" + changed);
        }

        internal static bool ConfigureClip(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter ??
                throw new InvalidOperationException("Not an audio clip: " + path);
            if (Conforms(importer)) return false;
            importer.forceToMono = false;
            importer.loadInBackground = false;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = false;
            importer.defaultSampleSettings = settings;
            importer.ClearSampleSettingOverride("Android");
            importer.SaveAndReimport();
            return true;
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SkillCueImportAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();
    }
}
