using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillImpactSurfaceRenderingTests
    {
        [TestCase(SkillImpactSurfaces.MarkGraph, UnityEditor.Rendering.ShaderCompilerPlatform.GLES3x, "Unlit")]
        [TestCase(SkillImpactSurfaces.MarkGraph, UnityEditor.Rendering.ShaderCompilerPlatform.Vulkan, "Unlit")]
        [TestCase(SkillImpactSurfaces.VaporGraph, UnityEditor.Rendering.ShaderCompilerPlatform.GLES3x, "Unlit")]
        [TestCase(SkillImpactSurfaces.VaporGraph, UnityEditor.Rendering.ShaderCompilerPlatform.Vulkan, "Unlit")]
        [TestCase(MonsterEnergyAuthoring.GraphPath, UnityEditor.Rendering.ShaderCompilerPlatform.GLES3x, "Sprite Unlit")]
        [TestCase(MonsterEnergyAuthoring.GraphPath, UnityEditor.Rendering.ShaderCompilerPlatform.Vulkan, "Sprite Unlit")]
        public void ContactSurfaceCompilesForAndroid(string graph, UnityEditor.Rendering.ShaderCompilerPlatform platform, string passName)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(graph);
            var subshader = ShaderUtil.GetShaderData(shader).GetSerializedSubshader(0);
            var passes = Enumerable.Range(0, subshader.PassCount).Select(subshader.GetPass)
                .Where(p => string.Equals(p.Name, passName, StringComparison.OrdinalIgnoreCase)).ToArray();
            Assert.That(passes, Is.Not.Empty, graph);
            // Unity's compiler packs both GPU stages into its Vertex program on GLES3x and Vulkan.
            // A separate Fragment request succeeds with an empty payload on both backends.
            foreach (var pass in passes)
            {
                Assert.That(pass.HasShaderStage(UnityEditor.Rendering.ShaderType.Vertex), Is.True, graph);
                var result = pass.CompileVariant(UnityEditor.Rendering.ShaderType.Vertex, Array.Empty<string>(), platform, BuildTarget.Android);
                Assert.That(result.Success, Is.True, graph + " " + platform + " " +
                    string.Join("\n", result.Messages.Select(m => m.message)));
                Assert.That(result.ShaderData, Is.Not.Empty, graph + " generated no combined Android program for " + platform);
                TestContext.WriteLine($"{platform} / {pass.Name}: {result.ShaderData.Length} compiled bytes");
            }
        }

        [TestCase(MapElement.Grass, "Leaf")]
        [TestCase(MapElement.Water, "Droplet")]
        [TestCase(MapElement.Fire, "Flame")]
        [TestCase(MapElement.Air, "Slipstream")]
        [TestCase(MapElement.Electric, "Fork")]
        [TestCase(MapElement.Ice, "Facet")]
        [TestCase(MapElement.Light, "Star")]
        [TestCase(MapElement.Dark, "Quill")]
        [TestCase(MapElement.Poison, "Spore")]
        [TestCase(MapElement.Psychic, "Orbit")]
        [TestCase(MapElement.Land, "Stone")]
        [TestCase(MapElement.Dragonic, "Scale")]
        [TestCase(MapElement.Mythic, "Weave")]
        [TestCase(MapElement.Grass, "Dust")]
        [TestCase(MapElement.Water, "Mist")]
        [TestCase(MapElement.Fire, "Cinder")]
        [TestCase(MapElement.Dark, "Veil")]
        [TestCase(MapElement.Water, "Wave")]
        [TestCase(MapElement.Water, "Guard")]
        [TestCase(MapElement.Water, "Glint")]
        [TestCase(MapElement.Water, "Pierce")]
        [TestCase(MapElement.Air, "Rake")]
        [TestCase(MapElement.Land, "Fracture")]
        [TestCase(MapElement.Psychic, "Gather")]
        public void SavedSurfaceRendersItsTintAndSilhouetteOnANativeParticle(MapElement element, string name)
        {
            const int size = 96;
            var layer = name switch
            {
                "Dust" or "Mist" or "Cinder" or "Veil" => SkillImpactSurfaces.Layer.Vapor,
                "Wave" => SkillImpactSurfaces.Layer.Wave,
                "Guard" => SkillImpactSurfaces.Layer.Guard,
                "Glint" => SkillImpactSurfaces.Layer.Glint,
                "Pierce" => SkillImpactSurfaces.Layer.Pierce,
                "Rake" => SkillImpactSurfaces.Layer.Rake,
                "Fracture" => SkillImpactSurfaces.Layer.Fracture,
                "Gather" => SkillImpactSurfaces.Layer.Gather,
                _ => SkillImpactSurfaces.Layer.Fragment
            };
            var saved = AssetDatabase.LoadAssetAtPath<Material>(
                CinematicVfxFoundationAuthoring.Root + "Materials/Contacts/" + name + ".mat");
            Assert.That(saved, Is.Not.Null, "Missing explicitly authored surface " + name);
            var graph = layer == SkillImpactSurfaces.Layer.Vapor ? SkillImpactSurfaces.VaporGraph : SkillImpactSurfaces.MarkGraph;
            Assert.That(AssetDatabase.GetAssetPath(saved.shader), Is.EqualTo(graph));
            Assert.That(ShaderUtil.ShaderHasError(saved.shader), Is.False, name);
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(GraphicsDeviceType.Null));
            // The batch test runner owns an untitled scene. Isolate this camera spatially
            // within it and destroy its unsaved objects after reading the pixels.
            var fixture = new GameObject("Contact optics fixture") { hideFlags = HideFlags.DontSave };
            var target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
            var reader = new Texture2D(size, size, TextureFormat.RGB24, false);
            var prior = RenderTexture.active;
            try
            {
                var cameraObject = new GameObject("Contact optics", typeof(Camera));
                cameraObject.transform.SetParent(fixture.transform);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true; camera.orthographicSize = 1;
                camera.transform.position = new Vector3(5000, 5000, -4);
                camera.aspect = 1; camera.cullingMask = 1 << 5; camera.allowHDR = false;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.targetTexture = target;
                var effect = new GameObject("Contact pigment", typeof(ParticleSystem));
                effect.transform.SetParent(fixture.transform);
                effect.layer = 5;
                effect.transform.position = new Vector3(5000, 5000, 0);
                var system = effect.GetComponent<ParticleSystem>();
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = system.main; main.playOnAwake = false; main.loop = false; main.startSpeed = 0;
                main.duration = 1; main.startLifetime = 1; main.startSize = 1.85f;
                main.startColor = new Color(.18f, .56f, .92f);
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                system.useAutoRandomSeed = false; system.randomSeed = 72;
                var emission = system.emission; emission.enabled = true;
                emission.rateOverTime = 0;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)1) });
                var shape = system.shape; shape.enabled = false;
                SkillImpactSurfaces.Bind(system, element, layer);
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                Assert.That(renderer.sharedMaterial, Is.SameAs(saved));
                renderer.maxParticleSize = 1;
                Color32[] Draw(float age)
                {
                    system.Simulate(age, false, true, false);
                    Assert.That(system.particleCount, Is.EqualTo(1), name + " should contribute one billboard.");
                    camera.Render();
                    RenderTexture.active = target;
                    reader.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                    reader.Apply();
                    return reader.GetPixels32();
                }

                var pixels = Draw(.12f);
                int drawn = pixels.Count(p => p.b > 12);
                if (drawn == 0)
                {
                    renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Aevareth_Monster_Realm/Art/VFX/skill-impact-soft.mat");
                    int reference = Draw(.12f).Count(p => p.b > 12);
                    var geometry = new Mesh();
                    try
                    {
                        renderer.BakeMesh(geometry, camera);
                        var uv = new System.Collections.Generic.List<Vector4>();
                        geometry.GetUVs(0, uv);
                        Assert.Fail($"{name} rendered zero pixels. Reference material rendered {reference}. Renderer bounds {renderer.bounds}. " +
                            $"Baked vertex count {geometry.vertexCount}, first UV {uv.FirstOrDefault()}, color {geometry.colors32.FirstOrDefault()}. " +
                            $"Shader {saved.shader.name}, supported={saved.shader.isSupported}, pipeline={GraphicsSettings.currentRenderPipeline}.");
                    }
                    finally { Object.DestroyImmediate(geometry); }
                }
                Assert.That(drawn, Is.InRange(22, size * size / 2), name + " needs a visible silhouette with transparent surrounding space.");
                Assert.That(pixels.Count(p => p.r > p.b + 8), Is.Zero, name + " must respect particle tint.");
                Assert.That(pixels[0].b + pixels[size - 1].b + pixels[size * size - 1].b, Is.LessThan(6), name);
                string captures = Environment.GetEnvironmentVariable("AEVARETH_SKILL_SURFACE_CAPTURES");
                if (!string.IsNullOrEmpty(captures))
                {
                    Directory.CreateDirectory(captures);
                    File.WriteAllBytes(Path.Combine(captures, name + ".png"), reader.EncodeToPNG());
                }
                if (layer is SkillImpactSurfaces.Layer.Vapor or SkillImpactSurfaces.Layer.Wave
                    or SkillImpactSurfaces.Layer.Gather or SkillImpactSurfaces.Layer.Pierce)
                {
                    var later = Draw(.60f);
                    int evolving = pixels.Zip(later, (a, b) => Mathf.Abs(a.b - b.b)).Count(d => d > 7);
                    Assert.That(evolving, Is.GreaterThan(30), name + " contour must evolve with particle age.");
                }
                camera.targetTexture = null;
            }
            finally
            {
                Object.DestroyImmediate(fixture);
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(target);
                Object.DestroyImmediate(reader);
            }
        }
    }
}
