using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.UI;
using Unity.Cinemachine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillExecutionCinemachineTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void RetainedAuthoredSkillIdsAreCoveredWithoutSpriteRegeneration()
        {
            Assert.That(SkillExecutionCinemachineAuthoring.SkillIds, Is.EquivalentTo(new[] {
                "grass-leaf-dart", "electric-lightning-dash", "grass-root-aegis",
                "grass-thornbind", "grass-seed-lance", "water-pressure-needle" }));
            Assert.That(SkillExecutionCinemachineAuthoring.SkillIds.Distinct().Count(),
                Is.EqualTo(6));
            Assert.That(SkillPresentationPolishAuthoring.SkillIds.Except(
                SkillExecutionCinemachineAuthoring.SkillIds),Is.Empty);
            foreach(string id in SkillExecutionCinemachineAuthoring.SkillIds)
                Assert.That(BattleSkills.Find(id),Is.Not.Null,id);
        }

        [Test]
        public void AllExistingSkillsHaveHeadroomForFivePhaseAudioMix()
        {
            foreach(string id in SkillExecutionCinemachineAuthoring.SkillIds)
            {
                var skill=BattleSkills.Find(id);
                for(int phase=0;phase<5;phase++)
                {
                    var mix=BattleSoundMix.Sample(skill,phase,false);
                    Assert.That(mix.x,Is.InRange(.82f,1.13f),id+" pitch");
                    Assert.That(mix.y,Is.InRange(.2f,.95f),id+" volume");
                }
                var critical=BattleSoundMix.Sample(skill,2,true);
                Assert.That(critical.y,Is.LessThanOrEqualTo(.95f));
            }
        }

        [TestCaseSource(typeof(SkillExecutionCinemachineAuthoring),
            nameof(SkillExecutionCinemachineAuthoring.SkillIds))]
        public void PromotedScoresSampleCameraWithoutChangingSpritesOrRenderers(string id)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(Root + "Data/Adventure/Skills/ElementalSkillPresentations.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Root + "Prefabs/Skills/" + id + ".prefab");
            Assert.That(catalog, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null, id);
            Assert.That(catalog.Find(id), Is.SameAs(prefab), id);

            var arena = new GameObject("Skill camera sampling", typeof(RectTransform));
            try
            {
                AddActor("Caster", "leafkit");
                AddActor("Receiver", "flampio");
                var owner = UnityEngine.Object.Instantiate(prefab, arena.transform, false);
                var score = owner.AuthoredSequence;
                Assert.That(score, Is.Not.Null, id);
                Assert.That(score.Sprites, Is.Not.Empty, id);
                foreach (var track in score.Sprites)
                {
                    Assert.That(track.Image != null && track.Image.transform.IsChildOf(owner.transform), Is.True, id);
                    Assert.That(track.Frames.Length > 0 && track.Frames.All(frame => frame != null), Is.True, id);
                }
                foreach (var track in score.ImpactParticles.Where(track => track.System != null))
                    Assert.That(track.Start, Is.GreaterThanOrEqualTo(owner.ContactTime), id + " contact particles follow the impact marker.");

                var virtualCameras = owner.GetComponentsInChildren<CinemachineCamera>(true);
                if (score.CameraRig == null)
                    Assert.That(virtualCameras, Is.Empty, id);
                else
                {
                    Assert.That(virtualCameras, Is.EqualTo(new[] { score.CameraRig }), id);
                    Assert.That(score.CameraRig.enabled, Is.False, id);
                    Assert.That(score.CameraReferenceSize, Is.EqualTo(960f), id);
                }
                if (score.Director != null)
                {
                    Assert.That(score.Director.playOnAwake, Is.False, id);
                    Assert.That(score.Director.timeUpdateMode, Is.EqualTo(DirectorUpdateMode.Manual), id);
                    var outputs = score.Director.playableAsset.outputs.ToArray();
                    Assert.That(outputs, Is.Not.Empty, id);
                    foreach (var output in outputs)
                    {
                        var animator = score.Director.GetGenericBinding(output.sourceObject) as Animator;
                        Assert.That(animator != null && animator.transform.IsChildOf(owner.transform), Is.True, id);
                        Assert.That(score.CameraRig != null && score.CameraRig.transform.IsChildOf(animator.transform), Is.True, id);
                    }
                }

                var images = ImageState();
                var renderers = RendererState();
                foreach (bool mirrored in new[] { false, true })
                foreach (float time in new[] { 0f, owner.ReleaseTime, owner.ContactTime, owner.RecoveryTime, 1f })
                {
                    var frame = score.EvaluateCamera(time, owner.Duration, mirrored);
                    string context = id + " at " + time + (mirrored ? " mirrored" : string.Empty);
                    Assert.That(frame.Zoom, Is.InRange(.94f, 1.13f), context);
                    Assert.That(frame.Pan.magnitude, Is.LessThanOrEqualTo(64.001f), context);
                    Assert.That(Mathf.Abs(frame.Tilt), Is.LessThanOrEqualTo(1.5f), context);
                    Assert.That(ImageState(), Is.EqualTo(images), context + " preserves actor sprites and effect frames.");
                    Assert.That(RendererState(), Is.EqualTo(renderers), context + " preserves renderer ownership and state.");
                    Assert.That(arena.GetComponentsInChildren<Camera>(true), Is.Empty, context);
                    Assert.That(arena.GetComponentsInChildren<CinemachineBrain>(true), Is.Empty, context);
                    if (score.CameraRig != null) Assert.That(score.CameraRig.enabled, Is.False, context);
                }

                (Image Image, Sprite Sprite, Sprite Override, bool Enabled)[] ImageState() =>
                    arena.GetComponentsInChildren<Image>(true).Select(image => (image, image.sprite, image.overrideSprite, image.enabled)).ToArray();

                (Renderer Renderer, bool Enabled, bool ForceRenderingOff)[] RendererState() =>
                    arena.GetComponentsInChildren<Renderer>(true).Select(renderer => (renderer, renderer.enabled, renderer.forceRenderingOff)).ToArray();
            }
            finally { UnityEngine.Object.DestroyImmediate(arena); }

            void AddActor(string name, string monsterId)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + monsterId + ".asset");
                var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                image.transform.SetParent(arena.transform, false);
                image.sprite = monster.Front;
                Assert.That(image.sprite, Is.Not.Null, monsterId);
            }
        }
    }
}
