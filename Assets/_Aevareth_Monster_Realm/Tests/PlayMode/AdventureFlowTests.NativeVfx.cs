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

        // Separate bounded batches keep the real camera's GPU readbacks below the
        // Test Framework's per-test timeout on slow software/remote renderers.
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch01() => NativeParticleVisibilityBatch(0);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch02() => NativeParticleVisibilityBatch(12);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch03() => NativeParticleVisibilityBatch(24);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch04() => NativeParticleVisibilityBatch(36);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch05() => NativeParticleVisibilityBatch(48);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch06() => NativeParticleVisibilityBatch(60);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch07() => NativeParticleVisibilityBatch(72);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch08() => NativeParticleVisibilityBatch(84);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch09() => NativeParticleVisibilityBatch(96);
        [UnityTest] public IEnumerator NativeParticlesAreVisibleBatch10() => NativeParticleVisibilityBatch(108);

        private IEnumerator NativeParticleVisibilityBatch(int start)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Particle visibility requires a graphics-enabled Unity test run.");
            yield return OpenWildBattle(MapElement.Grass);
            var player = SceneComponent<BattleCinematicPlayer>();
            var catalog = NativeField<BattleSkillPresentationCatalog>(player, "_catalog");
            var effectRoot = NativeField<RectTransform>(player, "_effectRoot");
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            Assert.That(camera, Is.Not.Null);
            var scaler = canvas.GetComponent<CanvasScaler>();
            Assert.That(scaler, Is.Not.Null);
            var stage = canvas.GetComponent<BattleStageLayout>();
            Assert.That(stage, Is.Not.Null);
            var portrait = canvas.GetComponent<PortraitFrame>();
            var previousTarget = camera.targetTexture;
            var previousActive = RenderTexture.active;
            float previousAspect = camera.aspect, previousScale = canvas.scaleFactor;
            bool scalerEnabled = scaler.enabled;
            var target = new RenderTexture(360, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var pixels = new Texture2D(360, 640, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target; camera.aspect = 360f / 640f; scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(360f / scaler.referenceResolution.x * 640f / scaler.referenceResolution.y);
                yield return null;
                Canvas.ForceUpdateCanvases(); portrait?.ApplyLayout(); stage.ApplyResponsiveLayout(); Canvas.ForceUpdateCanvases();
                var caster = FindImage("Player Back Art"); var receiver = FindImage("Enemy Front Art");
                Assert.That(BattleSkills.All.Count, Is.EqualTo(120), "Update the bounded batches when the catalog changes.");
                int index = start, checkedSkills = 0;
                foreach (var skill in BattleSkills.All.Skip(start).Take(12))
                {
                    var view = UnityEngine.Object.Instantiate(catalog.Find(skill.Id), effectRoot, false);
                    try
                    {
                        var rect = (RectTransform)view.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                        rect.offsetMin = rect.offsetMax = Vector2.zero;
                        Canvas.ForceUpdateCanvases();
                        Vector2 from = stage.VisualCenter(index % 2 == 0 ? caster : receiver);
                        Vector2 to = stage.VisualCenter(index % 2 == 0 ? receiver : caster);
                        if (view.NativeVfx.Recipe.Self) to = from;
                        view.BeginCast(71, false);
                        view.Sample(from, to, view.LocalTime(.60f), false, false);
                        var renderers = view.GetComponentsInChildren<ParticleSystemRenderer>(true);
                        Assert.That(renderers.Length, Is.GreaterThanOrEqualTo(4), skill.Id);
                        Assert.That(view.NativeVfx.LiveParticles, Is.GreaterThan(0), skill.Id);
                        var original = renderers.Select(renderer => renderer.enabled).ToArray();
                        Assert.That(original.Any(enabled => enabled), Is.True, skill.Id + " has no enabled particle renderer.");
                        for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = false;
                        Color32[] baseline = CaptureBattleParticles(camera, target, pixels);
                        for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = original[i];
                        Color32[] withParticles = CaptureBattleParticles(camera, target, pixels);
                        int changed = 0;
                        for (int i = 0; i < baseline.Length; i++)
                        {
                            var a = baseline[i]; var b = withParticles[i];
                            if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 6) changed++;
                        }
                        TestContext.WriteLine("PARTICLE_VISIBILITY " + skill.Id + " changedPixels=" + changed);
                        Assert.That(changed, Is.GreaterThan(8), skill.Id + " particles must change the real battle camera image.");
                        index++; checkedSkills++;
                    }
                    finally { view.ResetEffect(); UnityEngine.Object.DestroyImmediate(view.gameObject); }
                    yield return null;
                }
                Assert.That(checkedSkills, Is.EqualTo(12));
            }
            finally
            {
                RenderTexture.active = previousActive; camera.targetTexture = previousTarget; camera.aspect = previousAspect;
                canvas.scaleFactor = previousScale; scaler.enabled = scalerEnabled;
                portrait?.ApplyLayout(); stage.ApplyResponsiveLayout(); Canvas.ForceUpdateCanvases();
                UnityEngine.Object.Destroy(pixels); target.Release(); UnityEngine.Object.Destroy(target);
            }
        }

        private static Color32[] CaptureBattleParticles(Camera camera, RenderTexture target, Texture2D image)
        {
            Canvas.ForceUpdateCanvases();
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null) camera.Render();
            // The complete URP request prepares VFX Graph materials before culling.
            // SingleCameraRequest bypasses that step and can silently omit GPU effects.
            else UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = target });
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            return image.GetPixels32();
        }
    }
}
