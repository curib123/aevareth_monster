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
    // Explicit Editor-only asset construction shared by distinct authored skill scores.
    internal static class CinematicAssetAuthoring
    {
        internal static Sprite[] ImportFrames(string sheet, string prefix)
        {
            var importer = AssetImporter.GetAtPath(sheet) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing cinematic artwork.");
            var found = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
            importer.GetSourceTextureWidthAndHeight(out int width, out int height);
            if (AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(sheet)).Contains(SkillImpactFramesAuthoring.SparseAtlasLabel))
            {
                // Source-row indices are shared with status loops, release poses and offline art briefs.
                // Keep their original slots when a discarded contact cell no longer has a Sprite subasset.
                var slots = new Sprite[16];
                foreach (var sprite in found)
                {
                    int slot = SkillImpactFramesAuthoring.CellIndex(sprite.name);
                    if (Mathf.Abs(sprite.rect.width - width / 4f) >= 1 || Mathf.Abs(sprite.rect.height - height / 4f) >= 1)
                        throw new InvalidOperationException("Unexpected geometry for retained atlas cell " + sprite.name);
                    if (slots[slot] != null) throw new InvalidOperationException("Duplicate atlas slot: " + sprite.name);
                    slots[slot] = sprite;
                }
                return slots;
            }
            // Reimport a 2048 HD atlas with enlarged 512px cells without
            // invalidating sprite GUIDs referenced by saved skill prefabs.
            if (found.Length == 16 && found.All(sprite =>
                Mathf.Abs(sprite.rect.width - width / 4f) < 1f &&
                Mathf.Abs(sprite.rect.height - height / 4f) < 1f)) return found;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = 1; importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None; importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var savedRects = provider.GetSpriteRects().OrderBy(rect => rect.name, StringComparer.Ordinal).ToArray();
            var rects = new SpriteRect[16];
            for (int i = 0; i < 16; i++)
            {
                int x = Mathf.RoundToInt(i % 4 * width / 4f), y = Mathf.RoundToInt((3 - i / 4) * height / 4f);
                rects[i] = new SpriteRect { name = prefix + "-" + i.ToString("00"),
                    spriteID = savedRects.FirstOrDefault(r => r.name == prefix + "-" + i.ToString("00"))?.spriteID ?? GUID.Generate(),
                    rect = new Rect(x, y, Mathf.RoundToInt((i % 4 + 1) * width / 4f) - x, Mathf.RoundToInt((4 - i / 4) * height / 4f) - y),
                    alignment = SpriteAlignment.Center, pivot = Vector2.one * .5f };
            }
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply(); importer.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        }

        internal static Material CreateMaterial(string path, string sheet, string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) throw new InvalidOperationException("URP particle shader is unavailable.");
            material = new Material(shader) { name = name, renderQueue = 3000 };
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(sheet));
            material.SetFloat("_Surface", 1); material.SetFloat("_Blend", 0);
            material.SetFloat("_SrcBlend", 5); material.SetFloat("_DstBlend", 10); material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            AssetDatabase.CreateAsset(material, path); return material;
        }

        internal static SkillAuthoredSequence.SpriteTrack Track(GameObject root, string name, Sprite[] frames,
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

        internal static SkillAuthoredSequence.ParticleTrack Particles(GameObject root, string name, Material material, Sprite sprite,
            SkillAuthoredSequence.Anchor anchor, float start, float end, int budget, float rate, float speed, bool loop, Color? endColor = null)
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
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(endColor ?? new Color(.3f,.8f,1), 1) },
                new[] { new GradientAlphaKey(.7f, 0), new GradientAlphaKey(0, 1) }); color.color = gradient;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            if (sprite == null)
            {
                renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Aevareth_Monster_Realm/Art/VFX/skill-impact-soft.mat");
            }
            else
            {
                var sheet = system.textureSheetAnimation; sheet.enabled = true; sheet.mode = ParticleSystemAnimationMode.Sprites;
                sheet.AddSprite(sprite);
                renderer.sharedMaterial = material;
            }
            renderer.sortingOrder = 1001; renderer.maxParticleSize = .1f;
            system.useAutoRandomSeed = false; system.randomSeed = (uint)(100 + budget);
            return new SkillAuthoredSequence.ParticleTrack { System = system, Anchor = anchor, Start = start, End = end };
        }

        internal static AnimationCurve Curve(params float[] values)
        {
            var keys = new Keyframe[values.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(values[i*2], values[i*2+1], 0, 0);
            return new AnimationCurve(keys);
        }
    }
}
