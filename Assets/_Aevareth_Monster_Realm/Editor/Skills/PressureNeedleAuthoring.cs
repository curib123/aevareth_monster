using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Narrow, explicit authoring of the first cinematic. Never rebuilds a screen.</summary>
    public static class PressureNeedleAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Id = "water-pressure-needle";
        public const string Sheet = Root + "Art/VFX/PressureNeedle/pressure-needle-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        private const string Audio = Root + "Audio/Skills/PressureNeedle/";

        [MenuItem("Tools/Aevareth/Skills/Author Pressure Needle Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Pressure Needle prefab is missing.");
            // The completed prefab is Inspector-owned. A repeated command only validates it.
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".wav") ?? throw new InvalidOperationException("Missing original cue " + name)).ToArray();
            var frames = ImportFrames();
            var material = CreateMaterial();
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(135, 210);
                score.CasterLift = Curve(0, 0, .1f, 125, .6f, 125, .725f, 100, .90f, 44, 1, 0);
                score.CasterLean = Curve(0, 0, .06f, -8, .1f, -3, .6f, -3, .64f, 5, .8f, 1, 1, 0);
                score.CameraZoom = Curve(0, 1, .1f, 1.035f, .6f, 1.075f, .725f, 1.04f, .75f, 1.055f, .9f, 1.02f, 1, 1);
                score.CameraPanX = Curve(0, 0, .1f, 20, .6f, 20, .725f, -22, .82f, -22, 1, 0);
                score.CameraPanY = Curve(0, 0, .1f, -48, .6f, -48, .725f, -12, .82f, -12, 1, 0);
                score.CameraTilt = Curve(0, 0, .1f, -.4f, .6f, -.4f, .725f, .45f, 1, 0);
                score.Sprites = new[]
                {
                    Track(root, "Condensing water", frames.Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        .02f, .605f, new Vector2(285,285), Vector2.zero, 9, true, false,
                        Curve(0,.7f,.65f,1,.9f,1.1f,1,.32f), Curve(0,0,.12f,.85f,.9f,1,1,0)),
                    Track(root, "Pressure needle", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                        .40f, .727f, new Vector2(420,300), Vector2.zero, 12, true, true,
                        Curve(0,.3f,.58f,1,1,1), Curve(0,0,.3f,.9f,1,1)),
                    Track(root, "Precision splash", frames.Skip(8).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        .725f, 1, new Vector2(420,420), Vector2.zero, 9, false, false,
                        Curve(0,.7f,.2f,1,1,1.05f), Curve(0,1,.35f,1,1,0))
                };
                score.Particles = new[]
                {
                    Particles(root, "Suspended spray", material, frames[15], SkillAuthoredSequence.Anchor.Caster, .02f, .61f, 24, 14, 28, true),
                    Particles(root, "Needle slipstream", material, frames[15], SkillAuthoredSequence.Anchor.Projectile, .6f, .725f, 24, 60, 38, false),
                    Particles(root, "Piercing droplets", material, frames[15], SkillAuthoredSequence.Anchor.Target, .725f, 1, 32, 0, 125, false)
                };
                owner.Configure(BattleSkills.Find(Id), owner.Graphic, null, owner.Artwork,
                    clips[0], clips[1], clips[2], 4, clips[3], clips[4]);
                owner.ConfigureSequence(null, .1f, .6f, .725f, .8f, 1, .04f);
                owner.ConfigureAuthoredSequence(score);
                score.ResetEffect();
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null) throw new InvalidOperationException("Could not save Pressure Needle.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void Validate(BattleSkillPresentation owner)
        {
            if (owner.AuthoredSequence == null || owner.AuthoredSequence.Sprites.Length != 3 ||
                owner.AuthoredSequence.Sprites.Any(t => t.Image == null || t.Frames.Any(f => f == null)) ||
                owner.AuthoredSequence.Particles.Any(t => t.System == null) || owner.Cues.Any(c => c == null) || owner.RecoveryCue == null)
                throw new InvalidOperationException("Pressure Needle has incomplete authored bindings.");
            Debug.Log("Pressure Needle: saved sprite/particle/audio tracks validated; gameplay and original icon retained.");
        }

        // Explicit, narrow adjustment after reviewing the first production battle capture.
        // Not called by import, Author reruns, or Play Mode.
        public static void PolishEmission()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var score = root.GetComponent<SkillAuthoredSequence>();
                if (score == null) throw new InvalidOperationException("Author Pressure Needle first.");
                score.EmissionOffset = new Vector2(135, 210);
                score.Sprites[0].Offset = Vector2.zero;
                score.Sprites[0].Size = new Vector2(285,285);
                score.Sprites[0].Scale = Curve(0,.7f,.65f,1,.9f,1.1f,1,.32f);
                score.Sprites[1].Size = new Vector2(420,300);
                score.Sprites[2].Size = new Vector2(420,420);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        private static Sprite[] ImportFrames()
        {
            var importer = AssetImporter.GetAtPath(Sheet) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing Pressure Needle artwork.");
            var found = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
            if (found.Length == 16) return found;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = 1; importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var rects = new SpriteRect[16];
            for (int i = 0; i < 16; i++)
            {
                int x = Mathf.RoundToInt(i % 4 * width / 4f), y = Mathf.RoundToInt((3 - i / 4) * height / 4f);
                rects[i] = new SpriteRect { name = "pressure-" + i.ToString("00"), spriteID = GUID.Generate(),
                    rect = new Rect(x, y, Mathf.RoundToInt((i % 4 + 1) * width / 4f) - x, Mathf.RoundToInt((4 - i / 4) * height / 4f) - y),
                    alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        }

        private static Material CreateMaterial()
        {
            string path = Root + "Art/VFX/PressureNeedle/pressure-water.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) throw new InvalidOperationException("URP particle shader is unavailable.");
            material = new Material(shader) { name = "Pressure Water", renderQueue = 3000 };
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Sheet));
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", 5); material.SetFloat("_DstBlend", 10); material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(material, path); return material;
        }

        private static SkillAuthoredSequence.SpriteTrack Track(GameObject root, string name, Sprite[] frames,
            SkillAuthoredSequence.Anchor anchor, float start, float end, Vector2 size, Vector2 offset,
            float fps, bool loop, bool aim, AnimationCurve scale, AnimationCurve opacity)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var image = child.GetComponent<Image>(); image.raycastTarget = false; image.preserveAspect = true; image.sprite = frames[0];
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.one * .5f;
            image.rectTransform.sizeDelta = size;
            return new SkillAuthoredSequence.SpriteTrack { Image = image, Frames = frames, Anchor = anchor, Start = start, End = end,
                Size = size, Offset = offset, FramesPerSecond = fps, Loop = loop, Aim = aim, Scale = scale, Opacity = opacity };
        }

        private static SkillAuthoredSequence.ParticleTrack Particles(GameObject root, string name, Material material, Sprite sprite,
            SkillAuthoredSequence.Anchor anchor, float start, float end, int budget, float rate, float speed, bool loop)
        {
            var child = new GameObject(name); child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var system = child.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.loop = loop; main.duration = 2.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .65f); main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(14, 32); main.maxParticles = budget;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var emission = system.emission; emission.rateOverTime = rate;
            if (rate == 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)budget) });
            var shape = system.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = loop ? 62 : 4;
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.3f,.8f,1), 1) },
                new[] { new GradientAlphaKey(.7f, 0), new GradientAlphaKey(0, 1) }); color.color = gradient;
            var sheet = system.textureSheetAnimation; sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Sprites; sheet.AddSprite(sprite);
            var renderer = system.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.sortingOrder = 1001; renderer.maxParticleSize = .1f;
            system.useAutoRandomSeed = false; system.randomSeed = (uint)(100 + budget);
            return new SkillAuthoredSequence.ParticleTrack { System = system, Anchor = anchor, Start = start, End = end };
        }

        private static AnimationCurve Curve(params float[] values)
        {
            var keys = new Keyframe[values.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(values[i*2], values[i*2+1], 0, 0);
            return new AnimationCurve(keys);
        }
    }
}
