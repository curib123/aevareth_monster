using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit authoring of Skyfang Blitz (Air, direct): the monster leaps, vanishes inside a tornado,
    /// then dive-kicks the target with a sonic boom. The saved prefab belongs to the Inspector once created;
    /// rerunning only configures importers and registers the skill. Artwork and cues come from
    /// tools/artwork/skyfang-blitz.py and tools/audio/skyfang-blitz.py.
    /// </summary>
    public static class SkyfangBlitzAuthoring
    {
        public const string Id = "air-skyfang-blitz";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/SkyfangBlitz/skyfang-blitz-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_air-skyfang-blitz.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_air-skyfang-blitz-small.png";
        private const string AudioRoot = Root + "Audio/Skills/V2/air-skyfang-blitz-";
        private const string ThemePath = Root + "Resources/Aevareth/UI/AevarethUiTheme.asset";
        public const string Prefab = ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab";
        private static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery" };
        private const float Duration = 2.4f;
        private const float Preparation = .10f, Release = .56f, Contact = .70f, Recovery = .86f;

        [MenuItem("Tools/Aevareth/Skills/Author Skyfang Blitz Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Air || skill.Kind != SkillKind.Direct)
                throw new InvalidOperationException("Skyfang Blitz must be an Air direct skill in the catalog.");
            ConfigureImporters();
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            else UpgradeSavedPrefab();
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null)
                throw new InvalidOperationException("The Skyfang Blitz prefab is incomplete.");
            Register(presentation);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_SKYFANG_BLITZ_AUTHORED: importers, prefab, catalog, rune library and theme icon are in place.");
        }

        private static void ConfigureImporters()
        {
            SpriteSheet(Sheet);
            SingleSprite(Icon, 512);
            SingleSprite(SmallIcon, 256);
            foreach (string phase in Phases)
            {
                string path = AudioRoot + phase + ".wav";
                var importer = AssetImporter.GetAtPath(path) as AudioImporter ??
                    throw new InvalidOperationException("Missing Skyfang Blitz cue: " + path);
                var settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
        }

        private static void SpriteSheet(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
                throw new InvalidOperationException("Missing Skyfang Blitz atlas: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            Common(importer, 2048);
            importer.SaveAndReimport();
        }

        private static void SingleSprite(string path, int size)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter ??
                throw new InvalidOperationException("Missing Skyfang Blitz icon: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            Common(importer, size);
            importer.SaveAndReimport();
        }

        private static void Common(TextureImporter importer, int size)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = size;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = size,
                format = TextureImporterFormat.ASTC_6x6, compressionQuality = 65
            });
        }

        // Large enough to read around a big near companion; the monster itself is hidden by CasterOpacity.
        private static readonly Vector2 TornadoSize = new Vector2(760, 800), BurstSize = new Vector2(800, 840);
        private static readonly Vector2 FirstTornadoSize = new Vector2(600, 640), FirstBurstSize = new Vector2(640, 680);

        // Visible while it leaps, gone once the funnel has closed around it, back as the funnel bursts.
        private static AnimationCurve Vanish() => Curve(0, 1, .32f, 1, .37f, 0, Release, 0, .585f, 1, 1, 1);

        /// <summary>Narrow upgrade of the first saved prefab: only untouched generated values change.</summary>
        private static void UpgradeSavedPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var score = root.GetComponent<SkillAuthoredSequence>();
                if (score == null) throw new InvalidOperationException("The Skyfang Blitz prefab has no authored sequence.");
                bool dirty = false;
                if (score.CasterOpacity == null || score.CasterOpacity.keys.All(k => Mathf.Approximately(k.value, 1)))
                {
                    score.CasterOpacity = Vanish();
                    dirty = true;
                }
                foreach (var track in score.Sprites)
                {
                    if (track.Image == null) continue;
                    string name = track.Image.name;
                    if ((name == "Tornado forms around the monster" || name == "Tornado spins") && track.Size == FirstTornadoSize)
                    { track.Size = TornadoSize; dirty = true; }
                    else if (name == "Funnel bursts open" && track.Size == FirstBurstSize)
                    { track.Size = BurstSize; dirty = true; }
                }
                if (!dirty) return;
                score.ResetEffect();
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not upgrade the Skyfang Blitz prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CreatePrefab(BattleSkill skill)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon) ?? throw new InvalidOperationException("Missing icon: " + Icon);
            var clips = Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
                throw new InvalidOperationException("Missing Skyfang Blitz cue: " + phase)).ToArray();
            var frames = ImportFrames(Sheet, "skyfang-blitz");
            if (frames.Length != 16) throw new InvalidOperationException("Skyfang Blitz needs 16 atlas frames.");
            var root = new GameObject("Skyfang Blitz Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                // Crouch, leap clear of the arena, hang inside the tornado, then dive onto the contact marker.
                score.CasterAdvance = Curve(0, 0, .16f, -.04f, .30f, -.04f, Release, 0, Contact, 1, .76f, .97f, .90f, .18f, 1, 0);
                score.CasterLift = Curve(0, 0, .14f, -14, .30f, 300, .40f, 340, Release, 340, Contact, 0, .76f, 10, Recovery, 0, 1, 0);
                score.CasterLean = Curve(0, 0, .14f, -8, .30f, -12, Release, -6, .66f, 48, Contact, 40, .80f, 6, 1, 0);
                score.CasterScaleX = Curve(0, 1, .14f, 1.08f, .30f, .94f, .40f, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .14f, .90f, .30f, 1.12f, .40f, 1, 1, 1);
                score.CameraZoom = Curve(0, 1, .30f, 1.02f, Release, 1, Contact, 1.08f, Recovery, 1.02f, 1, 1);
                score.CameraShake = Curve(0, 0, .66f, 0, Contact, 16, .80f, 5, 1, 0);
                score.CasterOpacity = Vanish();
                var caster = SkillAuthoredSequence.Anchor.Caster;
                var target = SkillAuthoredSequence.Anchor.Target;
                var gather = Track(root, "Wind gathers underfoot", frames.Take(4).ToArray(), caster, .02f, .26f,
                    new Vector2(520, 520), new Vector2(0, -110), 8, false, false,
                    Curve(0, .7f, 1, 1.05f), Curve(0, 0, .2f, 1, .8f, 1, 1, 0));
                // The tornado is nearly opaque: it is what hides the leaping monster.
                var forming = Track(root, "Tornado forms around the monster", frames.Skip(4).Take(2).ToArray(), caster, .30f, .38f,
                    TornadoSize, Vector2.zero, 14, false, false,
                    Curve(0, .8f, 1, 1), Curve(0, .6f, 1, 1));
                var spin = Track(root, "Tornado spins", frames.Skip(6).Take(4).ToArray(), caster, .38f, Release,
                    TornadoSize, Vector2.zero, 12, true, false,
                    Curve(0, 1, 1, 1.03f), Curve(0, 1, .85f, 1, 1, .75f));
                var burst = Track(root, "Funnel bursts open", frames.Skip(10).Take(1).ToArray(), caster, Release, .62f,
                    BurstSize, Vector2.zero, 6, false, false,
                    Curve(0, 1, 1, 1.35f), Curve(0, .8f, 1, 0));
                // Head of the fang lands on the monster; the trail streams behind it along the dive.
                var dive = Track(root, "Fang dive trail", frames.Skip(11).Take(2).ToArray(), caster, Release, .73f,
                    new Vector2(560, 560), new Vector2(-130, 23), 12, false, false,
                    Curve(0, .85f, 1, 1.05f), Curve(0, 0, .15f, 1, .8f, 1, 1, 0));
                dive.Rotation = Curve(0, 22, 1, 22);
                var boom = Track(root, "Sonic boom", frames.Skip(13).Take(3).ToArray(), target, Contact, 1,
                    new Vector2(700, 700), new Vector2(0, -10), 6, false, false,
                    Curve(0, .7f, .3f, 1.05f, 1, 1.2f), Curve(0, 1, .55f, 1, 1, 0));
                score.Sprites = new[] { gather, forming, spin, burst, dive, boom };
                view.Configure(skill, null, null, icon, clips[0], clips[1], clips[2], Duration, clips[3], clips[4]);
                view.ConfigureSequence(null, Preparation, Release, Contact, Recovery, 1f, .09f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.75f, .95f, 1f),
                    new Color(.02f, .06f, .09f, .6f), new Color(1, 1, 1, .9f), 1.2f, new Vector2(0, -60), "Impact wind shards");
                SkillPresentationPolishAuthoring.AddDirectTargetReaction(score, Contact, Recovery, 34, 8, -5);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save the Skyfang Blitz prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void Register(BattleSkillPresentation presentation)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath) ??
                throw new InvalidOperationException("Missing the skill presentation catalog.");
            var prefabs = BattleSkills.All.Select(s => s.Id == Id ? presentation : catalog.Find(s.Id)).ToArray();
            if (prefabs.Any(p => p == null)) throw new InvalidOperationException("A catalogued skill is missing its presentation.");
            catalog.Configure(prefabs);
            EditorUtility.SetDirty(catalog);
            var runes = AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset");
            if (runes != null) { runes.Configure(prefabs); EditorUtility.SetDirty(runes); }
            var theme = AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(ThemePath);
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon);
            if (theme != null && theme.FindSprite("rune_" + Id) == null)
            {
                var serialized = new SerializedObject(theme);
                var sprites = serialized.FindProperty("_sprites");
                sprites.arraySize++;
                var entry = sprites.GetArrayElementAtIndex(sprites.arraySize - 1);
                entry.FindPropertyRelative("Id").stringValue = "rune_" + Id;
                entry.FindPropertyRelative("Sprite").objectReferenceValue = icon;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
