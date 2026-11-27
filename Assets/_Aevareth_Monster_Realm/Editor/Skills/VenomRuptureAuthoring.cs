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
    /// <summary>Narrow explicit production authoring; existing saved choreography remains Inspector-owned.</summary>
    public static class VenomRuptureAuthoring
    {
        public const string Id = "poison-venom-rupture";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/VenomRupture/venom-rupture-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_poison-venom-rupture.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_poison-venom-rupture-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/" + Id + "-";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        public const float Duration = 2.4f, Release = .26f, Contact = .56f, Recovery = .82f;
        private static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery", "combo-impact" };

        [MenuItem("Tools/Aevareth/Skills/Author Venom Rupture Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Kind != SkillKind.Direct || skill.Effects?.ConsumesPoison != true)
                throw new InvalidOperationException("Venom Rupture needs its production direct finisher definition.");
            SkillAssetImport.ConfigureImporters("Venom Rupture", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null || presentation.ComboImpactCue == null)
                throw new InvalidOperationException("The Venom Rupture prefab is incomplete.");
            SkillAssetImport.Register(Id, presentation, Icon);
            int added = SkillAssetImport.AssignToMonsters(Id);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_VENOM_RUPTURE_AUTHORED: original direct sequence, six cues, rune and " + added + " monster progressions.");
        }

        private static AudioClip Cue(string phase) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
            throw new InvalidOperationException("Missing Venom Rupture cue: " + phase);
        private static float Fps(int count, float start, float end) => count / ((end - start) * Duration);

        private static void CreatePrefab(BattleSkill skill)
        {
            var frames = ImportFrames(Sheet, "venom-rupture");
            if (frames.Length != 16) throw new InvalidOperationException("Venom Rupture requires sixteen original frames.");
            var root = new GameObject("Venom Rupture Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.CasterAnimatesAfterContact = true;
                score.CasterAdvance = Curve(0, 0, Release, 0, .36f, .24f, .46f, .78f, Contact, 1, .69f, 1, .80f, .85f, .90f, .30f, .96f, 0, 1, 0);
                score.CasterLift = Curve(0, 0, .16f, -9, Release, 0, .38f, 45, .47f, 28, Contact, 0, .70f, 0, .82f, 25, .90f, 18, .96f, 0, 1, 0);
                score.CasterLean = Curve(0, 0, .18f, -8, Release, -5, .40f, 11, Contact, 16, .65f, 9, .74f, -5, .90f, -3, .96f, 0, 1, 0);
                score.CasterScaleX = Curve(0, 1, .18f, 1.04f, Release, .98f, .42f, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .18f, .94f, Release, 1.04f, .42f, 1, 1, 1);
                score.CameraZoom = Curve(0, 1, Contact - .01f, 1, Contact, 1.045f, .70f, 1.015f, .84f, 1, 1, 1);
                score.CameraShake = Curve(0, 0, Contact - .001f, 0, Contact, 5, .67f, 1, .73f, 0, 1, 0);
                score.Sprites = new[]
                {
                    Track(root, "Toxin spines gather", frames.Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        .03f, Release, new Vector2(530, 530), new Vector2(35, 0), Fps(4, .03f, Release), false, false,
                        Curve(0, .65f, 1, 1), Curve(0, 0, .2f, 1, 1, .9f)),
                    Track(root, "Venom shoulder rush", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        Release, Contact, new Vector2(540, 540), new Vector2(70, 5), Fps(4, Release, Contact), false, false,
                        Curve(0, 1, 1, .9f), Curve(0, 1, .85f, 1, 1, .5f)),
                    Track(root, "Spine puncture and rupture", frames.Skip(8).Take(2).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        Contact, .68f, new Vector2(480, 480), Vector2.zero, Fps(2, Contact, .68f), false, false,
                        Curve(0, .65f, .3f, 1, 1, 1.04f), Curve(0, 1, .8f, 1, 1, .7f)),
                    Track(root, "Venom spray scatters", frames.Skip(10).Take(2).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        .68f, Recovery, new Vector2(500, 500), Vector2.zero, Fps(2, .68f, Recovery), false, false,
                        Curve(0, 1, 1, 1.08f), Curve(0, .8f, 1, 0)),
                    Track(root, "Spent spines dissolve", frames.Skip(12).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        Recovery, .98f, new Vector2(500, 500), new Vector2(-30, 0), Fps(4, Recovery, .98f), false, false,
                        Curve(0, 1, 1, .8f), Curve(0, .75f, 1, 0))
                };
                view.Configure(skill, null, null, AssetDatabase.LoadAssetAtPath<Sprite>(Icon), Cue("charge"), Cue("release"),
                    Cue("impact"), Duration, Cue("block"), Cue("recovery"));
                view.ConfigureComboImpactCue(Cue("combo-impact"));
                view.ConfigureSequence(null, .08f, Release, Contact, Recovery, .7f, .035f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.66f, .85f, .15f),
                    new Color(.12f, .015f, .17f, .6f), new Color(.86f, 1, .56f, .6f), .72f, new Vector2(0, -65), "Impact toxic spine fragments");
                SkillPresentationPolishAuthoring.AddDirectTargetReaction(score, Contact, Recovery, 23, 4, -4);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save Venom Rupture.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
