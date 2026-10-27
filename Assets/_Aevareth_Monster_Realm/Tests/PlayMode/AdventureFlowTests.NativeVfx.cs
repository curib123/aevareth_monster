using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static T NativeField<T>(object owner,string field) =>
            (T)owner.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);

        [UnityTest] public IEnumerator NativeVfxUltimateUsesAStageOnlyCameraAndRestoresWithoutSaving()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player=SceneComponent<BattleCinematicPlayer>();player.Muted=true;player.ReducedMotion=false;
            var arena=NativeField<RectTransform>(player,"_arena");
            Vector3 scale=arena.localScale;Vector2 position=arena.anchoredPosition;
            string save=File.ReadAllText(WorldPath);float globalTime=Time.timeScale;
            var caster=FindImage("Player Back Art");var target=FindImage("Enemy Front Art");
            var cast=player.PlaySkill(BattleSkills.NativeLearnset(MapElement.Fire)[5],caster,target,null,false,30,true);
            float peak=1;
            try
            {
                while(cast.MoveNext())
                {peak=Mathf.Max(peak,arena.localScale.x/scale.x);Assert.That(Time.timeScale,Is.EqualTo(globalTime));yield return cast.Current;}
                Assert.That(peak,Is.GreaterThan(1.03f),"An ultimate needs a stronger bounded push than a normal cast.");
                Assert.That(peak,Is.LessThanOrEqualTo(1.07f));
                Assert.That(arena.localScale,Is.EqualTo(scale));Assert.That(arena.anchoredPosition,Is.EqualTo(position));
                Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(save),"Presentation must never commit combat.");
            }
            finally{(cast as System.IDisposable)?.Dispose();player.ResetPresentation();}
        }

        [UnityTest] public IEnumerator NativeVfxAudioUsesThreeReusableIndependentVoicesAndMuteStopsThem()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player=SceneComponent<BattleCinematicPlayer>();player.Muted=false;player.ReducedMotion=false;
            var caster=FindImage("Player Back Art");var target=FindImage("Enemy Front Art");
            var cast=player.PlaySkill(BattleSkills.NativeLearnset(MapElement.Fire)[5],caster,target,null,false,30,true);
            try
            {
                Assert.That(cast.MoveNext(),Is.True);yield return null;
                var source=NativeField<AudioSource>(player,"_audio");
                var voices=source.GetComponentsInChildren<AudioSource>(true).Where(v=>v==source||v.name.StartsWith("Skill audio voice ",System.StringComparison.Ordinal)).ToArray();
                Assert.That(voices.Length,Is.EqualTo(3),"Charge, flight and impact need bounded independent pitches.");
                var originals=voices.ToArray();
                float chargePitch=source.pitch;bool released=false;
                while(cast.MoveNext())
                {
                    var flight=voices.Single(v=>v.name=="Skill audio voice 1");
                    if(flight.clip!=null)
                    {
                        released=true;
                        Assert.That(source.pitch,Is.EqualTo(chargePitch),"Release must not retune the charge voice.");
                        Assert.That(flight.pitch,Is.Not.EqualTo(chargePitch));
                    }
                    // A slow frame can cross release and contact together. Inspect the independent
                    // release voice on that sample too, before ending this phase check.
                    if(player.HasImpacted)break;
                    yield return cast.Current;
                }
                Assert.That(released,Is.True);
                player.Muted=true;
                Assert.That(voices.All(v=>v.mute&&!v.isPlaying),Is.True);
                player.ResetPresentation();
                cast=player.PlaySkill(BattleSkills.NativeLearnset(MapElement.Fire)[0],target,caster,null,true,0,false);
                cast.MoveNext();
                Assert.That(source.GetComponentsInChildren<AudioSource>(true).Where(v=>v==source||v.name.StartsWith("Skill audio voice ",System.StringComparison.Ordinal)),Is.EquivalentTo(originals));
            }
            finally{(cast as System.IDisposable)?.Dispose();player.ResetPresentation();}
        }

        [UnityTest] public IEnumerator NativeVfxReducedMotionFreezesTheAnimatedGlyphAndClearsEveryLayerOnTargetLoss()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player=SceneComponent<BattleCinematicPlayer>();player.Muted=true;player.ReducedMotion=true;
            var caster=FindImage("Player Back Art");var target=FindImage("Enemy Front Art");
            var cast=player.PlaySkill(BattleSkills.NativeLearnset(MapElement.Water)[0],caster,target,null,false,10,false);
            SkillVfxLayer native=null;
            try
            {
                while(cast.MoveNext())
                {
                    native=player.ActiveGraphic.GetComponentInParent<SkillVfxLayer>();Assert.That(native,Is.Not.Null);
                    var glyph=native.transform.Find("Animated Cast Accent/Glyph");
                    Assert.That(glyph.localScale,Is.EqualTo(Vector3.one));
                    Assert.That(Quaternion.Angle(glyph.localRotation,Quaternion.identity),Is.LessThan(.01f));
                    Assert.That(native.LiveParticles,Is.LessThanOrEqualTo(192));
                    if(player.HasImpacted)break;
                    yield return cast.Current;
                }
                target.gameObject.SetActive(false);Assert.That(cast.MoveNext(),Is.False);
                Assert.That(native.LiveParticles,Is.Zero);
                Assert.That(native.GetComponentsInChildren<TrailRenderer>(true).All(t=>t.positionCount==0),Is.True);
                Assert.That(player.IsPlaying,Is.False);
            }
            finally{target.gameObject.SetActive(true);(cast as System.IDisposable)?.Dispose();player.ResetPresentation();}
        }
        [UnityTest] public IEnumerator NativeVfxAllSkillsReuseSamplingBuffersWithinTheParticleBudget()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player=SceneComponent<BattleCinematicPlayer>();
            var catalog=NativeField<BattleSkillPresentationCatalog>(player,"_catalog");
            var effectRoot=NativeField<RectTransform>(player,"_effectRoot");
            foreach(var skill in BattleSkills.All)
            {
                var view=UnityEngine.Object.Instantiate(catalog.Find(skill.Id),effectRoot,false);
                try
                {
                    var rect=(RectTransform)view.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
                    rect.offsetMin=rect.offsetMax=Vector2.zero;
                    Canvas.ForceUpdateCanvases();var native=view.NativeVfx;
                    Assert.That(native,Is.Not.Null,skill.Id);view.BeginCast(71,false);
                    Vector2 from=new Vector2(315,1040),to=native.Recipe.Self?from:new Vector2(805,1335);
                    int peak=0;
                    for(int frame=1;frame<100;frame++)
                    {native.Sample(from,to,frame/100f,false,false);peak=Mathf.Max(peak,native.LiveParticles);}
                    native.Sample(from,to,.59f,false,false);
                    long before=System.GC.GetAllocatedBytesForCurrentThread();
                    long started=System.Diagnostics.Stopwatch.GetTimestamp();
                    for(int frame=0;frame<100;frame++)native.Sample(from,to,.54f+frame*.003f,false,false);
                    long ticks=System.Diagnostics.Stopwatch.GetTimestamp()-started;
                    long allocated=System.GC.GetAllocatedBytesForCurrentThread()-before;
                    Assert.That(peak,Is.LessThanOrEqualTo(192),skill.Id);
                    Assert.That(allocated,Is.Zero,"Warm sampling must reuse its managed buffers: "+skill.Id);
                    TestContext.WriteLine("NATIVE_METRICS "+skill.Id+" peak="+peak+" bytes="+allocated+
                        " us="+(ticks*1000000d/System.Diagnostics.Stopwatch.Frequency/100).ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
                    native.ResetEffect();Assert.That(native.LiveParticles,Is.Zero);
                }
                finally{UnityEngine.Object.DestroyImmediate(view.gameObject);}
            }
            yield return null;
        }
    }
}
