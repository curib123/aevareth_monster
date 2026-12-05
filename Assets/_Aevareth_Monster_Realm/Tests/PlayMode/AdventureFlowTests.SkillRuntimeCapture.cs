using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        [UnityTest]
        public IEnumerator RepresentativeLiveSkillCastsRenderAndRestoreTheirBattlePoses()
            => CaptureLiveSkillCasts(new[] { "electric-lightning-dash", "fire-ember-shot", "ice-rime-guard", "water-aqua-wall", "psychic-reality-break" });

        [UnityTest]
        public IEnumerator GrassPlaytestSkillsRenderAndRestoreTheirBattlePoses()
            => CaptureLiveSkillCasts(new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-seed-lance" });

        [UnityTest]
        public IEnumerator SevenPolishedPlayerSkillsRenderWithEvolvedMonstersAndRestoreTheirBattlePoses()
            => CaptureLiveSkillCasts(new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-thornspire-barrage", "grass-root-aegis",
                "grass-thornbind", "grass-seed-lance", "water-pressure-needle" }, true, bothSides: true, captureSide: 0);

        [UnityTest]
        public IEnumerator SevenPolishedEnemySkillsRenderWithEvolvedMonstersAndRestoreTheirBattlePoses()
            => CaptureLiveSkillCasts(new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-thornspire-barrage", "grass-root-aegis",
                "grass-thornbind", "grass-seed-lance", "water-pressure-needle" }, true, bothSides: true, captureSide: 1);

        [UnityTest]
        public IEnumerator EvolvedGrassMonstersGrowInBattleAndTheirSkillsStayFramed()
            => CaptureLiveSkillCasts(new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-seed-lance" }, true);

        /// <summary>Moonclaw Rend in a live Dark battle from both sides: its four phases render, the waiting monster stays put before the hit, and every pose is restored.</summary>
        [UnityTest]
        public IEnumerator MoonclawRendLiveCastsRenderAndRestoreTheirBattlePosesFromBothSides()
            => CaptureLiveSkillCasts(new[] { "dark-moonclaw-rend" }, false, MapElement.Dark, true);

        [UnityTest] public IEnumerator SizedBattleCastsGrass() => CaptureRealmSizing(MapElement.Grass);
        [UnityTest] public IEnumerator SizedBattleCastsWater() => CaptureRealmSizing(MapElement.Water);
        [UnityTest] public IEnumerator SizedBattleCastsFire() => CaptureRealmSizing(MapElement.Fire);
        [UnityTest] public IEnumerator SizedBattleCastsAir() => CaptureRealmSizing(MapElement.Air);
        [UnityTest] public IEnumerator SizedBattleCastsElectric() => CaptureRealmSizing(MapElement.Electric);
        [UnityTest] public IEnumerator SizedBattleCastsIce() => CaptureRealmSizing(MapElement.Ice);
        [UnityTest] public IEnumerator SizedBattleCastsLight() => CaptureRealmSizing(MapElement.Light);
        [UnityTest] public IEnumerator SizedBattleCastsDark() => CaptureRealmSizing(MapElement.Dark);
        [UnityTest] public IEnumerator SizedBattleCastsPoison() => CaptureRealmSizing(MapElement.Poison);
        [UnityTest] public IEnumerator SizedBattleCastsPsychic() => CaptureRealmSizing(MapElement.Psychic);

        private IEnumerator CaptureRealmSizing(MapElement element)
        {
            var skills = new[] { SkillRole.Ranged, SkillRole.Direct }
                .Select(role => BattleSkills.All.First(skill => skill.Element == element && skill.Role == role).Id).ToArray();
            return CaptureLiveSkillCasts(skills, true, element, true);
        }

        [UnityTest]
        public IEnumerator ElementalReleasesAndContactsRenderThroughTheLiveCinematicPlayer()
            => CaptureLiveSkillCasts(new[] { "grass-leafsplit-volley", "ice-glacier-needle", "dark-moonclaw-rend",
                "fire-cinderstorm-nova", "water-mirrorpool-shield", "terra-mesa-overturn" }, sampleMotion: true);

        private IEnumerator CaptureLiveSkillCasts(string[] skillIds, bool captureEvolution = false,
            MapElement element = MapElement.Grass, bool bothSides = false, int? captureSide = null, float stillTolerance = .001f,
            bool sampleMotion = false)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory) || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("Set AEVARETH_SKILL_RUNTIME_CAPTURE_DIR and run with graphics to capture live casts.");
            directory = Path.GetFullPath(directory);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((directory.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Runtime capture evidence must be outside Assets.");
            if (bothSides) directory = Path.Combine(directory, element.ToString());
            Directory.CreateDirectory(directory);
            if (sampleMotion) yield return OpenAuthoredSkillBattle("leafkit", "grass-leaf-dart", 15);
            else if (captureEvolution && element == MapElement.Grass) yield return OpenAuthoredSkillBattle("leafkit", skillIds[0], 100, additionalSkills: skillIds.Skip(1).ToArray());
            else yield return OpenWildBattle(element);
            var player = SceneComponent<BattleCinematicPlayer>();
            var catalog = NativeField<BattleSkillPresentationCatalog>(player, "_catalog");
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var stage = canvas.GetComponent<BattleStageLayout>();
            var portrait = canvas.GetComponent<PortraitFrame>();
            Assert.That(camera, Is.Not.Null); Assert.That(scaler, Is.Not.Null); Assert.That(stage, Is.Not.Null);
            var originalTarget = camera.targetTexture; var originalActive = RenderTexture.active;
            float originalAspect = camera.aspect, originalScale = canvas.scaleFactor;
            bool originalScaler = scaler.enabled, originalMute = player.Muted, originalMotion = player.ReducedMotion;
            var target = new RenderTexture(360, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(360, 640, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target; camera.aspect = 360f / 640f; scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(360f / scaler.referenceResolution.x * 640f / scaler.referenceResolution.y);
                player.Muted = true; player.ReducedMotion = false;
                yield return null;
                Canvas.ForceUpdateCanvases(); portrait?.ApplyLayout(); stage.ApplyResponsiveLayout(); Canvas.ForceUpdateCanvases();
                var caster = FindImage("Player Back Art"); var receiver = FindImage("Enemy Front Art");
                if (captureEvolution)
                {
#if UNITY_EDITOR
                    // The battle scene has no Atlas view. Resolve its map from the canonical assets.
                    var map = UnityEditor.AssetDatabase.FindAssets("t:MapDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                        .Select(guid => UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)))
                        .Single(item => item.Element == element);
                    var monster = map.EncounterPool.First(item => !item.IsRetired);
                    float previous = 0f;
                    for (int form = 1; form <= MonsterGrowth.MaxEvolutionStage; form++)
                    {
                        int level = Enumerable.Range(1, 100).First(value => monster.GetEvolutionStage(value) == form);
                        stage.Configure(map, monster, monster, level, level);
                        Canvas.ForceUpdateCanvases();
                        float size = Mathf.Max(caster.rectTransform.rect.width * CommerceUiTheme.Load().VisibleBounds(caster.sprite).width,
                            caster.rectTransform.rect.height * CommerceUiTheme.Load().VisibleBounds(caster.sprite).height) * caster.transform.parent.lossyScale.x;
                        Assert.That(size, Is.GreaterThan(previous)); previous = size;
                        AssertLiveSizingBounds(camera, caster); AssertLiveSizingBounds(camera, receiver);
                        CaptureBattleParticles(camera, target, image);
                        File.WriteAllBytes(Path.Combine(directory, "evolution-stage-" + form + ".png"), image.EncodeToPNG());
                    }
#endif
                }
                // These are real production cinematics in a live encounter. Form substitution
                // above exercises presentation only; battle rules and encounter levels stay intact.
                for (int side = captureSide ?? 0; side < (captureSide.HasValue ? captureSide.Value + 1 : bothSides ? 2 : 1); side++)
                foreach (string id in skillIds)
                {
                    var skill = BattleSkills.Find(id); var prefab = catalog.Find(id);
                    Assert.That(skill, Is.Not.Null); Assert.That(prefab, Is.Not.Null);
                    var source = side == 0 ? caster : receiver;
                    var destination = side == 0 ? receiver : caster;
                    Vector3 casterHome = caster.rectTransform.localPosition, receiverHome = receiver.rectTransform.localPosition;
                    Vector3 destinationWorldHome = destination.rectTransform.position;
                    bool selfCast = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
                    // Inspect the developed contact artwork, after the exact hit marker.
                    // Transaction timing is asserted by the dedicated battle-flow tests.
                    float impactSample = Mathf.Min(prefab.ContactTime + .06f / prefab.Duration,
                        Mathf.Lerp(prefab.ContactTime, prefab.RecoveryTime, .5f));
                    bool critical = !sampleMotion || id == "fire-cinderstorm-nova";
                    var cast = player.PlaySkill(skill, source, destination, stage, side == 1,
                        skill.DealsDamage ? 20 : 0, critical);
                    bool[] captured = new bool[4];
                    var capturedSamples = sampleMotion ? new List<string>() : null;
                    int lastSample = -1;
                    string motionDirectory = Path.Combine(directory, "motion", id);
                    if (sampleMotion) Directory.CreateDirectory(motionDirectory);
                    string[] phases = { "anticipation", "release", "impact", "recovery" };
                    try
                    {
                        while (cast.MoveNext())
                        {
                            if (!player.HasImpacted || selfCast)
                                Assert.That(Vector3.Distance(destination.rectTransform.position, destinationWorldHome), Is.LessThan(stillTolerance),
                                    id + " must not move the waiting monster before a hit (side " + side + ").");
                            if (stillTolerance < 10f) { AssertLiveSizingBounds(camera, caster); AssertLiveSizingBounds(camera, receiver); }
                            float time = player.NormalizedTime;
                            int sample = Mathf.FloorToInt(time * prefab.Duration * 16);
                            if (sampleMotion && sample > lastSample)
                            {
                                CaptureBattleParticles(camera, target, image);
                                string frame = sample.ToString("D3") + ".png";
                                File.WriteAllBytes(Path.Combine(motionDirectory, frame), image.EncodeToPNG());
                                capturedSamples.Add(frame);
                                lastSample = sample;
                            }
                            bool[] ready = { time >= .12f, time >= prefab.ReleaseTime + .03f,
                                player.HasImpacted && time >= impactSample, time >= prefab.RecoveryTime };
                            for (int i = 0; i < ready.Length; i++)
                            {
                                if (captured[i] || !ready[i]) continue;
                                CaptureBattleParticles(camera, target, image);
                                File.WriteAllBytes(Path.Combine(directory, id + (bothSides ? "-side-" + side : "") + "-" + phases[i] + ".png"), image.EncodeToPNG());
                                captured[i] = true;
                            }
                            yield return cast.Current;
                        }
                        Assert.That(Array.TrueForAll(captured, value => value), Is.True, id + " must render every live cast phase.");
                        Assert.That(caster.rectTransform.localPosition, Is.EqualTo(casterHome), id + " caster recovery");
                        Assert.That(receiver.rectTransform.localPosition, Is.EqualTo(receiverHome), id + " target recovery");
                        if (sampleMotion)
                            File.WriteAllLines(Path.Combine(motionDirectory, "frames.txt"), capturedSamples);
                        TestContext.WriteLine("LIVE_SKILL_CAPTURE " + id + " four runtime phases");
                    }
                    finally { (cast as IDisposable)?.Dispose(); player.ResetPresentation(); }
                }
            }
            finally
            {
                RenderTexture.active = originalActive; camera.targetTexture = originalTarget; camera.aspect = originalAspect;
                canvas.scaleFactor = originalScale; scaler.enabled = originalScaler;
                player.Muted = originalMute; player.ReducedMotion = originalMotion;
                portrait?.ApplyLayout(); stage.ApplyResponsiveLayout(); Canvas.ForceUpdateCanvases();
                UnityEngine.Object.Destroy(image); target.Release(); UnityEngine.Object.Destroy(target);
            }
        }

        private static void AssertLiveSizingBounds(Camera camera, Image art)
        {
            var policy = MonsterStageSizing.Load();
            Rect visible = policy.VisibleBounds(art.sprite, CommerceUiTheme.Load().VisibleBounds(art.sprite));
            RectTransform rect = art.rectTransform;
            foreach (Vector2 point in new[] { visible.min, visible.max,
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMin) })
            {
                Vector3 viewport = camera.WorldToViewportPoint(rect.TransformPoint(Vector2.Scale(point - rect.pivot, rect.rect.size)));
                Assert.That(viewport.x, Is.InRange(-.001f, 1.001f), art.name + " horizontal cast bounds");
                Assert.That(viewport.y, Is.InRange(-.001f, 1.001f), art.name + " vertical cast bounds");
            }
        }
    }
}
