using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Unity.Cinemachine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillExecutionCinemachineTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void AllSixteenAuthoredSkillIdsAreCoveredWithoutSpriteRegeneration()
        {
            Assert.That(SkillExecutionCinemachineAuthoring.SkillIds,Has.Length.EqualTo(16));
            Assert.That(SkillExecutionCinemachineAuthoring.SkillIds.Distinct().Count(),
                Is.EqualTo(16));
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Except(
                SkillExecutionCinemachineAuthoring.SkillIds),Is.Empty);
            Assert.That(SkillPresentationPolishAuthoring.SkillIds.Except(
                SkillExecutionCinemachineAuthoring.SkillIds),Is.Empty);
            foreach(string id in SkillExecutionCinemachineAuthoring.SkillIds)
                Assert.That(BattleSkills.Find(id),Is.Not.Null,id);
        }

        [Test]
        public void AuthoredCameraBuildsUpThenResolvesOnContactAndReturnsToRest()
        {
            const float release=.35f,contact=.68f,recovery=.84f;
            float first=BattleCinematicPlayer.CinematicCameraWeight(
                0f,release,contact,recovery,true,true);
            float charge=BattleCinematicPlayer.CinematicCameraWeight(
                .18f,release,contact,recovery,true,true);
            float launch=BattleCinematicPlayer.CinematicCameraWeight(
                release,release,contact,recovery,true,true);
            float impact=BattleCinematicPlayer.CinematicCameraWeight(
                contact,release,contact,recovery,true,true);
            float hold=BattleCinematicPlayer.CinematicCameraWeight(
                recovery,release,contact,recovery,true,true);
            float tail=BattleCinematicPlayer.CinematicCameraWeight(
                .95f,release,contact,recovery,true,true);
            Assert.That(first,Is.Zero);
            Assert.That(charge,Is.GreaterThan(first));
            Assert.That(launch,Is.GreaterThan(charge));
            Assert.That(impact,Is.GreaterThan(launch));
            Assert.That(hold,Is.EqualTo(1f).Within(.001f));
            Assert.That(tail,Is.LessThan(hold));
            Assert.That(BattleCinematicPlayer.CinematicCameraWeight(
                1f,release,contact,recovery,true,true),Is.Zero);
        }

        [Test]
        public void SupportSkillCameraIsQuieterThanAttackAndReturnsToIdle()
        {
            const float release=.35f,contact=.68f,recovery=.84f;
            float support=BattleCinematicPlayer.CinematicCameraWeight(
                contact,release,contact,recovery,false,true);
            float attack=BattleCinematicPlayer.CinematicCameraWeight(
                contact,release,contact,recovery,true,true);
            Assert.That(support,Is.InRange(.4f,.6f));
            Assert.That(attack,Is.GreaterThan(support));
            Assert.That(BattleCinematicPlayer.CinematicCameraWeight(
                1f,release,contact,recovery,false,true),Is.Zero);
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
                    Assert.That(mix.y,Is.InRange(.2f,.76f),id+" volume");
                }
                var critical=BattleSoundMix.Sample(skill,2,true);
                Assert.That(critical.y,Is.LessThanOrEqualTo(.76f));
            }
        }

        [TestCaseSource(typeof(SkillExecutionCinemachineAuthoring),
            nameof(SkillExecutionCinemachineAuthoring.SkillIds))]
        public void SavedCameraRigDoesNotTouchSpriteAnimationOrEnableRendering(string id)
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Root+"Prefabs/Skills/"+id+".prefab");
            Assert.That(owner,Is.Not.Null,id);
            if(owner.AuthoredSequence==null || owner.AuthoredSequence.CameraRig==null)
                Assert.Inconclusive("Run Tools/Aevareth/Skills/Polish 16 Skill Executions and Cinemachine first.");
            var score=owner.AuthoredSequence;
            Assert.That(score.CameraRig,Is.TypeOf<CinemachineCamera>());
            Assert.That(score.CameraRig.enabled,Is.False,
                "Manual virtual camera must not take over the Battle World camera or HUD.");
            Assert.That(score.CameraReferenceSize,Is.EqualTo(960f));
            Assert.That(score.Sprites.All(track=>track.Image!=null &&
                track.Frames.Length>0 && track.Frames.All(sprite=>sprite!=null)),Is.True);
            Assert.That(score.CameraZoom.Evaluate(owner.ContactTime),Is.InRange(1f,1.13f));
            Assert.That(Mathf.Abs(score.CameraTilt.Evaluate(owner.ContactTime)),
                Is.LessThanOrEqualTo(1.5f));
            foreach(var track in score.ImpactParticles)
                if(track.System!=null)
                    Assert.That(track.Start,Is.GreaterThanOrEqualTo(owner.ContactTime),
                        "Decorative impact VFX may not precede the combat damage marker.");
        }
    }
}
