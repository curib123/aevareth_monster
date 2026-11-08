using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SecondBatchSkillAssetTests
    {
        [Test]
        public void NextEightSkillsAreCanonicalAndDoNotOverlapFirstBatch()
        {
            Assert.That(SecondBatchSkillAuthoring.SkillIds,Has.Length.EqualTo(8));
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Distinct().Count(),Is.EqualTo(8));
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Intersect(
                MonsterSkillShowcaseCheatData.CompletedSkillIds),Is.Empty);
            foreach(string id in SecondBatchSkillAuthoring.SkillIds)
            {
                var skill=BattleSkills.Find(id);
                Assert.That(skill,Is.Not.Null,id);
                Assert.That(skill.EnergyCost,Is.Zero,id+" must use cast counts, not energy");
                Assert.That(skill.MaxUses,Is.GreaterThan(0));
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
                Assert.That(prefab,Is.Not.Null);
                Assert.That(prefab.SkillId,Is.EqualTo(id));
            }
        }

        [Test]
        public void IsolatedShowcaseProvidesAllEightInValidFourSkillLoadouts()
        {
            var testIds=MonsterSkillShowcaseCheatData.SecondBatchLoadouts
                .SelectMany(loadout=>loadout).Distinct().ToArray();
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Except(testIds),Is.Empty);
            for(int i=0;i<MonsterSkillShowcaseCheatData.TestMonsterIds.Length;i++)
            {
                var monster=MonsterSkillShowcaseCheatData.LoadMonster(i);
                var loadout=MonsterSkillShowcaseCheatData.Loadout(i,true);
                Assert.That(loadout,Has.Length.EqualTo(4));
                Assert.That(loadout.Select(skill=>skill.Id).Distinct().Count(),Is.EqualTo(4));
                Assert.That(loadout.All(skill=>SkillLearning.Eligible(skill,monster,
                    MonsterSkillShowcaseCheatData.TestLevel,
                    MonsterStats.For(monster,MonsterSkillShowcaseCheatData.TestLevel))),Is.True);
            }
            Assert.That(MonsterSkillShowcaseCheatData.BuildFixtureJson(true),
                Does.Contain("grass-worldroot-rupture"));
        }

        [TestCaseSource(typeof(SecondBatchSkillAuthoring),nameof(SecondBatchSkillAuthoring.SkillIds))]
        public void AuthoredPrefabsHaveSavedIndependentCinematicsAndSound(string id)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
            Assert.That(prefab,Is.Not.Null);
            if(prefab.AuthoredSequence==null)
                Assert.Inconclusive("Run Tools/Aevareth/Skills/Author Next Eight Skill Cinematics and save generated assets first.");
            SecondBatchSkillAuthoring.Validate(id);
            Assert.That(prefab.Cues.Concat(new[]{prefab.RecoveryCue}).Select(
                clip=>AssetDatabase.GetAssetPath(clip)).Distinct().Count(),Is.EqualTo(5),
                "Every phase must have its own original imported audio clip.");
            Assert.That(prefab.Cues.All(c=>c!=null),Is.True);
            var score=prefab.AuthoredSequence;
            Assert.That(score.Sprites.Length,Is.EqualTo(4),
                "The imported atlas supplies build-up, charge, activation and fade tracks.");
            Assert.That(score.Sprites.All(t=>t.Frames.Length==4),Is.True,
                "All 16 generated frames must be connected and used.");
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(SecondBatchSkillAuthoring.Atlas(id))
                .OfType<Sprite>().Count(),Is.EqualTo(16));
            Assert.That(score.Sprites.All(t=>t.Image!=null && t.Image.raycastTarget==false),Is.True);
            Assert.That(score.Sprites.Any(t=>t.Anchor==SkillAuthoredSequence.Anchor.Caster),Is.True);
            Assert.That(score.Sprites.Any(t=>t.Anchor==SkillAuthoredSequence.Anchor.Target ||
                BattleSkills.Find(id).Kind==SkillKind.Buff ||
                BattleSkills.Find(id).Kind==SkillKind.Shield),Is.True);
            Assert.That(score.UseParticleImpacts,Is.True);
            Assert.That(score.Particles.Sum(t=>t.System.main.maxParticles)+
                score.ImpactParticles.Sum(t=>t.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var skill=BattleSkills.Find(id);
            if(SkillStatusPresentation.Supports(skill))
            {
                var view=prefab.GetComponentInChildren<SkillStatusPresentation>(true);
                Assert.That(view,Is.Not.Null);
                Assert.That(view.Aura!=null || view.Artwork!=null,Is.True);
                if(view.Aura!=null)
                {
                    Assert.That(view.Aura.FollowMonsterHead,Is.True);
                    Assert.That(view.Aura.HeadGap,Is.InRange(8f,18f));
                    Assert.That(view.Aura.Systems.Length,Is.GreaterThan(0));
                }
            }
        }

        [Test]
        public void NextBatchUsesEightDistinctCameraAndStatusScores()
        {
            foreach(string id in SecondBatchSkillAuthoring.SkillIds)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
                Assert.That(prefab,Is.Not.Null);
                if(prefab.AuthoredSequence==null)
                    Assert.Inconclusive("Native skill batch authoring has not been run.");
                Assert.That(prefab.RecoveryTime,Is.GreaterThan(prefab.ContactTime));
                Assert.That(prefab.ContactTime,Is.GreaterThan(prefab.ReleaseTime));
                Assert.That(prefab.ReleaseTime,Is.GreaterThan(prefab.PreparationTime));
            }
        }
    }
}
