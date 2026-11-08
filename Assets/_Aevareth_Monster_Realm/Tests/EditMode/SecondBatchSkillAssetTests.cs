using System;
using System.IO;
using System.Linq;
using Aevareth.Core;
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
        [TestCase(1280,1280,true)]
        [TestCase(2048,2048,true)]
        [TestCase(1024,1024,false)]
        [TestCase(2048,1280,false)]
        [TestCase(4096,4096,false)]
        public void AtlasImporterAcceptsLegacyAndHdFourByFourFrames(
            int width,int height,bool expected)
        {
            Assert.That(SecondBatchAtlasImport.SupportedAtlasDimensions(width,height),
                Is.EqualTo(expected));
        }

        [Test]
        public void CleanOriginalFourImporterPreservesTheProtectedReferenceSkills()
        {
            Assert.That(CleanOriginalSkillAtlasImport.SkillIds,
                Is.EquivalentTo(new[]{"grass-vine-lash","grass-root-aegis",
                    "grass-thornbind","grass-verdant-surge"}));
            Assert.That(CleanOriginalSkillAtlasImport.SkillIds,
                Has.Length.EqualTo(4));
            var protectedSkills=new[]{"grass-leaf-dart","water-pressure-needle",
                "grass-grove-focus","grass-seed-lance"};
            Assert.That(CleanOriginalSkillAtlasImport.SkillIds.Intersect(protectedSkills),
                Is.Empty,"Protected user reference animations must not be replaced.");
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Intersect(protectedSkills),
                Is.Empty);
        }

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

        [Test]
        public void CurrentThreeMonsterShowcaseDefaultsToSecondBatch()
        {
            Assert.That(MonsterSkillShowcaseCheatData.TestMonsterIds,
                Is.EqualTo(new[]{"leafkit","barkskip","aquafin"}));
            Assert.That(MonsterSkillShowcaseCheatData.BuildFixtureJson(),
                Is.EqualTo(MonsterSkillShowcaseCheatData.BuildFixtureJson(true)));
            for(int index=0;index<3;index++)
                Assert.That(MonsterSkillShowcaseCheatData.Loadout(index)
                    .Select(skill=>skill.Id),Is.EqualTo(
                        MonsterSkillShowcaseCheatData.SecondBatchLoadouts[index]));
            Assert.That(SecondBatchSkillAuthoring.SkillIds.Except(
                MonsterSkillShowcaseCheatData.Loadout(0)
                    .Concat(MonsterSkillShowcaseCheatData.Loadout(1))
                    .Concat(MonsterSkillShowcaseCheatData.Loadout(2))
                    .Select(skill=>skill.Id)),Is.Empty);
        }

        [Test]
        public void CurrentThreeMonsterFixtureLoadsEquippedBatchTwoSkillsInAnIsolatedSession()
        {
            string directory=Path.Combine(
                Path.GetFullPath(Path.Combine(Application.dataPath,"..")),
                "Temp","AevarethBatch02FixtureTests");
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,Guid.NewGuid().ToString("N")+".json");
            try
            {
                File.WriteAllText(path,MonsterSkillShowcaseCheatData.BuildFixtureJson());
                var world=new WorldSession(path);
                Assert.That(world.LastError,Is.Empty);
                Assert.That(world.LoadedSaveVersion,Is.EqualTo(14));
                Assert.That(world.Progress.EquippedMonsterIds,
                    Is.EquivalentTo(MonsterSkillShowcaseCheatData.TestMonsterIds));
                for(int i=0;i<3;i++)
                {
                    var monster=MonsterSkillShowcaseCheatData.LoadMonster(i);
                    var expected=MonsterSkillShowcaseCheatData.SecondBatchLoadouts[i];
                    Assert.That(world.Progress.GetMonsterLevel(monster.Id),Is.EqualTo(100));
                    Assert.That(world.Progress.GetEquippedSkills(monster)
                        .Select(skill=>skill?.Id),Is.EqualTo(expected));
                    var battle=new BattleState(monster,monster,false,2407,100,100,
                        equippedSkills:MonsterSkillShowcaseCheatData.Loadout(i));
                    Assert.That(battle.Skills.Select(skill=>skill.Id),Is.EqualTo(expected));
                    for(int slot=0;slot<4;slot++)
                        Assert.That(battle.GetSkillUses(slot),
                            Is.EqualTo(battle.Skills[slot].MaxUses));
                }
                Assert.That(world.Progress.CompletedNodes,Is.Empty,
                    "Skill testing must not auto-complete the story.");
                Assert.That(Path.GetFullPath(path),
                    Is.Not.EqualTo(Path.GetFullPath(JourneySavePaths.WorldPath)));
            }
            finally
            {
                if(File.Exists(path))File.Delete(path);
            }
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
            var atlas=AssetDatabase.LoadAssetAtPath<Texture2D>(SecondBatchSkillAuthoring.Atlas(id));
            var frames=AssetDatabase.LoadAllAssetsAtPath(SecondBatchSkillAuthoring.Atlas(id))
                .OfType<Sprite>().ToArray();
            Assert.That(frames.Length,Is.EqualTo(16));
            Assert.That(atlas,Is.Not.Null);
            Assert.That(frames.All(frame=>
                Mathf.Abs(frame.rect.width-atlas.width/4f)<1f &&
                Mathf.Abs(frame.rect.height-atlas.height/4f)<1f),Is.True,
                "Reimporting HD artwork must resize all 16 cells, not keep 320px legacy slices.");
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

        [TestCaseSource(typeof(SecondBatchSkillAuthoring),nameof(SecondBatchSkillAuthoring.SkillIds))]
        public void PolishedAtlasFramesHaveSmoothPhaseCrossFadesAndAndroidParticleBudget(string id)
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
            Assert.That(owner,Is.Not.Null);
            if(owner.AuthoredSequence==null)
                Assert.Inconclusive("Import Batch 02 ZIP before validating saved cinematic polish.");
            var score=owner.AuthoredSequence;
            Assert.That(score.Sprites,Has.Length.EqualTo(4));
            for(int i=0;i<4;i++)
            {
                var track=score.Sprites[i];
                Assert.That(track.Frames,Has.Length.EqualTo(4));
                Assert.That(track.FramesPerSecond,Is.GreaterThan(0));
                Assert.That(track.Opacity.Evaluate(0f),Is.LessThan(.12f),
                    "No hard pop at a sprite phase entry.");
                Assert.That(track.Opacity.Evaluate(1f),Is.LessThan(.12f),
                    "The previous phase should fade out cleanly.");
                if(i>0)Assert.That(score.Sprites[i-1].End,Is.GreaterThan(track.Start),
                    "Adjacent sprite phases need a short overlap for smooth handoff.");
            }
            Assert.That(score.Sprites[3].End,Is.LessThanOrEqualTo(1f));
            Assert.That(score.Particles.Sum(track=>track.System.main.maxParticles)
                +score.ImpactParticles.Sum(track=>track.System.main.maxParticles),
                Is.LessThanOrEqualTo(40),"Android particle cap must remain bounded.");
            Assert.That(score.CameraZoom.Evaluate(owner.ContactTime),Is.InRange(1f,1.12f));
            Assert.That(score.CameraShake.Evaluate(owner.ContactTime),Is.LessThanOrEqualTo(6f));
            Assert.That(score.ImpactParticles[0].Essential,Is.True,
                "The impact stays legible at reduced Android quality.");
            var skill=BattleSkills.Find(id);
            if(skill.Kind==SkillKind.Direct)
                Assert.That(score.Sprites[1].Anchor,
                    Is.EqualTo(SkillAuthoredSequence.Anchor.Caster),
                    "Direct attack buildup follows the attacking monster.");
            if(SkillStatusPresentation.Supports(skill))
            {
                var art=owner.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
                Assert.That(art,Is.Not.Null);
                Assert.That(art.HideLoopDuringReaction,Is.True);
                Assert.That(art.HeadGap,Is.InRange(8f,18f));
                Assert.That(art.Loops.Length,Is.EqualTo(1));
                Assert.That(art.Loops[0].MinimumHits,Is.EqualTo(1));
                Assert.That(art.Loops[0].Frames,Has.Length.EqualTo(4));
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
