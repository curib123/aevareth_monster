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
    /// Explicit authoring of Orbitfall Breaker (Psychic, direct, 5 uses). Gravitational rings gather round the monster while it
    /// fades to a partly transparent shape (its own 3/4 sprite, never replaced); it travels a curved path to melee range, lands
    /// a spiral strike, a crescent sweep and a gravity smash on the enemy, then returns along a second arc and reforms to full
    /// opacity. The saved prefab belongs to the Inspector once created; rerunning only configures importers, registers the
    /// skill and appends it to monster progressions. Artwork and cues come from tools/artwork/orbitfall-breaker.py and
    /// tools/audio/orbitfall-breaker.py (the sheet and rune are the supplied artwork, cleaned).
    /// </summary>
    public static class OrbitfallBreakerAuthoring
    {
        public const string Id = "psychic-orbitfall-breaker";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/OrbitfallBreaker/orbitfall-breaker-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_psychic-orbitfall-breaker.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_psychic-orbitfall-breaker-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/psychic-orbitfall-breaker-";
        public const string Prefab = ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab";
        public static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery" };

        public const float Duration = 2.6f;
        // Rings 0.03-0.28, rush 0.28-0.54 (arrives 0.56), spiral strike from 0.54 (the hit lands at contact), crescent sweep
        // 0.62-0.72, gravity smash 0.72-0.86, reformation 0.82-0.96. The monster is fully restored by 0.95.
        public const float Preparation = .08f, Release = .28f, Contact = .56f, Recovery = .82f;
        public const float MonsterOpacityWhileOrbiting = .30f;

        [MenuItem("Tools/Aevareth/Skills/Author Orbitfall Breaker Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Psychic || skill.Kind != SkillKind.Direct || skill.MaxUses != 5)
                throw new InvalidOperationException("Orbitfall Breaker must be a Psychic direct skill with 5 uses in the catalog.");
            SkillAssetImport.ConfigureImporters("Orbitfall Breaker", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            SkillAssetImport.EnableCasterAfterContact(Prefab);
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null)
                throw new InvalidOperationException("The Orbitfall Breaker prefab is incomplete.");
            SkillAssetImport.Register(Id, presentation, Icon);
            int added = SkillAssetImport.AssignToMonsters(Id);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_ORBITFALL_BREAKER_AUTHORED: importers, prefab, catalog, rune library, theme icon and " + added + " monster progressions are in place.");
        }

        private static float Fps(int frames, float start, float end) => frames / ((end - start) * Duration);

        private static void CreatePrefab(BattleSkill skill)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon) ?? throw new InvalidOperationException("Missing icon: " + Icon);
            var clips = Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
                throw new InvalidOperationException("Missing Orbitfall Breaker cue: " + phase)).ToArray();
            var frames = ImportFrames(Sheet, "orbitfall-breaker");
            if (frames.Length != 16) throw new InvalidOperationException("Orbitfall Breaker needs 16 atlas frames.");
            var root = new GameObject("Orbitfall Breaker Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                const float orbit = MonsterOpacityWhileOrbiting;
                // The real monster travels: an arcing run to melee range (advance carries it, lift bends the path), three strikes
                // from the same spot, then a second, lower arc home. Engine depth scaling shrinks it with the battle perspective.
                score.CasterAdvance = Curve(0, 0, Release, 0, .34f, .14f, .42f, .52f, .50f, .90f, Contact, 1, .84f, 1, .95f, 0, 1, 0);
                score.CasterLift = Curve(0, 0, Release, 0, .40f, 110, .49f, 76, Contact, 0, .62f, 26, .66f, 0, .70f, 64, .725f, 0, .84f, 0, .89f, 38, .95f, 0, 1, 0);
                // Each strike gets its own body English: a wind-up lean for the spiral, a swing for the crescent, a hard slam.
                score.CasterLean = Curve(0, 0, Release, 0, .36f, -10, .50f, -16, Contact, 12, .62f, -10, .70f, 8, .725f, 18, .80f, 4, .84f, 0, 1, 0);
                score.CasterScaleX = Curve(0, 1, .12f, 1.05f, Release, .97f, .34f, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .12f, .93f, Release, 1.04f, .34f, 1, 1, 1);
                // Gradually fades to a ghostly shape while the rings gather, stays that way through the strikes, reforms on the way home.
                score.CasterOpacity = Curve(0, 1, .04f, 1, Release, orbit + .08f, .50f, orbit, .84f, orbit + .04f, .94f, 1, 1, 1);
                score.CameraZoom = Curve(0, 1, Release, 1, .50f, 1.03f, .62f, 1.06f, .72f, 1.08f, .88f, 1.02f, 1, 1);
                score.CameraShake = Curve(0, 0, .55f, 0, Contact, 8, .65f, 5, .72f, 16, .80f, 4, 1, 0);
                var caster = SkillAuthoredSequence.Anchor.Caster;
                var target = SkillAuthoredSequence.Anchor.Target;

                // 0-3: gravitational rings wind up around the monster.
                var rings = Track(root, "Gravity rings gather", frames.Take(4).ToArray(), caster, .03f, Release, new Vector2(760, 760), Vector2.zero,
                    Fps(4, .03f, Release), false, false, Curve(0, .72f, 1, 1.02f), Curve(0, 0, .22f, 1, .85f, 1, 1, .7f));
                // 4-7: the lens ring leads the monster, the speed trail streams behind it.
                var rush = Track(root, "Orbital rush", frames.Skip(4).Take(4).ToArray(), caster, Release, .54f, new Vector2(740, 740), new Vector2(125, 30),
                    Fps(4, Release, .54f), false, false, Curve(0, .95f, 1, 1.05f), Curve(0, 0, .12f, 1, .86f, 1, 1, 0));
                // The three strikes land on the enemy's body; sized to stay inside the portrait frame even when the enemy stands at its right edge.
                var spiral = Track(root, "Spiral strike", new[] { frames[8] }, target, .54f, .62f, new Vector2(620, 620), new Vector2(-10, 10),
                    Fps(1, .54f, .62f), false, false, Curve(0, .8f, .5f, 1.05f, 1, 1.1f), Curve(0, 0, .15f, 1, .7f, 1, 1, 0));
                var crescent = Track(root, "Crescent sweep", new[] { frames[9], frames[10] }, target, .62f, .72f, new Vector2(620, 620), new Vector2(-10, 0),
                    Fps(2, .62f, .72f), false, false, Curve(0, .9f, 1, 1.08f), Curve(0, 0, .12f, 1, .8f, 1, 1, 0));
                var smash = Track(root, "Gravity smash", new[] { frames[11] }, target, .72f, .86f, new Vector2(540, 540), new Vector2(-30, -70),
                    Fps(1, .72f, .86f), false, false, Curve(0, .55f, .22f, 1.08f, 1, 1.2f), Curve(0, 0, .1f, 1, .55f, 1, 1, 0));
                // 12-15: the rings collapse inward as the monster reforms; the trail fades behind it.
                var reform = Track(root, "Rings collapse", frames.Skip(12).Take(2).ToArray(), caster, .82f, .92f, new Vector2(700, 700), Vector2.zero,
                    Fps(2, .82f, .92f), false, false, Curve(0, 1.15f, 1, .8f), Curve(0, 0, .2f, 1, .75f, 1, 1, 0));
                var fade = Track(root, "Trail fades", frames.Skip(14).Take(2).ToArray(), caster, .86f, .96f, new Vector2(760, 760), new Vector2(40, 10),
                    Fps(2, .86f, .96f), false, false, Curve(0, 1, 1, 1.04f), Curve(0, .9f, 1, 0));
                score.Sprites = new[] { rings, rush, spiral, crescent, smash, reform, fade };
                view.Configure(skill, null, null, icon, clips[0], clips[1], clips[2], Duration, clips[3], clips[4]);
                view.ConfigureSequence(null, Preparation, Release, Contact, Recovery, 1f, .09f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.72f, .56f, 1f),
                    new Color(.05f, .0f, .1f, .55f), new Color(.92f, .88f, 1f, .85f), 1.1f, new Vector2(0, -70), "Impact psychic shards");
                // The enemy reacts only after the contact marker: a flinch for the spiral and the crescent, a hard one for the smash.
                score.AuthoredTargetReaction = true;
                float before = Contact - .001f;
                score.TargetRecoil = Curve(0, 0, before, 0, Contact, 16, .60f, 8, .635f, 14, .67f, 7, .72f, 38, .76f, 28, .82f, 8, .90f, 0, 1, 0);
                score.TargetLift = Curve(0, 0, before, 0, Contact, 3, .72f, 12, .86f, 0, 1, 0);
                score.TargetLean = Curve(0, 0, before, 0, Contact, -3, .72f, -8, .86f, 0, 1, 0);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save the Orbitfall Breaker prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
