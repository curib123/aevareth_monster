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
                        // Each cue plays at its authored pitch so its baked beats stay on their frames.
                        Assert.That(flight.pitch,Is.EqualTo(BattleSoundMix.AuthoredPitch));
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

        [UnityTest]
        public IEnumerator SavedCastReducedMotionSuppressesItsWakeAndClearsEveryLayerOnTargetLoss()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player = SceneComponent<BattleCinematicPlayer>();
            player.Muted = true;
            player.ReducedMotion = true;
            var caster = FindImage("Player Back Art");
            var target = FindImage("Enemy Front Art");
            Vector2 original = caster.rectTransform.anchoredPosition;
            var cast = player.PlaySkill(BattleSkills.Find("electric-lightning-dash"), caster, target, null, false, 10, false);
            try
            {
                Assert.That(cast.MoveNext(), Is.True);
                var active = NativeField<BattleSkillPresentation>(player, "_active");
                var score = active.AuthoredSequence;
                Assert.That(score.Trails, Is.Not.Empty);
                var systems = score.Particles.Concat(score.ImpactParticles).Select(track => track.System)
                    .Where(system => system != null).Distinct().ToArray();
                bool sawWakeWindow = false;
                do
                {
                    sawWakeWindow |= score.Trails.Any(track => player.NormalizedTime >= track.Start && player.NormalizedTime < track.End);
                    Assert.That(score.Trails.All(track => !track.Line.enabled && track.Line.positionCount == 0), Is.True);
                    Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(original));
                    Assert.That(systems.Sum(system => system.particleCount), Is.LessThanOrEqualTo(192));
                    if (player.HasImpacted) break;
                    yield return cast.Current;
                } while (cast.MoveNext());
                Assert.That(player.HasImpacted && sawWakeWindow, Is.True);
                target.gameObject.SetActive(false);
                Assert.That(cast.MoveNext(), Is.False);
                Assert.That(systems.Sum(system => system.particleCount), Is.Zero);
                Assert.That(score.Trails.All(track => !track.Line.enabled && track.Line.positionCount == 0), Is.True);
                Assert.That(active.gameObject.activeSelf, Is.False);
                Assert.That(player.IsPlaying, Is.False);
            }
            finally
            {
                target.gameObject.SetActive(true);
                (cast as System.IDisposable)?.Dispose();
                player.ResetPresentation();
            }
        }

        [UnityTest]
        public IEnumerator SavedSkillsReuseSamplingBuffersWithinTheParticleBudget()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var player = SceneComponent<BattleCinematicPlayer>();
            var effectRoot = NativeField<RectTransform>(player, "_effectRoot");
            long calibration = System.GC.GetAllocatedBytesForCurrentThread();
            System.GC.KeepAlive(new byte[1024]);
            bool allocationCounterWorks = System.GC.GetAllocatedBytesForCurrentThread() > calibration;
            int authored = 0, fallback = 0, peak = 0;
            foreach (var skill in BattleSkills.All)
            {
                var source = player.Catalog.Find(skill.Id);
                Assert.That(source, Is.Not.Null, skill.Id);
                var view = Object.Instantiate(source, effectRoot, false);
                try
                {
                    var rect = (RectTransform)view.transform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    view.gameObject.SetActive(true);
                    Canvas.ForceUpdateCanvases();
                    var native = view.NativeVfx;
                    var score = view.AuthoredSequence;
                    Assert.That(native != null || score != null, Is.True, skill.Id);
                    if (score != null) authored++;
                    if (native != null) fallback++;
                    var systems = score != null
                        ? score.Particles.Concat(score.ImpactParticles).Select(track => track.System)
                            .Where(system => system != null).Distinct().ToArray()
                        : System.Array.Empty<ParticleSystem>();
                    Vector2 from = new Vector2(315, 1040);
                    Vector2 to = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield ? from : new Vector2(805, 1335);
                    view.BeginCast(71, false);
                    score?.ConfigureCasterMotion(Vector2.zero, Vector2.zero, false);
                    int LiveParticles()
                    {
                        int count = native != null ? native.LiveParticles : 0;
                        foreach (var system in systems) count += system.particleCount;
                        return count;
                    }
                    int movePeak = 0;
                    for (int frame = 0; frame < 100; frame++)
                    {
                        view.Sample(from, to, frame / 100f, false, false);
                        movePeak = Mathf.Max(movePeak, LiveParticles());
                    }
                    view.Sample(from, to, .59f, false, false);
                    var cachedLimits = score != null ? NativeField<int[]>(score, "_particleCaps") : null;
                    var cachedRates = score != null ? NativeField<float[]>(score, "_emissionRates") : null;
                    long before = System.GC.GetAllocatedBytesForCurrentThread();
                    long started = System.Diagnostics.Stopwatch.GetTimestamp();
                    for (int frame = 0; frame < 100; frame++) view.Sample(from, to, .54f + frame * .003f, false, false);
                    long ticks = System.Diagnostics.Stopwatch.GetTimestamp() - started;
                    long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;
                    Assert.That(movePeak, Is.LessThanOrEqualTo(192), skill.Id);
                    if (score != null && score.ElementPreset != null)
                    {
                        Assert.That(cachedLimits, Is.Not.Null, skill.Id);
                        Assert.That(cachedRates, Is.Not.Null, skill.Id);
                        Assert.That(NativeField<int[]>(score, "_particleCaps"), Is.SameAs(cachedLimits), skill.Id);
                        Assert.That(NativeField<float[]>(score, "_emissionRates"), Is.SameAs(cachedRates), skill.Id);
                    }
                    if (allocationCounterWorks)
                        Assert.That(allocated, Is.Zero, "Warm sampling must reuse its managed buffers: " + skill.Id);
                    peak = Mathf.Max(peak, movePeak);
                    TestContext.WriteLine("SKILL_SAMPLE " + skill.Id + " peak=" + movePeak +
                        " us=" + (ticks * 1000000d / System.Diagnostics.Stopwatch.Frequency / 100)
                            .ToString("F2", System.Globalization.CultureInfo.InvariantCulture) +
                        " bytes=" + (allocationCounterWorks ? allocated.ToString() : "unavailable"));
                    view.ResetEffect();
                    Assert.That(LiveParticles(), Is.Zero, skill.Id);
                }
                finally { Object.DestroyImmediate(view.gameObject); }
            }
            TestContext.WriteLine($"SKILL_SAMPLE_TOTAL authored={authored} fallback={fallback} peak={peak}");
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
