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
    /// Explicit authoring of Nightraven Volley (Dark, ranged): an eclipse sigil winds up beside the monster, which stays at its
    /// battle anchor, and a flock of ravens bursts out of it, flies an arching path to the enemy and strikes in three starbursts
    /// (one gameplay hit at the contact marker) before the smoke drifts away. The saved prefab belongs to the Inspector once
    /// created; rerunning only configures importers, registers the skill and appends it to monster progressions. Artwork and
    /// cues come from tools/artwork/nightraven-volley.py and tools/audio/nightraven-volley.py.
    /// </summary>
    public static class NightravenVolleyAuthoring
    {
        public const string Id = "dark-nightraven-volley";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/NightravenVolley/nightraven-volley-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-nightraven-volley.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-nightraven-volley-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/dark-nightraven-volley-";
        public const string Prefab = ElementalSkillAssetBuilder.PrefabRoot + "/" + Id + ".prefab";
        public static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery" };

        public const float Duration = 2.2f;
        // Sigil 0.02-0.28, ravens break out 0.28-0.38, flight to 0.58, starbursts 0.58-0.74, smoke 0.72-0.92.
        public const float Preparation = .08f, Release = .30f, Contact = .58f, Recovery = .80f;
        public static readonly Vector2 Emission = new Vector2(120, 95);

        [MenuItem("Tools/Aevareth/Skills/Author Nightraven Volley Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Dark || skill.Kind != SkillKind.Ranged)
                throw new InvalidOperationException("Nightraven Volley must be a Dark ranged skill in the catalog.");
            SkillAssetImport.ConfigureImporters("Nightraven Volley", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null)
                throw new InvalidOperationException("The Nightraven Volley prefab is incomplete.");
            SkillAssetImport.Register(Id, presentation, Icon);
            int added = SkillAssetImport.AssignToMonsters(Id);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_NIGHTRAVEN_VOLLEY_AUTHORED: importers, prefab, catalog, rune library, theme icon and " + added + " monster progressions are in place.");
        }

        private static float Fps(int frames, float start, float end) => frames / ((end - start) * Duration);

        private static void CreatePrefab(BattleSkill skill)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(Icon) ?? throw new InvalidOperationException("Missing icon: " + Icon);
            var clips = Phases.Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
                throw new InvalidOperationException("Missing Nightraven Volley cue: " + phase)).ToArray();
            var frames = ImportFrames(Sheet, "nightraven-volley");
            if (frames.Length != 16) throw new InvalidOperationException("Nightraven Volley needs 16 atlas frames.");
            var root = new GameObject("Nightraven Volley Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                var caster = SkillAuthoredSequence.Anchor.Caster;
                var projectile = SkillAuthoredSequence.Anchor.Projectile;
                var target = SkillAuthoredSequence.Anchor.Target;
                score.EmissionOffset = Emission;
                // The monster stays at its battle anchor: a crouch while the sigil winds up, a small hop and recoil as the flock leaves.
                score.CasterAdvance = Curve(0, 0, 1, 0);
                score.CasterLift = Curve(0, 0, .12f, -6, Release, 0, .33f, 16, .42f, 0, 1, 0);
                score.CasterLean = Curve(0, 0, .14f, -5, Release, -3, .34f, 6, .46f, 0, 1, 0);
                score.CasterScaleX = Curve(0, 1, .14f, 1.04f, Release, 1.02f, .34f, .97f, .46f, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .14f, .95f, Release, .97f, .34f, 1.04f, .46f, 1, 1, 1);
                score.CameraZoom = Curve(0, 1, Release, 1.025f, Contact, 1.06f, .80f, 1.02f, 1, 1);
                score.CameraShake = Curve(0, 0, .56f, 0, Contact, 7, .68f, 3, 1, 0);
                score.ProjectileArc = 70;

                // The caster anchor already includes the emission offset, so the sigil needs none of its own.
                var eclipse = Track(root, "Eclipse sigil winds up", frames.Take(4).ToArray(), caster, .02f, .28f, new Vector2(540, 540), Vector2.zero,
                    Fps(4, .02f, .28f), false, false, Curve(0, .7f, 1, 1.02f), Curve(0, 0, .2f, 1, .85f, 1, 1, .8f));
                var breakout = Track(root, "Ravens break out", frames.Skip(4).Take(3).ToArray(), projectile, .28f, .38f, new Vector2(660, 660), Vector2.zero,
                    Fps(3, .28f, .38f), false, true, Curve(0, .95f, 1, 1), Curve(0, 0, .12f, 1, 1, 1));
                // A flock in flight: frame 7 with a wing-beat flutter, aimed along the arching path.
                var flock = Track(root, "Raven flock in flight", new[] { frames[7] }, projectile, .38f, Contact, new Vector2(620, 620), Vector2.zero,
                    Fps(1, .38f, Contact), false, true, Curve(0, 1, 1, .96f), Curve(0, 1, .9f, 1, 1, .85f));
                flock.ScaleY = Curve(0, 1, .12f, 1.09f, .26f, .93f, .4f, 1.09f, .54f, .93f, .68f, 1.09f, .82f, .94f, 1, 1.05f);
                // The ravens arrive left of the starbursts, so the sheet is shifted until the bursts sit on the body of the enemy.
                var strike = Track(root, "Raven starbursts", frames.Skip(8).Take(4).ToArray(), target, Contact, .74f, new Vector2(620, 620), new Vector2(-110, 0),
                    Fps(4, Contact, .74f), false, false, Curve(0, .85f, 1, 1.05f), Curve(0, 0, .08f, 1, .7f, 1, 1, .7f));
                var smoke = Track(root, "Smoke drifts away", frames.Skip(12).Take(4).ToArray(), target, .72f, .92f, new Vector2(640, 640), new Vector2(-40, 10),
                    Fps(4, .72f, .92f), false, false, Curve(0, 1, 1, 1.08f), Curve(0, .9f, 1, 0));
                score.Sprites = new[] { eclipse, breakout, flock, strike, smoke };
                view.Configure(skill, null, null, icon, clips[0], clips[1], clips[2], Duration, clips[3], clips[4]);
                view.ConfigureSequence(null, Preparation, Release, Contact, Recovery, 1f, .06f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.7f, .42f, 1f),
                    new Color(.04f, 0f, .08f, .6f), new Color(.95f, .82f, 1f, .85f), 1f, new Vector2(0, -70), "Impact raven feathers");
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save the Nightraven Volley prefab.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
