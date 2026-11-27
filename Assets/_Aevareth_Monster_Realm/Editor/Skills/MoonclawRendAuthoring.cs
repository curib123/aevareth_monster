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
    /// Explicit authoring of Moonclaw Rend (Dark, direct): the monster dissolves into a shadow wolf that gathers, leaps to the
    /// enemy, tears it with a claw flurry that ends in a slam, dissolves, and the monster re-forms at its battle anchor.
    /// The saved prefab belongs to the Inspector once created; rerunning only configures importers, registers the skill and
    /// appends it to monster progressions. Artwork and cues come from tools/artwork/moonclaw-rend.py and
    /// tools/audio/moonclaw-rend.py (the wolf sheet and rune are the supplied artwork, cleaned).
    /// </summary>
    public static class MoonclawRendAuthoring
    {
        public const string Id = "dark-moonclaw-rend";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/MoonclawRend/moonclaw-rend-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-moonclaw-rend.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-moonclaw-rend-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/dark-moonclaw-rend-";
        public const string Prefab = ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab";
        public static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery" };

        public const float Duration = 2.6f;
        // Gather 0.03-0.29, dash 0.29-0.50, claw flurry 0.50-0.88 in 8 frames (first claw lands at contact, finishing slam from 0.6425), restored by 0.95.
        public const float Preparation = .08f, Release = .29f, Contact = .53f, Recovery = .80f;

        [MenuItem("Tools/Aevareth/Skills/Author Moonclaw Rend Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Dark || skill.Kind != SkillKind.Direct)
                throw new InvalidOperationException("Moonclaw Rend must be a Dark direct skill in the catalog.");
            SkillAssetImport.ConfigureImporters("Moonclaw Rend", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            SkillAssetImport.EnableCasterAfterContact(Prefab);
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null)
                throw new InvalidOperationException("The Moonclaw Rend prefab is incomplete.");
            SkillAssetImport.Register(Id, presentation, Icon);
            int added = SkillAssetImport.AssignToMonsters(Id);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_MOONCLAW_REND_AUTHORED: importers, prefab, catalog, rune library, theme icon and " + added + " monster progressions are in place.");
        }

        // The wolf is larger than most monsters because it is a swollen shadow, not a sprite swap; it shrinks as it runs
        // into the enemy's depth.
        private static readonly Vector2 WolfSize = new Vector2(580, 580);
        // Lowered so the wolf's paws stand on the ground line the monster stands on.
        private static readonly Vector2 WolfOffset = new Vector2(0, -55);
        // Share of the safe direct-strike displacement the wolf covers: it stops in front of the enemy so its claws reach the
        // enemy's body instead of the wolf standing on top of it.
        private const float Reach = .72f;

        private static void CreatePrefab(BattleSkill skill)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon) ?? throw new InvalidOperationException("Missing icon: " + Icon);
            var clips = Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
                throw new InvalidOperationException("Missing Moonclaw Rend cue: " + phase)).ToArray();
            var frames = ImportFrames(Sheet, "moonclaw-rend");
            if (frames.Length != 16) throw new InvalidOperationException("Moonclaw Rend needs 16 atlas frames.");
            var root = new GameObject("Moonclaw Rend Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                // The monster stays put while the wolf gathers, then the (hidden) caster carries the wolf to the enemy and, once
                // the wolf has dissolved, snaps home unseen before the monster re-forms. Everything is neutral at 0 and at 1.
                score.CasterAdvance = Curve(0, 0, Release, 0, .36f, .10f, .43f, .42f, .50f, Reach, .86f, Reach, .89f, 0, 1, 0);
                score.CasterLift = Curve(0, 0, Release, 0, .385f, 64, .46f, 38, .50f, 0, 1, 0);
                score.CasterLean = Curve(0, 0, 1, 0);
                score.CasterScaleX = Curve(0, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .04f, .93f, .09f, 1, 1, 1);
                // Hidden the whole time the shadow wolf stands in for it; the two cross-fade so they never both read as solid.
                score.CasterOpacity = Curve(0, 1, .05f, 1, .13f, 0, .88f, 0, .90f, .02f, .95f, 1, 1, 1);
                score.CameraZoom = Curve(0, 1, Release, 1, .50f, 1.04f, .66f, 1.075f, .82f, 1.03f, 1, 1);
                score.CameraShake = Curve(0, 0, .52f, 0, Contact, 10, .645f, 18, .72f, 6, 1, 0);
                var caster = SkillAuthoredSequence.Anchor.Caster;
                var target = SkillAuthoredSequence.Anchor.Target;

                // 0-3: the shadow wolf takes shape over the monster (fading in as the monster fades out), then howls.
                var gather = Track(root, "Shadow wolf gathers", frames.Take(4).ToArray(), caster, .03f, Release, WolfSize, WolfOffset,
                    4 / ((Release - .03f) * Duration), false, false, Curve(0, .72f, 1, 1), Curve(0, 0, .08f, 0, .40f, 1, 1, 1));
                // 4-7: the leap and the streak across the arena; it grows smaller as it runs into the enemy's depth.
                var dash = Track(root, "Shadow wolf leaps", frames.Skip(4).Take(4).ToArray(), caster, Release, .50f, WolfSize, WolfOffset,
                    4 / ((.50f - Release) * Duration), false, false, Curve(0, 1, 1, .86f), Curve(0, 1, 1, 1));
                // 8-15: three claw rends, the finishing slam and shard burst, the bloom and the settle; it dissolves at the contact point.
                var rend = Track(root, "Claw rends, slam and dissolve", frames.Skip(8).Take(8).ToArray(), caster, .50f, .88f, WolfSize, WolfOffset,
                    8 / ((.88f - .50f) * Duration), false, false, Curve(0, .86f, 1, .84f), Curve(0, 1, .6f, 1, .95f, 0, 1, 0));
                score.Sprites = new[] { gather, dash, rend };
                view.Configure(skill, null, null, icon, clips[0], clips[1], clips[2], Duration, clips[3], clips[4]);
                view.ConfigureSequence(null, Preparation, Release, Contact, Recovery, 1f, .09f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.74f, .42f, 1f),
                    new Color(.03f, .0f, .07f, .65f), new Color(.95f, .8f, 1f, .85f), 1.1f, new Vector2(0, -70), "Impact shadow shards");
                // The enemy reacts only after the contact marker: a flinch per claw rend (0.53, 0.58, 0.63), then the heavy slam (0.645).
                score.AuthoredTargetReaction = true;
                float before = Contact - .001f;
                score.TargetRecoil = Curve(0, 0, before, 0, Contact, 18, .55f, 9, .565f, 22, .60f, 10, .61f, 14, .645f, 34, .69f, 26, .75f, 6, .84f, 0, 1, 0);
                score.TargetLift = Curve(0, 0, before, 0, Contact, 4, .645f, 10, .78f, 0, 1, 0);
                score.TargetLean = Curve(0, 0, before, 0, Contact, -3, .645f, -7, .78f, 0, 1, 0);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save the Moonclaw Rend prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
