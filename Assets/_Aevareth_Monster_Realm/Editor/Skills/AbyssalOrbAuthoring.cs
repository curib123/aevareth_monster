using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class AbyssalOrbAuthoring
    {
        public const string Id = "dark-abyssal-orb";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/AbyssalOrb/abyssal-orb-charge.png";
        public const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-abyssal-orb.png";
        public const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_dark-abyssal-orb-small.png";
        public const string AudioRoot = Root + "Audio/Skills/V2/dark-abyssal-orb-";
        public const string Prefab = Root + "Prefabs/Skills/dark-abyssal-orb.prefab";
        private static readonly string[] Phases = { "charge", "release", "impact", "block", "recovery" };
        public const float Duration = 2.7f, Release = 1.7f / Duration, Contact = 2.1f / Duration, Recovery = 2.5f / Duration;

        [MenuItem("Tools/Aevareth/Skills/Author Abyssal Orb")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            AssetDatabase.Refresh();
            SkillAssetImport.ConfigureImporters("Abyssal Orb", Sheet, Icon, SmallIcon, AudioRoot, Phases);
            var frames = SliceChargeFrames();
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null) CreatePrefab(frames);
            var view = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (view == null || view.AuthoredSequence == null || view.SkillId != Id)
                throw new InvalidOperationException("Incomplete Abyssal Orb presentation.");
            SkillAssetImport.Register(Id, view, Icon);
            int added = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" }))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (monster.Element != MapElement.Dark || monster.SkillProgression.Contains(Id)) continue;
                var progression = ElementalLearnsets.Add(monster.Element, monster.SkillProgression, Id);
                if (!progression.Contains(Id)) throw new InvalidOperationException("No Dark learnset slot: " + monster.Id);
                ElementalLearnsetAuthoring.Write(monster, progression);
                added++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_ABYSSAL_ORB_AUTHORED: saved prefab, 24 charge frames, rune, five cues and " + added + " Dark learnsets.");
        }

        private static Sprite[] SliceChargeFrames()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Sheet);
            importer.spritePixelsPerUnit = 1;
            importer.npotScale = TextureImporterNPOTScale.None;
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var saved = provider.GetSpriteRects();
            var rects = Enumerable.Range(0, 24).Select(i => {
                string name = "abyssal-orb-" + i.ToString("00");
                var prior = saved.FirstOrDefault(r => r.name == name);
                return new SpriteRect { name = name, spriteID = prior != null ? prior.spriteID : GUID.Generate(),
                    rect = new Rect(i % 6 * 320, (3 - i / 6) * 320, 320, 320),
                    alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f };
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        }

        private static void CreatePrefab(Sprite[] frames)
        {
            if (frames.Length != 24) throw new InvalidOperationException("Expected 24 supplied charge frames.");
            var root = new GameObject("Abyssal Orb Presentation", typeof(RectTransform), typeof(BattleSkillPresentation));
            root.layer = 5;
            ((RectTransform)root.transform).sizeDelta = new Vector2(1080, 1920);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(130, 35);
                score.ProjectileProgress = new AnimationCurve(new Keyframe(0, 0, .45f, .45f), new Keyframe(1, 1, 1.55f, 1.55f));
                score.CameraZoom = Curve(0, 1, Contact - .001f, 1, Contact, 1.025f, Recovery, 1, 1, 1);
                score.CameraShake = Curve(0, 0, Contact - .001f, 0, Contact, 7, Contact + .045f, 2, Recovery, 0, 1, 0);
                var size = new Vector2(400, 400);
                var charge = Track(root, "Black orb build-up", frames, SkillAuthoredSequence.Anchor.Caster,
                    0, 1.5f / Duration, size, Vector2.zero, 16, false, false,
                    Curve(0, .45f, 1, 1), Curve(0, 0, .08f, 1, 1, 1));
                // The completed charge frame holds at the emission point for release, then the same single image flies.
                var orb = Track(root, "Single abyssal orb", new[] { frames.Last() }, SkillAuthoredSequence.Anchor.Projectile,
                    1.5f / Duration, Contact, size, Vector2.zero, 1, false, false,
                    Curve(0, 1, 1, 1), Curve(0, 1, 1, 1));
                orb.EndAtContact = true;
                score.Sprites = new[] { charge, orb };
                var cues = Phases.Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + p + ".wav") ??
                    throw new InvalidOperationException("Missing original cue " + p)).ToArray();
                view.Configure(BattleSkills.Find(Id), null, null, AssetDatabase.LoadAssetAtPath<Sprite>(Icon),
                    cues[0], cues[1], cues[2], Duration, cues[3], cues[4]);
                view.ConfigureSequence(null, .04f, Release, Contact, Recovery, .65f, .025f);
                view.ConfigureAuthoredSequence(score);
                SkillPresentationPolishAuthoring.AddContactParticles(root, view, new Color(.65f, .25f, 1),
                    new Color(.025f, 0, .055f, .75f), new Color(.85f, .6f, 1, .65f), .65f, Vector2.zero, "Impact dark fragments");
                foreach (var track in score.ImpactParticles)
                {
                    track.End = Recovery;
                    var main = track.System.main;
                    main.startLifetime = Mathf.Min(main.startLifetime.constantMax, .38f);
                }
                // Existing small shard emitter trails the one orb; particles carry no gameplay collisions.
                var source = score.ImpactParticles.Single(t => t.System.name == "Impact dark fragments");
                var trailObject = UnityEngine.Object.Instantiate(source.System.gameObject, root.transform);
                trailObject.name = "Purple energy trail";
                var trail = trailObject.GetComponent<ParticleSystem>();
                var mainTrail = trail.main; mainTrail.maxParticles = 10; mainTrail.startLifetime = .10f;
                mainTrail.startSpeed = 0; mainTrail.startSize = 12;
                mainTrail.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = trail.emission; emission.SetBursts(Array.Empty<ParticleSystem.Burst>()); emission.rateOverTime = 22;
                score.Particles = new[] { new SkillAuthoredSequence.ParticleTrack { System = trail,
                    Anchor = SkillAuthoredSequence.Anchor.Projectile, Start = Release, End = Contact } };
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(view, BattleSkills.Find(Id));
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null) throw new InvalidOperationException("Could not save Abyssal Orb.");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
