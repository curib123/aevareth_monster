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
    /// Explicit authoring of the production Lightning Strike presentation (Electric, ranged, 180% offence).
    /// An existing prefab belongs to the Inspector and is never rebuilt; the command only registers it.
    /// </summary>
    public static class LightningStrikeAuthoring
    {
        public const string Id = "electric-lightning-strike";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/LightningStrike/lightning-strike-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_electric-lightning-strike.png";
        private const string AudioRoot = Root + "Audio/Skills/V2/electric-lightning-strike-";
        public const string Prefab = ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab";
        private const float Duration = 2.6f;

        [MenuItem("Tools/Aevareth/Skills/Author Lightning Strike Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Electric || skill.Kind != SkillKind.Ranged || skill.PowerPercent != 180)
                throw new InvalidOperationException("Lightning Strike must be an Electric ranged 180% skill in the catalog.");
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            BindBlockCue();
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null)
                throw new InvalidOperationException("The Lightning Strike prefab is incomplete.");

            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            if (catalog == null) throw new InvalidOperationException("Missing the skill presentation catalog.");
            var prefabs = BattleSkills.All.Select(s => s.Id == Id ? presentation : catalog.Find(s.Id)).ToArray();
            if (prefabs.Any(p => p == null)) throw new InvalidOperationException("A catalogued skill is missing its presentation.");
            catalog.Configure(prefabs);
            EditorUtility.SetDirty(catalog);
            var runes = AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset");
            if (runes != null) { runes.Configure(prefabs); EditorUtility.SetDirty(runes); }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_LIGHTNING_STRIKE_AUTHORED: production prefab registered in the presentation catalog and rune library.");
        }

        // The dedicated block cue replaces only the temporary reuse of the impact clip.
        private static void BindBlockCue()
        {
            var block = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "block.wav") ??
                throw new InvalidOperationException("Missing Lightning Strike block cue.");
            var impact = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "impact.wav");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<BattleSkillPresentation>());
                var cues = serialized.FindProperty("_cues");
                var current = cues.GetArrayElementAtIndex(3);
                if (current.objectReferenceValue != impact) return; // A designer's choice stays intact.
                current.objectReferenceValue = block;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not bind the Lightning Strike block cue.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CreatePrefab(BattleSkill skill)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon) ?? throw new InvalidOperationException("Missing skill icon: " + Icon);
            var clips = new[] { "charge", "release", "impact", "recovery" }.Select(phase =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
                throw new InvalidOperationException("Missing Lightning Strike cue: " + phase)).ToArray();
            var frames = ImportFrames(Sheet, "lightning-strike");
            if (frames.Length != 16) throw new InvalidOperationException("Lightning Strike must have 16 atlas frames.");
            var root = new GameObject("Lightning Strike Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var sequence = root.AddComponent<SkillAuthoredSequence>();
                // Stationary caster; the charge forms above the target, a vertical bolt lands, then golden sparks fade.
                sequence.CasterAdvance = Curve(0, 0, 1, 0);
                sequence.CasterLift = Curve(0, 0, 1, 0);
                sequence.CasterLean = Curve(0, 0, 1, 0);
                sequence.CameraZoom = Curve(0, 1, .5f, 1.02f, .74f, 1.07f, 1, 1);
                sequence.CameraShake = Curve(0, 0, .69f, 0, .74f, 14, .84f, 4, 1, 0);
                var target = SkillAuthoredSequence.Anchor.Target;
                sequence.Sprites = new[]
                {
                    Track(root, "Electric buildup overhead", frames.Take(6).ToArray(), target, .02f, .49f,
                        new Vector2(430, 430), new Vector2(0, 260), 8, false, false,
                        Curve(0, .60f, 1, 1), Curve(0, 0, .24f, 1, 1, 1)),
                    Track(root, "Golden bolt descending", frames.Skip(6).Take(6).ToArray(), target, .49f, .74f,
                        new Vector2(460, 630), new Vector2(0, 140), 18, false, false,
                        Curve(0, .82f, .6f, 1.12f, 1, 1), Curve(0, 1, 1, 1)),
                    Track(root, "Lightning impact and recovery", frames.Skip(12).Take(4).ToArray(), target, .74f, 1,
                        new Vector2(440, 410), Vector2.zero, 12, false, false,
                        Curve(0, 1.15f, 1, .95f), Curve(0, 1, .7f, .65f, 1, 0))
                };
                var block = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + "block.wav") ?? clips[2];
                view.Configure(skill, null, null, icon, clips[0], clips[1], clips[2], Duration, block, clips[3]);
                view.ConfigureSequence(null, .10f, .49f, .74f, .86f, 1f, .05f);
                view.ConfigureAuthoredSequence(sequence);
                SkillPresentationPolishAuthoring.PolishLightningStrike(root, view);
                sequence.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save the Lightning Strike prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
