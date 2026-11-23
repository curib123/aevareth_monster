using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static class CinematicVfxFoundationAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/Art/VFX/Cinematic/";
        public static readonly string[] Masks = { "Circle", "Streak", "Noise", "Ring", "Slash", "Spark", "Cloud", "Sigil" };

        [MenuItem("Tools/Aevareth/Skills/Author Cinematic Foundation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed scoped batch Editor.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Directory.CreateDirectory(Root + "Materials");
            Directory.CreateDirectory(Root + "Presets");
            Directory.CreateDirectory(Root + "Quality");
            Directory.CreateDirectory(Root + "Shaders");
            AssetDatabase.Refresh();
            foreach (string mask in Masks) ImportMask(mask);
            string graphPath = Root + "Shaders/CinematicParticle.shadergraph";
            if (!File.Exists(graphPath))
            {
                var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(p => p.name == "com.unity.shadergraph");
                File.Copy(Path.Combine(package.resolvedPath, "GraphTemplates/Cross Pipeline/0_Particle Unlit.shadergraph"), graphPath);
                AssetDatabase.ImportAsset(graphPath, ImportAssetOptions.ForceSynchronousImport);
            }
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(graphPath);
            if (shader == null) throw new InvalidOperationException("The URP Particle Shader Graph did not import.");
            var formations = (ElementalFormation[])Enum.GetValues(typeof(ElementalFormation));
            for (int i = 0; i < Elements.All.Count; i++)
            {
                var element = Elements.All[i];
                var preset = Asset<ElementalVfxPreset>(Root + "Presets/" + element + ".asset");
                preset.Element = element;
                // Canonical order is inspected by name below, so vocabulary survives enum reordering.
                string key = element == MapElement.Grass ? "grass" : Elements.AssetKey(element);
                int design = key == "grass" ? 0 : key == "water" ? 1 : key == "fire" ? 2 : key == "ice" ? 3 :
                    key == "air" ? 4 : key == "electric" ? 5 : key == "psychic" ? 6 : key == "poison" ? 7 : key == "dark" ? 8 : key == "light" ? 9 : key == "terra" ? 10 : key == "dragonic" ? 11 : key == "mythic" ? 12 : key == "metal" ? 13 : key == "crystal" ? 14 : key == "wood" ? 15 : key == "glass" ? 16 : key == "hybrid" ? 17 : key == "tech" ? 18 : throw new InvalidOperationException("Unknown elemental VFX design: " + key);
                preset.Formation = design == 10 ? ElementalFormation.Eruption : design == 11 ? ElementalFormation.Crystal : design == 12 ? ElementalFormation.Orbit :
                    design >= 13 ? new[] { ElementalFormation.Eruption, ElementalFormation.Crystal, ElementalFormation.Petals, ElementalFormation.Radiance, ElementalFormation.Orbit, ElementalFormation.Fork }[design - 13] : formations[design];
                Color[] colors = { new Color(.38f,.94f,.47f), new Color(.18f,.76f,1), new Color(1,.34f,.1f), new Color(.82f,.62f,.37f),
                    new Color(.62f,1,.86f), new Color(1,.86f,.18f), new Color(.76f,.4f,1), new Color(.7f,.95f,.19f), new Color(.42f,.25f,.68f), new Color(1,.94f,.65f), new Color(.76f,.53f,.27f), new Color(.24f,.67f,.49f), new Color(.92f,.69f,.78f),
                    new Color(.66f,.71f,.78f), new Color(.40f,.50f,.98f), new Color(.60f,.33f,.22f), new Color(.22f,.76f,.70f), new Color(.90f,.28f,.42f), new Color(.78f,.30f,1f) };
                preset.Primary = colors[design]; preset.Secondary = design == 10 ? new Color(.94f,.88f,.69f) : design == 11 ? new Color(.73f,.38f,.25f) : design == 12 ? new Color(.36f,.80f,.76f) :
                    design >= 13 ? new[] { new Color(.80f,.58f,.32f), new Color(.86f,.94f,1f), new Color(.93f,.74f,.42f), new Color(.86f,.98f,.96f), new Color(1f,.80f,.35f), new Color(.80f,.70f,1f) }[design - 13] : Color.Lerp(colors[design], Color.white, .65f);
                string[] delivery = { "Slash", "Circle", "Streak", "Spark", "Ring", "Streak", "Sigil", "Cloud", "Cloud", "Spark", "Spark", "Slash", "Sigil", "Slash", "Streak", "Slash", "Circle", "Ring", "Spark" };
                string[] impacts = { "Slash", "Ring", "Cloud", "Spark", "Streak", "Spark", "Sigil", "Cloud", "Ring", "Spark", "Noise", "Slash", "Sigil", "Ring", "Spark", "Noise", "Circle", "Ring", "Spark" };
                preset.ChargeMask = Sprite(design == 6 || design == 9 || design == 12 ? "Sigil" : "Ring");
                preset.DeliveryMask = Sprite(delivery[design]); preset.ImpactMask = Sprite(impacts[design]);
                preset.AftermathMask = Sprite(design == 0 ? "Slash" : design == 3 ? "Spark" : "Cloud");
                preset.ParticleMaterial = CinematicAssetAuthoring.CreateMaterial(Root + "Materials/" + element + ".mat",
                    Root + "Textures/" + impacts[design] + ".png", element + " Cinematic Particles");
                preset.ParticleMaterial.shader = shader;
                preset.ParticleMaterial.SetTexture("_Base_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Textures/" + impacts[design] + ".png"));
                EditorUtility.SetDirty(preset.ParticleMaterial);
                preset.Spin = new[] { 140f, -90, 45, 20, 290, -30, 100, -55, -120, 65, 15, -45, 80, 30, -60, 20, 10, 120, 200 }[design];
                preset.Arc = new[] { 25f, 115, 45, 65, 80, -35, 0, 60, -70, 0, 18, 55, 25, 10, 30, 35, 0, 90, -20 }[design];
                preset.FanAngle = new[] { 70f, 150, 30, 100, 320, 12, 360, 240, 180, 360, 65, 110, 240, 50, 200, 90, 160, 180, 120 }[design];
                preset.Speed = new[] { 110f, 70, 130, 90, 150, 240, 35, 25, 55, 180, 65, 105, 40, 140, 120, 80, 60, 100, 200 }[design];
                preset.Gravity = new[] { .12f, .25f, -.1f, .5f, 0, 0, 0, -.06f, -.03f, 0, .8f, .15f, -.02f, .35f, -.05f, .3f, 0, 0, 0 }[design];
                preset.Stretch = design == 0 ? new Vector2(.35f, 1.4f) : design == 5 ? new Vector2(.12f, 2.4f) : Vector2.one;
                EditorUtility.SetDirty(preset);
            }
            for (int i = 0; i < 3; i++)
            {
                var quality = Asset<SkillVfxQualityProfile>(Root + "Quality/" + new[] { "Low", "Medium", "High" }[i] + ".asset");
                quality.ParticleCap = new[] { 24, 48, 80 }[i]; quality.EmissionScale = new[] { .35f, .65f, 1 }[i];
                quality.TrailPoints = new[] { 8, 16, 24 }[i]; quality.AllowGpuGraph = i == 2;
                quality.DecorativeLayers = new[] { 2, 4, 6 }[i]; EditorUtility.SetDirty(quality);
            }
            foreach (string path in Directory.GetFiles("Assets/_Aevareth_Monster_Realm/Audio/Skills/Cinematic", "*.wav"))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path.Replace('\\','/'));
                importer.forceToMono = true;
                var settings = importer.defaultSampleSettings; settings.loadType = AudioClipLoadType.DecompressOnLoad; settings.preloadAudioData = true;
                settings.compressionFormat = AudioCompressionFormat.ADPCM; settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride = 24000; importer.defaultSampleSettings = settings; importer.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            Debug.Log("CINEMATIC_FOUNDATION_AUTHORED: 8 masks, 19 elemental presets, 3 Android tiers, 10 retained Grass/Water phase cues.");
        }

        private static void ImportMask(string name)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + "Textures/" + name + ".png");
            if (importer == null) throw new InvalidOperationException("Run tools/vfx/generate_cinematic_sources.py first.");
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 1; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.isReadable = false; importer.wrapMode = name == "Noise" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear; importer.maxTextureSize = 512;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true,
                maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 70 });
            importer.SaveAndReimport();
        }
        internal static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Textures/" + name + ".png");
        internal static T Asset<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset, path); return asset;
        }
    }
}
