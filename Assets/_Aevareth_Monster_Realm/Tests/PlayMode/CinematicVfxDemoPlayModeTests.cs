#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class CinematicVfxDemoPlayModeTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";

        [UnityTest]
        public IEnumerator FiveAuthoredScoresSeekHoldRewindAndResetWithoutLeakingParticlesOrTrails()
        {
            var host=new GameObject("Cinematic visual contract",typeof(RectTransform),typeof(Canvas));
            ((RectTransform)host.transform).sizeDelta=new Vector2(1080,1920);
            try
            {
                foreach(string id in new[]{"grass-vine-lash","water-bubble-shot","fire-kindle","poison-virulent-bloom","psychic-psycho-shield"})
                {
                    var source=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Root+"Prefabs/Skills/"+id+".prefab");
                    var view=Object.Instantiate(source,host.transform,false);view.gameObject.SetActive(true);
                    var rect=(RectTransform)view.transform;rect.sizeDelta=new Vector2(1080,1920);
                    var score=view.AuthoredSequence;
                    foreach(bool mirrored in new[]{false,true})
                    {
                        Vector2 from=mirrored?new Vector2(780,1260):new Vector2(300,960),to=mirrored?new Vector2(300,960):new Vector2(780,1260);
                        score.ConfigureCasterMotion((to-from)*.4f,Vector2.zero,mirrored);
                        foreach(float time in new[]{0,.2f,view.ReleaseTime,view.ContactTime,.9f,view.ContactTime,.2f,view.ContactTime})
                            view.Sample(from,to,time,false,false);
                        int count=score.ImpactParticles.Sum(t=>t.System.particleCount);
                        Assert.That(count,Is.GreaterThan(0),id+" must show the essential CPU contact burst.");
                        view.Sample(from,to,view.ContactTime,false,false);
                        Assert.That(score.ImpactParticles.Sum(t=>t.System.particleCount),Is.EqualTo(count),"A hit freeze cannot launch another burst.");
                        view.ResetEffect();
                        Assert.That(score.Particles.Concat(score.ImpactParticles).Sum(t=>t.System.particleCount),Is.Zero);
                        Assert.That(score.Trails.All(t=>!t.Line.enabled&&t.Line.positionCount==0),Is.True);
                        Assert.That(score.Meshes.All(t=>!t.Renderer.enabled),Is.True);
                        view.Sample(from,to,view.ContactTime,true,false);
                        Assert.That(score.Trails.All(t=>!t.Line.enabled),Is.True,"Reduced motion removes moving wakes.");
                        view.ResetEffect();
                    }
                    Object.DestroyImmediate(view.gameObject);
                    yield return null;
                }
            }
            finally {Object.DestroyImmediate(host);}
        }

        [Test]
        public void AuthoredMeshOffsetsMirrorCorrectlyForBothCasterSides()
        {
            var source = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Root+"Prefabs/Skills/grass-vine-lash.prefab");
            Assert.That(source, Is.Not.Null);
            var host = new GameObject("Mirrored mesh contract",typeof(RectTransform),typeof(Canvas));
            ((RectTransform)host.transform).sizeDelta = new Vector2(1080,1920);
            try
            {
                var view = Object.Instantiate(source,host.transform,false);
                ((RectTransform)view.transform).sizeDelta = new Vector2(1080,1920);
                var score = view.AuthoredSequence;
                var mesh = score.Meshes.Single(t => t.Renderer != null);
                // Existing sample prefabs currently author X=0. Exercise a nonzero
                // offset so a future asymmetrical authored mesh cannot regress.
                mesh.Offset = new Vector2(64,-90);
                foreach (bool mirrored in new[]{false,true})
                {
                    var from = mirrored ? new Vector2(780,960) : new Vector2(300,960);
                    var target = mirrored ? new Vector2(300,1260) : new Vector2(780,1260);
                    score.ConfigureCasterMotion(Vector2.zero,Vector2.zero,mirrored);
                    view.Sample(from,target,.8f,false,false);
                    Assert.That(mesh.Renderer.enabled,Is.True);
                    var rect = (RectTransform)view.transform;
                    var expected = rect.rect.min + Vector2.Scale(
                        (target + new Vector2(mirrored ? -64 : 64,-90)) /
                        new Vector2(1080,1920),rect.rect.size);
                    Assert.That(mesh.Renderer.transform.localPosition.x,
                        Is.EqualTo(expected.x).Within(.01f), "Mirror the authored horizontal offset.");
                    Assert.That(mesh.Renderer.transform.localPosition.y,
                        Is.EqualTo(expected.y).Within(.01f), "Preserve the authored vertical offset.");
                    view.ResetEffect();
                }
            }
            finally { Object.DestroyImmediate(host); }
        }

        [UnityTest]
        public IEnumerator PersistentBudgetsOnlyChangeWhenTheGameplayOwnerSuppliesAnotherCount()
        {
            var host=new GameObject("Status budget contract",typeof(RectTransform),typeof(Canvas));
            try
            {
                foreach(string id in new[]{"fire-kindle","poison-virulent-bloom","psychic-psycho-shield"})
                {
                    var source=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Prefabs/Skills/"+id+".prefab").GetComponentInChildren<SkillStatusPresentation>(true);
                    var status=Object.Instantiate(source,host.transform,false);
                    status.SetStatus(3,100,0,1,120,true);
                    status.Sample(1,false,false);status.Sample(500,false,false);status.ReactToHit();status.Sample(1000,false,false);
                    Assert.That(status.RemainingHits,Is.EqualTo(3));Assert.That(status.Aura.ObservedHits,Is.EqualTo(3));
                    if(status.IsShield)Assert.That(status.Aura.Icons.Count(i=>i.enabled),Is.EqualTo(3));
                    status.SetStatus(2,80,0,1,120,true);status.Sample(1001,false,true);
                    Assert.That(status.RemainingHits,Is.EqualTo(2));Assert.That(status.Aura.ObservedHits,Is.EqualTo(2));
                    status.ClearStatus();Assert.That(status.Aura.Systems.Sum(s=>s.particleCount),Is.Zero);
                    Object.DestroyImmediate(status.gameObject);yield return null;
                }
            }
            finally{Object.DestroyImmediate(host);}
        }

        [TestCase(PassiveKind.Momentum,50,100,false)]
        [TestCase(PassiveKind.Momentum,51,100,true)]
        [TestCase(PassiveKind.LastStand,35,100,false)]
        [TestCase(PassiveKind.LastStand,34,100,true)]
        [TestCase(PassiveKind.Precision,0,100,false)]
        public void PassiveIndicatorMatchesExistingStrictHpThresholds(PassiveKind passive,int hp,int maxHp,bool active)
        {Assert.That(SkillPassivePresentation.IsFunctionallyActive(passive,hp,maxHp),Is.EqualTo(active));}
    }
}
#endif
