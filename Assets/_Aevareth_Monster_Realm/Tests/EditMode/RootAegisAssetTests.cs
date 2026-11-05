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
            var art=owner.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
            Assert.That(art.Loops[0].Frames.Length,Is.EqualTo(4)); Assert.That(art.Loops[0].Opacity,Is.InRange(.6f,.8f));
            Assert.That(art.ExitStartFrame,Is.EqualTo(2)); Assert.That(art.ExitTravel.y,Is.LessThan(0));
            Assert.That(art.HitCue,Is.Not.Null); Assert.That(art.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(RootAegisAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
    }
}
