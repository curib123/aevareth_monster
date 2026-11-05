using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class GroveFocusAssetTests
    {
        [Test] public void SavedGroveFocusHasDistinctCastAndThreeCrownPersistentTemplate()
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(GroveFocusAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.3f));
            Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.72f).Within(.001));
            Assert.That(owner.AuthoredSequence.Particles.Sum(p=>p.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            Assert.That(status.gameObject.activeSelf,Is.False);
            var art=status.Artwork; Assert.That(art,Is.Not.Null);
            Assert.That(art.Loops.Count(t=>t.MinimumHits>0),Is.EqualTo(3));
            Assert.That(art.Loops.Where(t=>t.MinimumHits>0).Select(t=>t.MinimumHits),Is.EquivalentTo(new[]{1,2,3}));
            Assert.That(art.Loops.All(t=>t.Image!=null && !t.Image.raycastTarget && t.Frames.All(f=>f!=null)),Is.True);
            Assert.That(art.ReactionFrames.Length,Is.EqualTo(4));
            Assert.That(art.Voice.playOnAwake,Is.False); Assert.That(art.HitCue,Is.Not.Null); Assert.That(art.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(GroveFocusAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
    }
}
