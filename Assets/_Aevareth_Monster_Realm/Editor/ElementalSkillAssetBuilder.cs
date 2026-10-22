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
        public const string ArtworkRoot = Root + "/Art/UI/Skills";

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
                    string path = AudioRoot + "/" + element.ToString().ToLowerInvariant() + (palette == 0 ? "-" : "-variant-") + phaseName + ".wav";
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
                string artworkPath = ArtworkRoot + "/" + skill.Id + ".png";
                WriteIfChanged(artworkPath, DrawArtwork(skill));
                Sprite artwork = ImportSprite(artworkPath);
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
                    bool ultimate = skill.Role == SkillRole.Ultimate;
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
        }

        [MenuItem("Tools/Aevareth/Refresh Skill Prefab Rule Metadata")]
        public static void RefreshRuleMetadata()
        {
            int changed = 0;
            foreach (BattleSkill skill in BattleSkills.All)
            {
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

        private static byte[] DrawArtwork(BattleSkill skill)
        {
            const int size = 192;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[size * size];
                Color tint = BattleSkillGraphic.ElementColor(skill.Element);
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 point = new Vector2((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                    float radius = point.magnitude;
                    float angle = Mathf.Atan2(point.y, point.x);
                    float ring = Coverage(Mathf.Abs(radius - 0.83f), 0.012f);
                    ring = Mathf.Max(ring, Coverage(Mathf.Abs(radius - 0.74f), 0.007f) * 0.7f);
                    float ornaments = Coverage(Mathf.Abs(radius - 0.89f), 0.02f) *
                        Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * (5f + (int)skill.Kind))), 16f);
                    float glyph = ElementGlyph(skill.Element, point / 0.62f);
                    if (skill.Behavior != SkillBehavior.Standard)
                    {
                        float marks = Coverage(Mathf.Abs(radius - .59f), .017f) *
                            Mathf.Pow(Mathf.Max(0f, Mathf.Cos(angle * (3f + (int)skill.Role))), 8f);
                        ornaments = Mathf.Max(ornaments, marks);
                    }
                    float halo = Mathf.Exp(-radius * radius * 7f) * 0.18f;
                    Color color = Color.Lerp(tint, new Color(1f, 0.89f, 0.59f), Mathf.Clamp01(ring + ornaments));
                    color = Color.Lerp(color, Color.white, glyph * 0.3f);
                    color.a = Mathf.Clamp01(Mathf.Max(glyph, Mathf.Max(ring * 0.9f, ornaments)) + halo);
                    pixels[y * size + x] = color;
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                return texture.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        private static float ElementGlyph(MapElement element, Vector2 p)
        {
            float radius = p.magnitude;
            float angle = Mathf.Atan2(p.y, p.x);
            switch (element)
            {
                case MapElement.Grass:
                    return Mathf.Max(Coverage(Mathf.Abs(p.x + p.y * 0.25f) + p.y * p.y * 0.55f, 0.38f),
                        Coverage(SegmentDistance(p, new Vector2(-0.3f, -0.8f), new Vector2(0.3f, 0.8f)), 0.035f));
                case MapElement.Water:
                    return p.y < -0.85f || p.y > 0.95f ? 0f :
                        Coverage(new Vector2(p.x / Mathf.Max(0.1f, 0.7f - p.y * 0.48f), (p.y + 0.22f) / 0.72f).magnitude, 1f);
                case MapElement.Fire:
                    return Mathf.Max(Flame(p, 0f, 1f), Mathf.Max(Flame(p, -0.36f, 0.63f), Flame(p, 0.35f, 0.75f)));
                case MapElement.Air:
                    float wind = 0f;
                    for (int i = 0; i < 3; i++)
                    {
                        float height = (i - 1) * 0.36f;
                        wind = Mathf.Max(wind, Coverage(SegmentDistance(p, new Vector2(-0.8f + i * 0.16f, height),
                            new Vector2(0.35f + i * 0.12f, height)), 0.055f));
                        if (p.x > 0.35f + i * 0.12f)
                            wind = Mathf.Max(wind, Coverage(Mathf.Abs(Vector2.Distance(p,
                                new Vector2(0.35f + i * 0.12f, height + 0.16f)) - 0.16f), 0.045f));
                    }
                    return wind;
                case MapElement.Electric:
                    return Mathf.Max(Coverage(SegmentDistance(p, new Vector2(0.35f, 0.9f), new Vector2(-0.3f, 0f)), 0.12f),
                        Mathf.Max(Coverage(SegmentDistance(p, new Vector2(-0.3f, 0f), new Vector2(0.3f, 0.05f)), 0.12f),
                        Coverage(SegmentDistance(p, new Vector2(0.3f, 0.05f), new Vector2(-0.28f, -0.9f)), 0.12f)));
                case MapElement.Ice:
                    float crystal = 0f;
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        Vector2 tip = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        crystal = Mathf.Max(crystal, Coverage(SegmentDistance(p, Vector2.zero, tip * 0.83f), 0.04f));
                        Vector2 branch = new Vector2(Mathf.Cos(a + 0.6f), Mathf.Sin(a + 0.6f));
                        crystal = Mathf.Max(crystal, Coverage(SegmentDistance(p, tip * 0.5f, tip * 0.5f + branch * 0.25f), 0.03f));
                    }
                    return crystal;
                case MapElement.Light:
                    return Mathf.Max(Coverage(radius, 0.36f),
                        Coverage(radius, 0.88f) * Coverage(Mathf.Abs(Mathf.Sin(angle * 4f)) * radius, 0.055f));
                case MapElement.Dark:
                    return Mathf.Min(Coverage(radius, 0.82f), 1f - Coverage((p - new Vector2(0.35f, 0.23f)).magnitude, 0.7f));
                case MapElement.Poison:
                    return Mathf.Max(Coverage((p - new Vector2(-0.37f, 0.36f)).magnitude, 0.26f),
                        Mathf.Max(Coverage((p - new Vector2(0.32f, 0.5f)).magnitude, 0.2f),
                        Coverage((p - new Vector2(0.04f, -0.25f)).magnitude, 0.49f)));
                case MapElement.Psychic:
                    return Mathf.Max(Coverage(Mathf.Abs(new Vector2(p.x, p.y * 2f).magnitude - 0.8f), 0.065f),
                        Mathf.Max(Coverage(radius, 0.23f), Coverage(Mathf.Abs(radius - 1f), 0.025f) * 0.65f));
                default: return 0f;
            }
        }

        private static float Flame(Vector2 point, float x, float height)
        {
            float y = (point.y + 0.6f) / height;
            if (y < 0f || y > 1.6f) return 0f;
            float width = Mathf.Sin(y / 1.6f * Mathf.PI) * 0.24f;
            return Coverage(Mathf.Abs(point.x - x - Mathf.Sin(y * 3f) * 0.12f), width);
        }

        private static float SegmentDistance(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float t = Mathf.Clamp01(Vector2.Dot(point - from, delta) / delta.sqrMagnitude);
            return Vector2.Distance(point, from + delta * t);
        }

        private static float Coverage(float distance, float width) => Mathf.Clamp01((width - distance) * 96f + 0.5f);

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
