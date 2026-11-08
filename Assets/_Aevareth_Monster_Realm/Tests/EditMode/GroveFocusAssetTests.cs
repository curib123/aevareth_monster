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
        [Test] public void PersistentArtStaysCompactAndJustAboveHeadAtDifferentMonsterSizes()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(GroveFocusAuthoring.Prefab);
            var instance=Object.Instantiate(prefab.gameObject);
            try
            {
                var artwork=instance.GetComponentInChildren<SkillStatusPresentation>(true).Artwork;
                artwork.FollowMonsterHead=true;
                foreach(float height in new[]{160f,400f,640f})
                {
                    float visibleTop=height*.85f;
                    artwork.Fit(height,false,visibleTop);
                    artwork.SetCounter(3);
                    artwork.Sample(0f,true,true);
                    foreach(var loop in artwork.Loops)
                    {
                        if(loop.Image==null || !loop.Image.enabled)continue;
                        var rect=loop.Image.rectTransform;
                        float gap=rect.anchoredPosition.y-rect.rect.height*.5f-visibleTop;
                        Assert.That(gap,Is.InRange(4f,30f),
                            "Persistent artwork must hover close above the monster, not at its feet.");
                        Assert.That(rect.rect.width,Is.LessThanOrEqualTo(181f),
                            "Large body-bound sheets must render as compact overhead icons.");
                    }
                }
            }
            finally { Object.DestroyImmediate(instance); }
        }
    }
}
