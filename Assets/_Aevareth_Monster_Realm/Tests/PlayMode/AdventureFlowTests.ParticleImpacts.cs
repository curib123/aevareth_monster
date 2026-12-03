using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator CatalogContactParticlesChangeTheProductionBattleCameraImage()
            => SampleCatalogContactCamera(null);

        [UnityTest]
        public IEnumerator FarSideCatalogContactParticlesChangeTheProductionBattleCameraImage()
            => SampleCatalogContactCamera(null, enemyCaster: true);

#if UNITY_EDITOR
        private static System.Collections.Generic.IEnumerable<string> AuditMapIds() =>
            Directory.GetFiles("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps", "*.asset")
                .Select(Path.GetFileNameWithoutExtension).OrderBy(name => name, StringComparer.Ordinal);

        [UnityTest]
        public IEnumerator CatalogContactCameraAcrossWorlds([ValueSource(nameof(AuditMapIds))] string mapId)
        {
            WorldAuditDirectory();
            yield return SampleCatalogContactCamera(mapId);
        }
#endif

        private IEnumerator SampleCatalogContactCamera(string mapId, bool enemyCaster = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Impact pixel visibility requires a graphics-enabled Unity test run.");
            string[] ids = BattleSkills.All.Select(skill => skill.Id).ToArray();
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
#if UNITY_EDITOR
            if (mapId != null)
            {
                directory = Path.Combine(WorldAuditDirectory(), "matrix", mapId);
                string requested = Environment.GetEnvironmentVariable("AEVARETH_WORLD_SKILL_IDS");
                if (!string.IsNullOrWhiteSpace(requested))
                {
                    var selected = requested.Split(',').Select(name => name.Trim()).Distinct().ToArray();
                    Assert.That(selected.Except(ids), Is.Empty, "Unknown skill in the contact retest.");
                    ids = selected;
                }
            }
#endif
            if (!string.IsNullOrWhiteSpace(directory))
            {
                directory = Path.GetFullPath(mapId == null ? Path.Combine(directory, enemyCaster ? "far-particle-visibility" : "particle-visibility") : directory);
                string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if ((directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Particle visibility captures must remain outside Assets.");
                Directory.CreateDirectory(directory);
            }
            // Sample the saved camera, depth anchors and actors directly. Adventure admission and
            // turn resolution are exercised separately in the live cast tests.
            void DisableTurnController(Scene scene, LoadSceneMode mode)
            {
                if (scene.path == BattlePath)
                    scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single().enabled = false;
            }
            SceneManager.sceneLoaded += DisableTurnController;
            try { yield return LoadScene(BattlePath); }
            finally { SceneManager.sceneLoaded -= DisableTurnController; }
            var player = SceneComponent<BattleCinematicPlayer>();
            var catalog = NativeField<BattleSkillPresentationCatalog>(player, "_catalog");
            var effectRoot = NativeField<RectTransform>(player, "_effectRoot");
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var stage = canvas.GetComponent<BattleStageLayout>();
            var portrait = canvas.GetComponent<PortraitFrame>();
#if UNITY_EDITOR
            const string content = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            var map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>(content + "Maps/" + (mapId ?? "verdant-reach") + ".asset");
            var near = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(content + "Monsters/leafkit.asset");
            var far = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(content + "Monsters/flampio.asset");
            if (mapId != null)
            {
                var local = map.EncounterPool.Where(m => m != null && !m.IsRetired).Distinct().ToArray();
                if (local.Length > 0) far = local[0];
                if (local.Length > 1) near = local[1];
            }
            var screen = CurrentBattleScreen();
            screen.PreparePresentation(map);
            NativeField<GameObject>(screen, "_resultPanel").SetActive(false);
            stage.Configure(map, far, near, 15, 15);
            var nearArt = FindImage("Player Back Art");
            var farArt = FindImage("Enemy Front Art");
            nearArt.sprite = near.GetBackForLevel(15); farArt.sprite = far.GetFrontForLevel(15);
            nearArt.enabled = farArt.enabled = true;
            canvas.GetComponent<BattleEnvironmentMotion>()?.PreviewAt(1.4f);
#else
            Assert.Ignore("The camera fixture loads authored content through the native Editor.");
#endif
            Assert.That(camera, Is.Not.Null); Assert.That(scaler, Is.Not.Null); Assert.That(stage, Is.Not.Null);
            var previousTarget = camera.targetTexture;
            int previousMask = camera.cullingMask;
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
                var caster = FindImage(enemyCaster ? "Enemy Front Art" : "Player Back Art");
                var receiver = FindImage(enemyCaster ? "Player Back Art" : "Enemy Front Art");
                if (mapId != null)
                {
                    // Same-frame actor masks allow reviewers to measure how much visible fur, scales
                    // or skin the contact changes, separately from its bright pixels in the scenery.
                    CaptureBattleParticles(camera, target, pixels);
                    File.WriteAllBytes(Path.Combine(directory, "arena.png"), pixels.EncodeToPNG());
                    foreach (var actor in new[] { caster, receiver })
                    {
                        actor.enabled = false;
                        try
                        {
                            CaptureBattleParticles(camera, target, pixels);
                            string name = actor == caster ? "without-caster.png" : "without-receiver.png";
                            File.WriteAllBytes(Path.Combine(directory, name), pixels.EncodeToPNG());
                        }
                        finally { actor.enabled = true; }
                    }
                }
                int checkedSkills = 0;
                foreach (string id in ids)
                {
                    var skill = BattleSkills.Find(id);
                    var view = UnityEngine.Object.Instantiate(catalog.Find(id), effectRoot, false);
                    try
                    {
                        var rect = (RectTransform)view.transform;
                        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                        rect.offsetMin = rect.offsetMax = Vector2.zero;
                        Canvas.ForceUpdateCanvases();
                        bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
                        Vector2 from = self ? stage.HitPoint(caster) : stage.CastPoint(caster);
                        Vector2 to = self ? from : stage.HitPoint(receiver);
                        view.AuthoredSequence.ConfigureCasterMotion(skill.Kind == SkillKind.Direct ?
                            stage.DirectStrikeDisplacement(caster, receiver) : Vector2.zero,
                            from - caster.rectTransform.anchoredPosition, enemyCaster, stage.VisualTop(caster).y - from.y);
                        view.BeginCast(71, false);
                        view.Sample(from, to, view.ContactTime + .065f / view.Duration, false, false);
                        var score = view.AuthoredSequence;
                        Assert.That(score, Is.Not.Null);
                        // Both images exclude the optional GPU accent: this proves the compatible
                        // Particle System contact remains visible even without VFX Graph support.
                        if (score.ImpactGraph != null) score.ImpactGraph.gameObject.SetActive(false);
                        var renderers = score.ImpactParticles.Select(t => t.System.GetComponent<ParticleSystemRenderer>()).ToArray();
                        Assert.That(renderers.Length, Is.GreaterThanOrEqualTo(4), id);
                        Assert.That(score.ImpactParticles.Sum(t => t.System.particleCount), Is.GreaterThan(0), id);
                        var enabled = renderers.Select(renderer => renderer.enabled).ToArray();
                        Assert.That(enabled.Any(value => value), Is.True, id);
                        foreach (var renderer in renderers) renderer.enabled = false;
                        Color32[] baseline = CaptureBattleParticles(camera, target, pixels);
                        if (!string.IsNullOrWhiteSpace(directory))
                            File.WriteAllBytes(Path.Combine(directory, id + "-without-impact.png"), pixels.EncodeToPNG());
                        for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = enabled[i];
                        Color32[] withParticles = CaptureBattleParticles(camera, target, pixels);
                        if (!string.IsNullOrWhiteSpace(directory))
                            File.WriteAllBytes(Path.Combine(directory, id + "-particle-impact.png"), pixels.EncodeToPNG());
                        int changed = 0;
                        for (int i = 0; i < baseline.Length; i++)
                        {
                            var a = baseline[i]; var b = withParticles[i];
                            if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 6) changed++;
                        }
                        TestContext.WriteLine("PARTICLE_IMPACT_VISIBILITY " + id + " changedPixels=" + changed);
                        Assert.That(changed, Is.GreaterThan(8), id + " impact particles must change the production battle camera image.");
                        if (mapId == null && id == ids[0] && SkillImpactGraph.Supported)
                        {
                            // Isolate the real GPU output in the same production scene.
                            // Capture both comparison frames after the GPU has executed, with
                            // no yielded frame between them, so unrelated UI animation cannot
                            // masquerade as a visible graph.
                            foreach (var renderer in renderers) renderer.enabled = false;
                            var graph = score.ImpactGraph;
                            Assert.That(graph, Is.Not.Null);
                            const int graphLayer = 31;
                            Assert.That(UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)
                                .Any(renderer => renderer.gameObject.layer == graphLayer), Is.False,
                                "The visibility fixture requires an otherwise empty isolated GPU layer.");
                            int originalMask = camera.cullingMask;
                            graph.gameObject.layer = graphLayer;
                            camera.cullingMask = originalMask | (1 << graphLayer);
                            graph.gameObject.SetActive(true);
                            Vector2 local = rect.rect.min + Vector2.Scale(to / new Vector2(1080, 1920), rect.rect.size);
                            graph.Sample(local, .1f, true, false);
                            yield return null;
                            yield return null;
                            var graphRenderer = graph.Effect.GetComponent<Renderer>();
                            var graphSystems = new System.Collections.Generic.List<string>();
                            graph.Effect.GetSpawnSystemNames(graphSystems);
                            TestContext.WriteLine("GPU_GRAPH_RENDER totalTime=" + graph.Effect.GetSpawnSystemInfo(graphSystems[0]).totalTime +
                                " culled=" + graph.Effect.culled + " alive=" + graph.Effect.aliveParticleCount +
                                " bounds=" + graphRenderer.bounds + " worldPosition=" + graph.transform.position +
                                " scale=" + graph.transform.lossyScale);
                            Assert.That(graphRenderer.enabled, Is.True);
                            Color32[] withGpu, withoutGpu;
                            try
                            {
                                // VFX renderer batching settles asynchronously; keep the renderer
                                // enabled and isolate its layer in two same-frame camera requests.
                                withGpu = CaptureBattleParticles(camera, target, pixels);
                                if (!string.IsNullOrWhiteSpace(directory))
                                    File.WriteAllBytes(Path.Combine(directory, id + "-gpu-glints.png"), pixels.EncodeToPNG());
                                camera.cullingMask = originalMask & ~(1 << graphLayer);
                                withoutGpu = CaptureBattleParticles(camera, target, pixels);
                                if (!string.IsNullOrWhiteSpace(directory))
                                    File.WriteAllBytes(Path.Combine(directory, id + "-without-gpu-glints.png"), pixels.EncodeToPNG());
                            }
                            finally { camera.cullingMask = originalMask; }
                            int gpuChanged = 0;
                            for (int i = 0; i < withoutGpu.Length; i++)
                            {
                                var a = withoutGpu[i]; var b = withGpu[i];
                                if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 6) gpuChanged++;
                            }
                            TestContext.WriteLine("GPU_IMPACT_VISIBILITY " + id + " changedPixels=" + gpuChanged);
                            Assert.That(gpuChanged, Is.GreaterThan(8), "The authored VFX Graph must actually change the production battle camera image.");
                        }
                        else if (mapId == null && id == ids[0]) TestContext.WriteLine("GPU_IMPACT_VISIBILITY unavailable: graphics capability fallback is active.");
                        checkedSkills++;
                    }
                    finally { view.ResetEffect(); UnityEngine.Object.DestroyImmediate(view.gameObject); }
                    yield return null;
                }
                Assert.That(checkedSkills, Is.EqualTo(ids.Length));
            }
            finally
            {
                RenderTexture.active = previousActive; camera.targetTexture = previousTarget; camera.aspect = previousAspect;
                camera.cullingMask = previousMask;
                canvas.scaleFactor = previousScale; scaler.enabled = scalerEnabled;
                portrait?.ApplyLayout(); stage.ApplyResponsiveLayout(); Canvas.ForceUpdateCanvases();
                UnityEngine.Object.Destroy(pixels); target.Release(); UnityEngine.Object.Destroy(target);
            }
        }
    }
}
