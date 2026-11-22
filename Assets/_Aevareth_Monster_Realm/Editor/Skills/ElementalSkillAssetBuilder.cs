using System;
using System.Collections.Generic;
using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit, repeatable authoring of original skill glyphs, synthesized cues and prefabs.</summary>
    public static class ElementalSkillAssetBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string CatalogPath = Root + "/Data/Adventure/Skills/ElementalSkillPresentations.asset";
        public const string AudioRoot = Root + "/Audio/Skills";
        public const string PrefabRoot = Root + "/Prefabs/Skills";
        public const string ArtworkRoot = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Skills";

        [MenuItem("Tools/Aevareth/Build Elemental Skill Assets")]
        public static void Build()
        {
            NativeSkillVfxSceneBuilder.RequireIsolation();
            EnsureFolder(Root + "/Data/Adventure/Skills");
            EnsureFolder(AudioRoot);
            EnsureFolder(PrefabRoot);
            EnsureFolder(ArtworkRoot);
            var cues = new Dictionary<int, AudioClip[]>();
            foreach (MapElement element in Elements.All)
            for (int palette = 0; palette < 2; palette++)
            {
                var clips = new AudioClip[5];
                for (int phase = 0; phase < clips.Length; phase++)
                {
                    string phaseName = phase == 0 ? "charge" : phase == 1 ? "release" : phase == 2 ? "impact" : phase == 3 ? "block" : "recovery";
                    string path = AudioRoot + "/" + (element == MapElement.Grass ? "grass" : Elements.AssetKey(element)) + (palette == 0 ? "-" : "-variant-") + phaseName + ".wav";
                    WriteIfChanged(path, Synthesize(element, phase, palette));
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = true;
                    importer.SaveAndReimport();
                    clips[phase] = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                }
                cues.Add((int)element * 2 + palette, clips);
            }

            var prefabs = new List<BattleSkillPresentation>();
            foreach (BattleSkill skill in BattleSkills.All)
            {
                if (skill.Readiness == SkillReadiness.ReadyForVisualProduction) continue;
                // Preserve existing prefab object identities and artist presentation tuning.
                var existing=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabRoot+"/"+skill.Id+".prefab");
                if(existing!=null){prefabs.Add(existing);continue;}
                string artworkPath = ArtworkRoot + "/rune_" + skill.Id + ".png";
                Sprite artwork = AssetDatabase.LoadAssetAtPath<Sprite>(artworkPath);
                if (artwork == null) throw new FileNotFoundException("Generate/import the original UI skill runes before building presentations.", artworkPath);
                var root = new GameObject(skill.DisplayName + " Presentation", typeof(RectTransform),
                    typeof(BattleSkillPresentation));
                root.layer = 5;
                try
                {
                    RectTransform rootRect = root.GetComponent<RectTransform>();
                    rootRect.sizeDelta = new Vector2(1080f, 1920f);
                    RectTransform screenRect = CreateRect("Arena Anticipation", root.transform);
                    Stretch(screenRect);
                    ArenaAnticipationGraphic anticipation = screenRect.gameObject.AddComponent<ArenaAnticipationGraphic>();
                    anticipation.raycastTarget = false;
                    Image sigil = CreateImage("Original Elemental Sigil", root.transform, artwork);
                    sigil.rectTransform.anchorMin = sigil.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                    sigil.rectTransform.sizeDelta = new Vector2(160f, 160f);
                    sigil.preserveAspect = true;
                    sigil.raycastTarget = false;
                    RectTransform effectRect = CreateRect("Elemental Charge Release Impact", root.transform);
                    Stretch(effectRect);
                    BattleSkillGraphic graphic = effectRect.gameObject.AddComponent<BattleSkillGraphic>();
                    graphic.raycastTarget = false;
                    BattleSkillPresentation presentation = root.GetComponent<BattleSkillPresentation>();
                    AudioClip[] clips = cues[(int)skill.Element * 2 + (skill.Behavior == SkillBehavior.Standard ? 0 : 1)];
                    float duration = skill.Kind == SkillKind.Direct ? 1.18f :
                        skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield ? 1.22f :
                        skill.UnlockLevel >= 40 ? 1.5f : 1.32f;
                    presentation.Configure(skill, graphic, sigil, artwork,
                        clips[0], clips[1], clips[2], duration, clips[3], clips[4]);
                    bool ultimate = false;
                    bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
                    float release = ultimate ? .38f : support ? .32f : skill.Kind == SkillKind.Direct ? .23f : .27f;
                    float contact = ultimate ? .64f : support ? .57f : skill.Kind == SkillKind.Direct ? .50f : .53f;
                    if (skill.Behavior != SkillBehavior.Standard) { release += .02f; contact += .02f; }
                    presentation.ConfigureSequence(anticipation, .08f, release, contact, ultimate ? .84f : .76f,
                        ultimate ? 1f : support ? .35f : .65f, ultimate ? .15f : support ? .06f : .09f);
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabRoot + "/" + skill.Id + ".prefab");
                    if (prefab == null) throw new InvalidOperationException("Cannot author skill prefab: " + skill.Id);
                    prefabs.Add(prefab.GetComponent<BattleSkillPresentation>());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }
            BattleSkillPresentationCatalog catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<BattleSkillPresentationCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.Configure(prefabs.ToArray());
            EditorUtility.SetDirty(catalog);
            EnsureFolder(Root + "/Resources/Aevareth");
            string runePath = Root + "/Resources/Aevareth/SkillRunes.asset";
            SkillRuneLibrary runes = AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(runePath);
            if (runes == null)
            {
                runes = ScriptableObject.CreateInstance<SkillRuneLibrary>();
                AssetDatabase.CreateAsset(runes, runePath);
            }
            runes.Configure(prefabs.ToArray());
            EditorUtility.SetDirty(runes);
            AssetDatabase.SaveAssets();
            Debug.Log("Authored " + prefabs.Count + " elemental skill prefabs, original glyphs and 100 layered sound cues, including recovery tails.");
            NativeSkillVfxSceneBuilder.Build();
            RefreshRuleMetadata();
            NativeSkillSoundBuilder.BuildAndBind();
            SkillCinematicAuthoring.UpgradeExistingPrefabs();
            SkillStatusAuthoring.UpgradeExistingPrefabs();
        }

        [MenuItem("Tools/Aevareth/Refresh Skill Prefab Rule Metadata")]
        public static void RefreshRuleMetadata()
        {
            int changed = 0;
            foreach (BattleSkill skill in BattleSkills.All)
            {
                if (skill.Readiness == SkillReadiness.ReadyForVisualProduction) continue;
                string path = PrefabRoot + "/" + skill.Id + ".prefab";
                var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                if (presentation == null) throw new InvalidOperationException("Missing skill prefab: " + path);
                var current = new SerializedObject(presentation);
                if (current.FindProperty("_powerPercent").intValue == skill.PowerPercent &&
                    current.FindProperty("_kind").intValue == (int)skill.Kind &&
                    current.FindProperty("_element").intValue == (int)skill.Element &&
                    current.FindProperty("_behavior").intValue == (int)skill.Behavior) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var serialized = new SerializedObject(root.GetComponent<BattleSkillPresentation>());
                    serialized.FindProperty("_powerPercent").intValue = skill.PowerPercent;
                    serialized.FindProperty("_kind").intValue = (int)skill.Kind;
                    serialized.FindProperty("_element").intValue = (int)skill.Element;
                    serialized.FindProperty("_behavior").intValue = (int)skill.Behavior;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Cannot refresh " + path);
                    changed++;
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Refreshed rule metadata on " + changed + " skill prefabs without changing presentation tuning.");
        }

        private static byte[] Synthesize(MapElement element, int phase, int palette)
        {
            const int rate = 22050;
            float duration = phase == 4 ? .18f : phase == 0 ? 0.38f : phase == 1 ? 0.24f : phase == 2 ? 0.32f : 0.29f;
            int count = Mathf.RoundToInt(rate * duration);
            uint noiseState = (uint)(7919 + (int)element * 104729 + phase * 1543 + palette * 65537);
            double frequency = (125.0 + (int)element * 31.0) * (palette == 0 ? 1.0 : 1.27);
            double oscillator = 0.0;
            double filteredNoise = 0.0;
            var samples = new short[count];
            double peak = 0.001;
            var wave = new double[count];
            for (int i = 0; i < count; i++)
            {
                double time = i / (double)rate;
                double age = i / (double)(count - 1);
                noiseState ^= noiseState << 13;
                noiseState ^= noiseState >> 17;
                noiseState ^= noiseState << 5;
                double noise = noiseState / (double)uint.MaxValue * 2.0 - 1.0;
                filteredNoise += (noise - filteredNoise) * (0.07 + (int)element * 0.018);
                double attack = Math.Min(1.0, time / 0.009);
                double edge = Math.Min(1.0, (duration - time) / 0.035);
                double envelope = attack * Math.Max(0.0, edge);
                double value;
                if (phase == 0)
                {
                    oscillator += Math.PI * 2.0 * frequency * (0.7 + age * 1.6) / rate;
                    value = (Math.Sin(oscillator) * 0.33 + Math.Sin(oscillator * 2.01) * 0.15 +
                        filteredNoise * 0.22) * Math.Sin(age * Math.PI * 0.85) * envelope;
                }
                else if (phase == 1)
                {
                    oscillator += Math.PI * 2.0 * frequency * (2.2 - age * 1.7) / rate;
                    value = (filteredNoise * 0.9 + Math.Sin(oscillator) * 0.23 +
                        Math.Sin(oscillator * 0.51) * 0.12) * Math.Pow(1.0 - age, 1.15) * envelope;
                }
                else if (phase == 2)
                {
                    oscillator += Math.PI * 2.0 * (frequency * 0.47 + 110.0 * Math.Exp(-age * 18.0)) / rate;
                    value = (noise * Math.Exp(-age * 22.0) * 0.42 + filteredNoise * Math.Exp(-age * 9.0) * 0.7 +
                        Math.Sin(oscillator) * Math.Exp(-age * 10.0) * 0.6 +
                        Math.Sin(time * frequency * Math.PI * 5.0) * Math.Exp(-age * 7.0) * 0.2) * envelope;
                }
                else if (phase == 4)
                {
                    value = (Math.Sin(time * frequency * Math.PI * 2.0) * .24 +
                        Math.Sin(time * frequency * Math.PI * 2.5) * .16 +
                        Math.Sin(time * frequency * Math.PI * 3.0) * .10) * Math.Exp(-age * 5.0) * envelope;
                }
                else
                {
                    value = (Math.Sin(time * frequency * Math.PI * 3.0) * 0.29 +
                        Math.Sin(time * frequency * Math.PI * 4.76) * 0.19 +
                        Math.Sin(time * frequency * Math.PI * 7.13) * 0.12 +
                        noise * Math.Exp(-age * 25.0) * 0.12) * Math.Exp(-age * 6.0) * envelope;
                }
                wave[i] = value;
                peak = Math.Max(peak, Math.Abs(value));
            }
            // Bounded, normalized PCM with quiet edges avoids clipping and abrupt playback clicks.
            double gain = 0.62 / Math.Max(0.7, peak);
            for (int i = 0; i < count; i++) samples[i] = (short)Math.Round(wave[i] * gain * short.MaxValue);
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                writer.Write(36 + count * 2);
                writer.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                writer.Write(count * 2);
                foreach (short sample in samples) writer.Write(sample);
                return stream.ToArray();
            }
        }

        private static void WriteIfChanged(string path, byte[] bytes)
        {
            if (File.Exists(path))
            {
                byte[] current = File.ReadAllBytes(path);
                bool equal = current.Length == bytes.Length;
                for (int i = 0; equal && i < current.Length; i++) equal &= current[i] == bytes[i];
                if (equal) return;
            }
            File.WriteAllBytes(path, bytes);
        }
    }
}
