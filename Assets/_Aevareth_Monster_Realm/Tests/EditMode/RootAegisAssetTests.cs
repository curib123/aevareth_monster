using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class RootAegisAssetTests
    {
        [Test] public void RootAegisBindsGuardPoseInterlockingWoodAndQuietPersistentBarrier()
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(RootAegisAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.5f)); Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.8f).Within(.001));
            Assert.That(owner.AuthoredSequence.CasterScaleY.Evaluate(.5f),Is.LessThan(1));
            Assert.That(owner.AuthoredSequence.CasterScaleY.Evaluate(1),Is.EqualTo(1));
            Assert.That(owner.AuthoredSequence.Particles.Sum(p=>p.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var cast=owner.AuthoredSequence.Sprites;
            var formation=cast.Single(t=>t.Image.name=="Interlocking bark plates");
            Assert.That(cast.Any(t=>t.Image.name=="Amber sap seal"),Is.False);
            Assert.That(cast.Where(t=>!t.Suppressed).Select(t=>t.Image.name),
                Is.EquivalentTo(new[]{"Interlocking bark plates"}),
                "Only the eight-frame shield formation should render during casting.");
            Assert.That(formation.Frames,Has.Length.EqualTo(8));
            Assert.That(formation.Frames.First().name,Is.EqualTo("aegis-00"));
            Assert.That(formation.Frames.Last().name,Is.EqualTo("aegis-07"));
            Assert.That(formation.Anchor,Is.EqualTo(SkillAuthoredSequence.Anchor.Caster));
            Assert.That(formation.FramesPerSecond,Is.EqualTo(5.6f).Within(.01f));
            Assert.That(owner.AuthoredSequence.UseParticleImpacts,Is.True);
            Assert.That(owner.AuthoredSequence.ImpactParticles.All(p => p.AboveCaster &&
                p.Anchor == SkillAuthoredSequence.Anchor.Caster), Is.True, "Shield activation follows the protected monster.");
            Assert.That(formation.Offset,Is.EqualTo(Vector2.zero));
            Assert.That(formation.Size,Is.EqualTo(new Vector2(225,270)));
            Assert.That(formation.Start,Is.LessThan(owner.ContactTime));
            Assert.That(formation.EndAtContact,Is.True);
            var art=owner.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
            Assert.That(art.Loops,Has.Length.EqualTo(1),"Root Aegis must show a single shield instead of rotating plates.");
            var shield=art.Loops[0];
            Assert.That(shield.Image.name,Is.EqualTo("Root Aegis Overhead Shield"));
            Assert.That(shield.Frames,Has.Length.EqualTo(4),"The shield should animate four unique active frames.");
            Assert.That(shield.Frames.Select(f=>f.name),Is.EqualTo(new[]{"aegis-08","aegis-09","aegis-10","aegis-11"}));
            Assert.That(shield.Frames[0],Is.EqualTo(shield.Image.sprite));
            Assert.That(shield.Position.x,Is.Zero,"The shield must hover above the monster, centered horizontally.");
            Assert.That(shield.Position.y,Is.Zero);
            Assert.That(art.FollowMonsterHead,Is.True,
                "Root Aegis is anchored above the visible head, not over the body.");
            Assert.That(art.HeadGap,Is.InRange(8f,18f));
            Assert.That(owner.AuthoredSequence.AnchorCasterSpritesAboveMonster,Is.True,
                "The casting frames must also stay clear of the monster.");
            Assert.That(owner.AuthoredSequence.CasterTopGap,Is.InRange(8f,18f));
            Assert.That(shield.Sway,Is.Zero,"No rotating shield icons.");
            Assert.That(shield.FramesPerSecond,Is.InRange(4f,7f));
            Assert.That(shield.ScalePulse,Is.InRange(.01f,.03f));
            Assert.That(shield.OpacityPulse,Is.GreaterThan(0));
            Assert.That(shield.CycleSeconds,Is.EqualTo(.8f).Within(.001f));
            Assert.That(shield.Opacity,Is.InRange(.93f,.98f));
            Assert.That(shield.Image.raycastTarget,Is.False);
            Assert.That(art.ReactionOrigin,Is.EqualTo(shield.Position),
                "Absorbed-hit art must break on the visible front shield.");
            Assert.That(art.ReactionFrames.Select(f=>f.name),Is.EqualTo(new[]{"aegis-12","aegis-13","aegis-14","aegis-15"}));
            Assert.That(art.HitFrameCount,Is.EqualTo(2),"On absorb, never show the shattering frames.");
            Assert.That(art.ReactionDuration,Is.EqualTo(.36f).Within(.001f));
            Assert.That(art.ExitStartFrame,Is.EqualTo(2)); Assert.That(art.ExitTravel.y,Is.InRange(-30f,-10f));
            Assert.That(art.Reaction.rectTransform.sizeDelta,Is.EqualTo(shield.Size));
            Assert.That(art.HitCue,Is.Not.Null); Assert.That(art.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(RootAegisAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }

        [Test] public void RootAegisShieldKeepsGapAboveSmallAndLargeMonsterSilhouettes()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(RootAegisAuthoring.Prefab);
            var instance=Object.Instantiate(prefab.gameObject);
            try
            {
                var artwork=instance.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
                Assert.That(artwork.FollowMonsterHead,Is.True);
                var shield=artwork.Loops[0];
                foreach(var height in new[]{160f,400f,640f})
                {
                    float visualTop=height*.85f;
                    artwork.Fit(height,false,visualTop);
                    artwork.SetCounter(3);
                    artwork.Sample(0f,false,false);
                    float bottom=shield.Image.rectTransform.anchoredPosition.y-
                        shield.Image.rectTransform.rect.height*shield.Image.rectTransform.localScale.y*.5f;
                    float gap=bottom-visualTop;
                    Assert.That(gap,Is.InRange(4f,30f),
                        "Root Aegis must hover close to the head without touching it at every evolution size.");
                }
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
