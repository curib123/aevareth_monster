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
            var seal=cast.Single(t=>t.Image.name=="Amber sap seal");
            Assert.That(cast.Where(t=>!t.Suppressed).Select(t=>t.Image.name),
                Is.EquivalentTo(new[]{"Interlocking bark plates","Amber sap seal"}),
                "The cast should display only the frontal shield, not roots or orbiting decorations.");
            Assert.That(formation.Offset,Is.EqualTo(new Vector2(150,170)));
            Assert.That(seal.Offset,Is.EqualTo(formation.Offset));
            Assert.That(formation.Size,Is.EqualTo(new Vector2(350,430)));
            Assert.That(formation.Start,Is.LessThan(seal.Start));
            Assert.That(seal.EndAtContact,Is.False);
            var art=owner.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
            Assert.That(art.Loops,Has.Length.EqualTo(1),"Root Aegis must show a single shield instead of rotating plates.");
            var shield=art.Loops[0];
            Assert.That(shield.Image.name,Is.EqualTo("Root Aegis Front Shield"));
            Assert.That(shield.Frames,Has.Length.EqualTo(4),"The shield should animate four unique active frames.");
            Assert.That(shield.Frames[0],Is.EqualTo(shield.Image.sprite));
            Assert.That(shield.Position.x,Is.GreaterThan(0),"The barrier must stand ahead of its caster.");
            Assert.That(shield.Position.y,Is.InRange(100,250));
            Assert.That(shield.Sway,Is.Zero,"No rotating shield icons.");
            Assert.That(shield.FramesPerSecond,Is.InRange(4f,7f));
            Assert.That(shield.ScalePulse,Is.InRange(.02f,.06f));
            Assert.That(shield.OpacityPulse,Is.GreaterThan(0));
            Assert.That(shield.CycleSeconds,Is.InRange(1.2f,2.5f));
            Assert.That(shield.Opacity,Is.InRange(.8f,.9f));
            Assert.That(shield.Image.raycastTarget,Is.False);
            Assert.That(art.ReactionOrigin,Is.EqualTo(shield.Position),
                "Absorbed-hit art must break on the visible front shield.");
            Assert.That(art.ExitStartFrame,Is.EqualTo(2)); Assert.That(art.ExitTravel.y,Is.LessThan(0));
            Assert.That(art.HitCue,Is.Not.Null); Assert.That(art.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(RootAegisAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
    }
}
