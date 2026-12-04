using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Authors the depth layers and supplied water artwork on Restoring Current.</summary>
    public static class WaterBuffAuthoring
    {
        private const string Id = "water-restoring-current";
        private const string ArtworkPath = "Assets/_Aevareth_Monster_Realm/Art/VFX/RestoringCurrent/cyan-water-buff-whirlwind.png";
        private const string RibbonPath = "Assets/_Aevareth_Monster_Realm/Art/VFX/RestoringCurrent/restoring-current-ribbon.png";

        [MenuItem("Tools/Aevareth/Skills/Author Restoring Current")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author Restoring Current in a closed batch Editor with scoped test storage.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var artwork = ImportActivationSprite().texture;
            var ribbon = ImportArtwork(RibbonPath, TextureImporterAlphaSource.None, TextureWrapMode.Mirror, 512);
            string path = SkillPresentationPolishAuthoring.PrefabPath(Id);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var status = root.GetComponentInChildren<SkillStatusPresentation>(true);
                var legacy = status != null ? status.GetComponent<SkillPersistentArtwork>() : null;
                if (owner == null || owner.SkillId != Id || owner.AuthoredSequence == null || status == null ||
                    legacy == null || legacy.Voice == null || legacy.HitCue == null || legacy.ExitCue == null)
                    throw new InvalidOperationException("The authored Restoring Current cast and cues are required.");

                var aura = status.Aura ?? Child(status.transform, "Restoring Current Aura", typeof(SkillAuraPresentation))
                    .GetComponent<SkillAuraPresentation>();
                aura.RearWaterBuff = AuthorLayer(aura.transform, aura.RearWaterBuff, true, 9);
                aura.FrontWaterBuff = AuthorLayer(aura.transform, aura.FrontWaterBuff, false, 12);
                aura.FrontWaterBuff.RibbonArtwork = aura.RearWaterBuff.RibbonArtwork = ribbon;
                var activation = aura.RearWaterBuff.ActivationArtwork ??
                    Child(aura.RearWaterBuff.transform, "Rising Water Artwork", typeof(RawImage)).GetComponent<RawImage>();
                activation.rectTransform.sizeDelta = new Vector2(240f, 320f);
                activation.texture = artwork;
                activation.raycastTarget = activation.maskable = false;
                activation.enabled = false;
                aura.RearWaterBuff.ActivationArtwork = activation;
                aura.Preset = AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(CinematicVfxFoundationAuthoring.Root + "Presets/Water.asset");
                aura.FollowMonsterHead = false;
                aura.Voice = legacy.Voice;
                aura.HitCue = legacy.HitCue;
                aura.ExitCue = legacy.ExitCue;
                aura.WaterBuffCueVolume = legacy.Volume;

                legacy.Stop();
                legacy.enabled = false;
                status.ConfigureArtwork(null);
                if (status.Energy != null) status.Energy.gameObject.SetActive(false);
                status.ConfigureEnergy(null);
                status.ConfigureAura(aura);
                aura.Stop();

                var score = owner.AuthoredSequence;
                score.AnchorCasterSpritesAboveMonster = false;
                PlaceCastTrack(score, "Water wells upward", 268f, -118f, 32f, .5f);
                PlaceCastTrack(score, "Current closes around caster", 240f, -84f, 29f, .42f);
                foreach (var spray in score.ImpactParticles)
                {
                    spray.Suppressed = !spray.Essential;
                    spray.AboveCaster = false;
                    spray.Offset = new Vector2(spray.Offset.x, -38f);
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                    throw new InvalidOperationException("The Restoring Current prefab could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void PlaceCastTrack(SkillAuthoredSequence score, string name, float size, float y, float rise, float opacity)
        {
            var track = score.Sprites.Single(entry => entry.Image != null && entry.Image.name == name);
            track.Image.rectTransform.sizeDelta = track.Size = Vector2.one * size;
            track.Offset = new Vector2(0f, y);
            track.Travel = new Vector2(0f, rise);
            track.TravelProgress = Curve(0f, 0f, 1f, 1f);
            track.Opacity = Curve(0f, 0f, .32f, opacity, .67f, opacity, 1f, 0f);
        }

        private static SkillWaterBuffGraphic AuthorLayer(Transform parent, SkillWaterBuffGraphic graphic, bool rear, int order)
        {
            if (graphic == null)
                graphic = Child(parent, rear ? "Rear Water Current" : "Front Water Current", typeof(Canvas), typeof(SkillWaterBuffGraphic))
                    .GetComponent<SkillWaterBuffGraphic>();
            if (graphic.GetComponent<CanvasRenderer>() == null) graphic.gameObject.AddComponent<CanvasRenderer>();
            graphic.Rear = rear;
            graphic.raycastTarget = graphic.maskable = false;
            graphic.enabled = false;
            var canvas = new SerializedObject(graphic.GetComponent<Canvas>());
            // The status template is dormant, so write sorting through the serialized Canvas fields.
            canvas.FindProperty("m_OverrideSorting").boolValue = true;
            canvas.FindProperty("m_SortingOrder").intValue = order;
            canvas.ApplyModifiedPropertiesWithoutUndo();
            return graphic;
        }

        private static GameObject Child(Transform parent, string name, params Type[] components)
        {
            var child = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
            child.layer = LayerMask.NameToLayer("UI");
            child.transform.SetParent(parent, false);
            return child;
        }

        internal static Sprite ImportActivationSprite()
        {
            var before = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtworkPath);
            if (before == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(before, out string guid, out long textureId))
                throw new InvalidOperationException("The original Water Buff Texture2D is required.");

            // The supplied PNG already has a dormant full-image slice in its import metadata.
            var texture = ImportArtwork(ArtworkPath, TextureImporterAlphaSource.FromInput, TextureWrapMode.Clamp, 1024, SpriteImportMode.Multiple);
            var sprite = AssetDatabase.LoadAllAssetRepresentationsAtPath(ArtworkPath).OfType<Sprite>().SingleOrDefault();
            if (sprite == null || sprite.texture != texture ||
                !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out string savedGuid, out long savedId) ||
                savedGuid != guid || savedId != textureId ||
                !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string sliceGuid, out long sliceId) ||
                sliceGuid != guid || sliceId != -5867217580959925490L)
                throw new InvalidOperationException("Water Buff sprite import must preserve the original Texture2D and full-image slice IDs.");
            return sprite;
        }

        private static Texture2D ImportArtwork(string path, TextureImporterAlphaSource alpha, TextureWrapMode wrapU, int maximumSize,
            SpriteImportMode spriteMode = SpriteImportMode.None)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The Restoring Current artwork is required at " + path);
            importer.textureType = spriteMode == SpriteImportMode.None ? TextureImporterType.Default : TextureImporterType.Sprite;
            importer.spriteImportMode = spriteMode;
            importer.alphaSource = alpha;
            importer.alphaIsTransparency = alpha == TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.ToNearest;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.wrapModeU = wrapU;
            importer.filterMode = FilterMode.Trilinear;
            importer.maxTextureSize = maximumSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true,
                maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 70 });
            if (AssetDatabase.WriteImportSettingsIfDirty(path)) AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new InvalidOperationException("Could not import artwork at " + path);
        }
    }
}
