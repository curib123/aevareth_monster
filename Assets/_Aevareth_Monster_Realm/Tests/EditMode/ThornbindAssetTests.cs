using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ThornbindAssetTests
    {
        [Test] public void ThornbindKeepsItsDamageAndDebuffWithOriginalBriarAssets()
        {
            var skill=BattleSkills.Find(ThornbindAuthoring.Id);
            Assert.That(skill.PowerPercent,Is.EqualTo(75)); Assert.That(skill.Status,Is.EqualTo(StatusKind.Weaken));
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ThornbindAuthoring.Prefab);
            Assert.That(owner.Duration,Is.EqualTo(2.8f)); Assert.That(owner.ContactTime*owner.Duration,Is.EqualTo(1.96f).Within(.001));
            Assert.That(owner.AuthoredSequence.Particles.Sum(p=>p.System.main.maxParticles),Is.LessThanOrEqualTo(40));
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            Assert.That(status.Artwork.Loops.Length,Is.EqualTo(1));
            Assert.That(status.Artwork.Loops[0].Position.y,Is.LessThan(100),"Briars attach at ankle height.");
            Assert.That(status.Artwork.Loops[0].Frames.Length,Is.EqualTo(4));
            Assert.That(status.Artwork.ExitStartFrame,Is.EqualTo(2));
            Assert.That(status.Artwork.HitCue,Is.Not.Null); Assert.That(status.Artwork.ExitCue,Is.Not.Null);
            Assert.That(AssetDatabase.LoadAllAssetsAtPath(ThornbindAuthoring.Sheet).OfType<Sprite>().Count(),Is.EqualTo(16));
        }
        [Test] public void PersistentArtStaysCompactAndJustAboveHeadAtDifferentMonsterSizes()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(ThornbindAuthoring.Prefab);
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
