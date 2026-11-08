using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AllTwelveSkillImportTests
    {
        private const string Base="Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void UnifiedZipManifestContainsExactlyTheTwelveRedrawsAndExcludesReferences()
        {
            Assert.That(AllTwelveCleanSkillAtlasImport.SkillIds,Has.Length.EqualTo(12));
            Assert.That(AllTwelveCleanSkillAtlasImport.SkillIds.Distinct().Count(),Is.EqualTo(12));
            Assert.That(AllTwelveCleanSkillAtlasImport.SkillIds.Take(4),
                Is.EqualTo(CleanOriginalSkillAtlasImport.SkillIds));
            Assert.That(AllTwelveCleanSkillAtlasImport.SkillIds.Skip(4),
                Is.EquivalentTo(SecondBatchSkillAuthoring.SkillIds));
            Assert.That(AllTwelveCleanSkillAtlasImport.SkillIds.Intersect(
                OriginalFourContactFrameAuthoring.SkillIds),Is.Empty,
                "Never overwrite the four original reference sprite sheets.");
            for(int i=0;i<4;i++)
                Assert.That(AllTwelveCleanSkillAtlasImport.SheetPath(i),
                    Does.Not.Contain("SecondBatch"));
            for(int i=4;i<12;i++)
                Assert.That(AllTwelveCleanSkillAtlasImport.SheetPath(i),
                    Is.EqualTo(SecondBatchSkillAuthoring.Atlas(
                        AllTwelveCleanSkillAtlasImport.SkillIds[i])));
        }

        [Test]
        public void RealContactFrameStartsAtContactAndPlaysThroughAllEightSprites()
        {
            const float contact=.70f,end=.90f;
            Assert.That(BattleSkillPresentation.ContactAtlasFrameIndex(
                contact-.0001f,contact,end,8),Is.EqualTo(-1));
            Assert.That(BattleSkillPresentation.ContactAtlasFrameIndex(
                contact,contact,end,8),Is.EqualTo(0),
                "The first real impact sprite must appear on the exact damage marker.");
            for(int index=0;index<8;index++)
            {
                float time=contact+(index+.5f)/8f*(end-contact);
                Assert.That(BattleSkillPresentation.ContactAtlasFrameIndex(
                    time,contact,end,8),Is.EqualTo(index));
            }
            Assert.That(BattleSkillPresentation.ContactAtlasFrameIndex(
                end,contact,end,8),Is.EqualTo(-1));
        }

        [Test]
        public void EnemyReceivesAttackContactButSupportIsAnchoredToItsCaster()
        {
            Assert.That(BattleSkillPresentation.ContactEffectTargetsCaster(SkillKind.Ranged),Is.False);
            Assert.That(BattleSkillPresentation.ContactEffectTargetsCaster(SkillKind.Direct),Is.False);
            Assert.That(BattleSkillPresentation.ContactEffectTargetsCaster(SkillKind.Debuff),Is.False);
            Assert.That(BattleSkillPresentation.ContactEffectTargetsCaster(SkillKind.Buff),Is.True);
            Assert.That(BattleSkillPresentation.ContactEffectTargetsCaster(SkillKind.Shield),Is.True);
        }

        [TestCase("grass-leaf-dart")]
        [TestCase("water-pressure-needle")]
        [TestCase("grass-grove-focus")]
        [TestCase("grass-seed-lance")]
        public void PreservedReferenceSpriteFramesAppearOnTheCorrectBattleMonsterAtImpact(string id)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Base+"Prefabs/Skills/"+id+".prefab");
            Assert.That(prefab,Is.Not.Null,id);
            if(prefab.ContactAtlasImage==null || prefab.ContactAtlasFrames.Count!=8)
                Assert.Inconclusive("Run Tools/Aevareth/Skills/Import All 12 Clean Skill Animations first.");

            var root=Object.Instantiate(prefab.gameObject);
            try
            {
                var cast=root.GetComponent<BattleSkillPresentation>();
                var rect=root.GetComponent<RectTransform>();
                rect.anchorMin=rect.anchorMax=Vector2.one*.5f;
                rect.sizeDelta=new Vector2(1080,1920);
                Vector2 from=new Vector2(215f,730f);
                Vector2 to=new Vector2(860f,700f);
                cast.ConfigureImpactHeadOffset(225f);
                cast.Sample(from,to,cast.ContactTime,false,false);
                var image=cast.ContactAtlasImage;
                Assert.That(image.sprite,Is.EqualTo(cast.ContactAtlasFrames[0]),
                    "Actual frame 9 must be sampled at impact, not only particles.");
                Assert.That(image.color.a,Is.GreaterThan(.2f),
                    "The impact must be visible on the contact/impact hold.");
                float x=image.rectTransform.anchoredPosition.x;
                bool self=id==GroveFocusAuthoring.Id;
                Assert.That(x,Is.EqualTo((self?from:to).x-540f).Within(2f),
                    "Attack impact goes to the enemy; buff activation goes to the caster.");
                if(self)Assert.That(image.rectTransform.anchoredPosition.y,
                    Is.GreaterThan(from.y-960f+225f),
                    "The Grove Focus activation must remain above its caster.");

                float end=Mathf.Min(.985f,
                    Mathf.Max(cast.RecoveryTime+.065f,cast.ContactTime+.13f));
                float midpoint=cast.ContactTime+.55f*(end-cast.ContactTime);
                cast.Sample(from,to,midpoint,false,false);
                Assert.That(image.sprite,Is.EqualTo(cast.ContactAtlasFrames[4]),
                    "The later impact and disappearance frames must be reached.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase("grass-bramble-feast")]
        [TestCase("grass-earthguard")]
        [TestCase("grass-cleansing-grove")]
        [TestCase("grass-eroding-roots")]
        [TestCase("grass-worldroot-rupture")]
        [TestCase("water-aqua-slash")]
        [TestCase("water-tide-focus")]
        [TestCase("water-aqua-wall")]
        public void EachBatchTwoSpriteSequenceContainsContactFramesAtCorrectRecipient(string id)
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Base+"Prefabs/Skills/"+id+".prefab");
            Assert.That(owner,Is.Not.Null,id);
            if(owner.AuthoredSequence==null || owner.AuthoredSequence.Sprites.Length!=4)
                Assert.Inconclusive("Import the all-12 ZIP to author the 16-frame Batch 02 casts.");
            var skill=BattleSkills.Find(id);
            var tracks=owner.AuthoredSequence.Sprites;
            Assert.That(tracks.All(t=>t.Frames.Length==4),Is.True);
            Assert.That(tracks[0].Start,Is.LessThan(owner.ReleaseTime));
            Assert.That(tracks[1].End,Is.GreaterThanOrEqualTo(owner.ContactTime));
            Assert.That(tracks[2].Start,Is.LessThanOrEqualTo(owner.ContactTime));
            Assert.That(tracks[2].End,Is.GreaterThan(owner.ContactTime));
            Assert.That(tracks[2].Suppressed,Is.False,
                "The original contact art must not be hidden behind particles.");
            Assert.That(tracks[2].Anchor,
                Is.EqualTo(BattleSkillPresentation.ContactEffectTargetsCaster(skill.Kind)?
                    SkillAuthoredSequence.Anchor.Caster:SkillAuthoredSequence.Anchor.Target));
            Assert.That(tracks[3].Start,Is.GreaterThan(owner.ContactTime));
            var atlas=AssetDatabase.LoadAllAssetsAtPath(
                SecondBatchSkillAuthoring.Atlas(id)).OfType<Sprite>()
                    .OrderBy(sprite=>sprite.name).ToArray();
            Assert.That(atlas,Has.Length.EqualTo(16));
            Assert.That(tracks[2].Frames,Is.EqualTo(atlas.Skip(8).Take(4)));
            Assert.That(tracks[3].Frames,Is.EqualTo(atlas.Skip(12).Take(4)));
        }
    }
}
