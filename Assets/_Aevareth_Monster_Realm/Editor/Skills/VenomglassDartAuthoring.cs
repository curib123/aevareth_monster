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
    /// <summary>Explicit, additive authoring. Existing saved choreography remains Inspector-owned.</summary>
    public static class VenomglassDartAuthoring
    {
        public const string Id = "poison-venomglass-dart";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/VenomglassDart/venomglass-dart-atlas.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_poison-venomglass-dart.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_poison-venomglass-dart-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/" + Id + "-";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        private static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery", "status-hit", "status-exit" };
        public const float Duration = 2.1f, Release = .30f, Contact = .60f, Recovery = .82f;

        [MenuItem("Tools/Aevareth/Skills/Author Venomglass Dart Presentation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var skill = BattleSkills.Find(Id);
            if (skill == null || skill.Element != MapElement.Poison || skill.Status != StatusKind.Poison)
                throw new InvalidOperationException("Venomglass Dart requires its production Poison definition.");
            SkillAssetImport.ConfigureImporters("Venomglass Dart", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(skill);
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != Id || presentation.AuthoredSequence == null ||
                presentation.GetComponentInChildren<SkillStatusPresentation>(true)?.Artwork == null)
                throw new InvalidOperationException("The saved Venomglass Dart cast or Poison artwork is incomplete.");
            SkillAssetImport.Register(Id, presentation, Icon);
            int added = SkillAssetImport.AssignToMonsters(Id);
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_VENOMGLASS_DART_AUTHORED: original cast, poison status, rune, seven cues and " + added + " monster progressions.");
        }

        private static float Fps(int count, float start, float end) => count / ((end - start) * Duration);
        private static AudioClip Cue(string phase) => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + phase + ".wav") ??
            throw new InvalidOperationException("Missing Venomglass Dart cue: " + phase);

        private static void CreatePrefab(BattleSkill skill)
        {
            var frames = ImportFrames(Sheet, "venomglass-dart");
            if (frames.Length != 16) throw new InvalidOperationException("Venomglass Dart requires sixteen original frames.");
            var root = new GameObject("Venomglass Dart Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(115, 90);
                score.CasterAdvance = Curve(0, 0, 1, 0);
                score.CasterLean = Curve(0, 0, .20f, -5, Release, -3, .36f, 4, .50f, 0, 1, 0);
                score.CasterScaleX = Curve(0, 1, .20f, 1.025f, .36f, .98f, .50f, 1, 1, 1);
                score.CasterScaleY = Curve(0, 1, .20f, .975f, .36f, 1.025f, .50f, 1, 1, 1);
                score.ProjectileArc = 38;
                score.CameraZoom = Curve(0, 1, Release, 1.015f, Contact, 1.035f, Recovery, 1.01f, 1, 1);
                score.CameraShake = Curve(0, 0, Contact - .01f, 0, Contact, 4, .69f, 0, 1, 0);
                score.Sprites = new[]
                {
                    Track(root, "Venom bead crystallizes", frames.Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        .02f, Release, new Vector2(430, 430), Vector2.zero, Fps(4, .02f, Release), false, false,
                        Curve(0, .75f, 1, 1), Curve(0, 0, .15f, 1, 1, 1)),
                    Track(root, "Helical venomglass flight", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                        Release, Contact, new Vector2(390, 390), Vector2.zero, Fps(4, Release, Contact), false, true,
                        Curve(0, 1, 1, .85f), Curve(0, 1, .95f, 1, 1, .9f)),
                    Track(root, "Glass puncture and liquid spray", frames.Skip(8).Take(2).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        Contact, .74f, new Vector2(450, 450), Vector2.zero, Fps(2, Contact, .74f), false, false,
                        Curve(0, .7f, 1, 1), Curve(0, 1, .75f, 1, 1, .65f)),
                    Track(root, "Venom fragments dissolve", frames.Skip(10).Take(2).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        .74f, .98f, new Vector2(450, 450), Vector2.zero, Fps(2, .74f, .98f), false, false,
                        Curve(0, 1, 1, 1.07f), Curve(0, .7f, 1, 0))
                };
                view.Configure(skill, null, null, AssetDatabase.LoadAssetAtPath<Sprite>(Icon), Cue("charge"), Cue("release"),
                    Cue("impact"), Duration, Cue("block"), Cue("recovery"));
                view.ConfigureSequence(null, .06f, Release, Contact, Recovery, .65f, .035f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.54f, .85f, .12f),
                    new Color(.08f, .015f, .14f, .5f), new Color(.8f, 1f, .45f, .6f), .65f, new Vector2(0, -65), "Impact venomglass splinters");
                SkillPresentationPolishAuthoring.AddDirectTargetReaction(score, Contact, Recovery, 16, 2, -3);
                AuthorStatus(root, skill, frames);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, skill);
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save Venomglass Dart.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void AuthorStatus(GameObject root, BattleSkill skill, Sprite[] frames)
        {
            var status = SkillStatusPresentation.Create(root.transform, skill, new Color(.54f, .85f, .12f));
            var art = status.gameObject.AddComponent<SkillPersistentArtwork>();
            art.FollowMonsterHead = true;
            art.HeadGap = 12;
            art.TransparentTopMargin = .22f;
            art.EffectScale = .65f;
            var loopFrames = frames.Skip(12).Take(4).ToArray();
            var loop = Track(status.gameObject, "Suspended venom droplets", loopFrames, SkillAuthoredSequence.Anchor.Target,
                0, 1, new Vector2(250, 250), Vector2.zero, 5, true, false, Curve(0, 1, 1, 1), Curve(0, 1, 1, 1)).Image;
            art.Loops = new[] { new SkillPersistentArtwork.LoopTrack { Image = loop, Frames = loopFrames,
                Size = new Vector2(250, 250), MinimumHits = 1, FramesPerSecond = 5, Bob = 2, Sway = 1, Opacity = .9f } };
            art.Reaction = Track(status.gameObject, "Venom droplet dispersal", frames.Skip(10).Take(2).ToArray(),
                SkillAuthoredSequence.Anchor.Target, 0, 1, new Vector2(250, 250), Vector2.zero, 5, false, false,
                Curve(0, 1, 1, 1), Curve(0, 1, 1, 0)).Image;
            art.ReactionFrames = frames.Skip(10).Take(2).ToArray();
            art.ReactionDuration = .42f;
            art.ReactionTravel = new Vector2(20, 18);
            art.ExitTravel = new Vector2(0, 25);
            art.ExitStartFrame = 1;
            art.HideLoopDuringReaction = true;
            art.Voice = status.gameObject.AddComponent<AudioSource>();
            art.Voice.playOnAwake = false;
            art.Voice.spatialBlend = 0;
            art.HitCue = Cue("status-hit");
            art.ExitCue = Cue("status-exit");
            status.ConfigureArtwork(art);
            art.Stop();
            status.gameObject.SetActive(false);
        }
    }
}
