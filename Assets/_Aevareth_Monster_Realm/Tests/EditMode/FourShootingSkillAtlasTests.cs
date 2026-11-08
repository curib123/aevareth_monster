using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class FourShootingSkillAtlasTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void ImportManifestContainsOnlyFourRedesignsAndNeverThreeReferences()
        {
            Assert.That(FourShootingSkillAtlasImport.SkillIds,
                Is.EquivalentTo(new[]{"grass-verdant-surge",
                    "grass-bramble-feast","grass-worldroot-rupture",
                    "water-aqua-slash"}));
            Assert.That(FourShootingSkillAtlasImport.SkillIds,
                Has.Length.EqualTo(4));
            Assert.That(FourShootingSkillAtlasImport.SkillIds.Distinct().Count(),
                Is.EqualTo(4));
            Assert.That(FourShootingSkillAtlasImport.SkillIds.Intersect(
                new[]{"grass-leaf-dart","grass-seed-lance",
                    "water-pressure-needle"}),Is.Empty);
            Assert.That(FourShootingSkillAtlasImport.SheetPath("grass-verdant-surge"),
                Is.EqualTo(VerdantSurgeAuthoring.Sheet));
            Assert.That(FourShootingSkillAtlasImport.SheetPath("water-aqua-slash"),
                Is.EqualTo(SecondBatchSkillAuthoring.Atlas("water-aqua-slash")));
        }

        [Test]
        public void OriginalFourMenuRecognizesShootingZipAndDoesNotReportMissingVineLash()
        {
            var ranged=FourShootingSkillAtlasImport.SkillIds
                .Select(id=>id+".png").ToArray();
            Assert.That(CleanOriginalSkillAtlasImport.IsShootingSkillPackage(ranged),
                Is.True,"The four-shooting ZIP should be routed to the proper importer.");

            var original=CleanOriginalSkillAtlasImport.SkillIds
                .Select(id=>id+".png").ToArray();
            Assert.That(CleanOriginalSkillAtlasImport.IsShootingSkillPackage(original),
                Is.False,"Original-four atlas pack must still use its existing importer.");

            var allTwelve=AllTwelveCleanSkillAtlasImport.SkillIds
                .Select(id=>id+".png").ToArray();
            Assert.That(CleanOriginalSkillAtlasImport.IsShootingSkillPackage(allTwelve),
                Is.False,"The complete 12-skill ZIP must not be misidentified.");
            Assert.That(CleanOriginalSkillAtlasImport.IsShootingSkillPackage(
                ranged.Concat(new[]{"extra.png"})),Is.False);
        }

        [TestCaseSource(typeof(FourShootingSkillAtlasImport),
            nameof(FourShootingSkillAtlasImport.SkillIds))]
        public void AllSixteenFramesReachCorrectProjectileAndTargetPhases(string id)
        {
            string sheet=FourShootingSkillAtlasImport.SheetPath(id);
            var sprites=AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>()
                .OrderBy(frame=>frame.name).ToArray();
            if(sprites.Length!=16 || sprites.Any(s=>Mathf.Abs(s.rect.width-512f)>1f))
                Assert.Inconclusive(
                    "Run Tools/Aevareth/Skills/Import 4 Redesigned Shooting Animations first.");

            var skill=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Root+"Prefabs/Skills/"+id+".prefab");
            Assert.That(skill,Is.Not.Null);
            if(skill.AuthoredSequence==null)
                Assert.Inconclusive("The canonical skill has not yet been authored.");

            var tracks=skill.AuthoredSequence.Sprites;
            Assert.That(tracks.All(t=>t.Image!=null && t.Frames.All(f=>f!=null)),Is.True);
            if(id=="grass-verdant-surge")
            {
                Assert.That(tracks.Any(t=>t.Anchor==SkillAuthoredSequence.Anchor.Projectile &&
                    t.Start<=skill.ContactTime && t.End>=skill.ReleaseTime),Is.True);
                Assert.That(tracks.Any(t=>t.Anchor==SkillAuthoredSequence.Anchor.Target &&
                    t.Start<=skill.ContactTime &&
                    t.End>skill.ContactTime && !t.Suppressed),Is.True);
            }
            else
            {
                Assert.That(tracks.Length,Is.EqualTo(4));
                for(int phase=0;phase<4;phase++)
                    Assert.That(tracks[phase].Frames,
                        Is.EqualTo(sprites.Skip(phase*4).Take(4)),
                        "The full buildup–flight–impact–fade sequence must be retained.");
                Assert.That(tracks[2].Anchor,Is.EqualTo(SkillAuthoredSequence.Anchor.Target));
                Assert.That(tracks[2].Start,Is.LessThanOrEqualTo(skill.ContactTime));
                Assert.That(tracks[2].End,Is.GreaterThan(skill.ContactTime));
                Assert.That(tracks[2].Suppressed,Is.False);
                Assert.That(tracks[3].Anchor,Is.EqualTo(SkillAuthoredSequence.Anchor.Target));
            }
        }
    }
}
