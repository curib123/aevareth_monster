using System;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the new consumables (Revival Potion/Draught, Skill Renewal Elixir/Tonic, Supreme Vital
    /// Draught, Purifying Draught, Aegis Tonic and Aegis Elixir): imports their icons with exactly the
    /// importer settings of the existing item art, then adds the two missing items to the saved commerce catalog. Existing
    /// items, their icons, GUIDs and prices are never changed. Never runs on import, startup or Play Mode entry.
    /// </summary>
    public static class ConsumableItemAuthoring
    {
        public const string ItemArtRoot = "Assets/_Aevareth_Monster_Realm/Art/UI/Commerce/Items/";
        private const string CatalogPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Commerce/CommerceCatalog.asset";
        /// <summary>Each new icon is derived from an existing icon and therefore imports exactly like it.</summary>
        public static readonly (string Id, string Template)[] NewIcons =
        {
            (ItemIds.RevivalPotion, ItemArtRoot + "greater-vital-draught.png"),
            (ItemIds.SkillRenewalElixir, ItemArtRoot + "empower-elixir.png"),
            (ItemIds.RevivalDraught, ItemArtRoot + "vital-draught.png"),
            (ItemIds.SkillRenewalTonic, ItemArtRoot + "empower-tonic.png"),
            (ItemIds.SupremeVitalDraught, ItemArtRoot + "greater-vital-draught.png"),
            (ItemIds.PurifyingDraught, ItemArtRoot + "weakening-vial.png"),
            (ItemIds.AegisTonic, ItemArtRoot + "weakening-flask.png"),
            // The rare Crystal elixir shares the elixir bottle of the Skill Renewal Elixir, in the Aegis Tonic's amber with a shield emblem.
            (ItemIds.AegisElixir, ItemArtRoot + "skill-renewal-elixir.png")
        };

        [MenuItem("Tools/Aevareth/Commerce/Author New Consumable Items")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            foreach (var icon in NewIcons) MatchExistingIconImport(ItemArtRoot + icon.Id + ".png", icon.Template);
            AssetDatabase.Refresh();

            var catalog = AssetDatabase.LoadAssetAtPath<CommerceCatalog>(CatalogPath);
            if (catalog == null || !catalog.IsValid) throw new InvalidOperationException("Preserve and repair the commerce catalog before authoring.");
            var defaults = CommerceCatalog.CreateDefaults();
            try
            {
                catalog.AddMissingDefaults(defaults);
                foreach (var icon in NewIcons)
                {
                    string id = icon.Id;
                    var item = catalog.FindItem(id);
                    if (item == null) throw new InvalidOperationException("Missing default item " + id);
                    if (item.Icon != null) continue;   // an Inspector-assigned icon is never replaced
                    item.Icon = AssetDatabase.LoadAssetAtPath<Sprite>(ItemArtRoot + id + ".png");
                    if (item.Icon == null) throw new InvalidOperationException("Missing artwork for " + id);
                }
                if (!catalog.IsValid) throw new InvalidOperationException("The expanded commerce catalog is invalid.");
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
            Debug.Log("Authored the new consumables and their icons in the commerce catalog.");
        }

        [MenuItem("Tools/Aevareth/Commerce/Bind Field Recovery Kit Icon")]
        public static void BindFieldRecoveryKitIcon()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var catalog = AssetDatabase.LoadAssetAtPath<CommerceCatalog>(CatalogPath);
            if (catalog == null || !catalog.IsValid)
                throw new InvalidOperationException("The commerce catalog must be valid before binding the recovery kit.");
            var kit = catalog.FindItem(ItemIds.FieldRecoveryKit);
            var revival = catalog.FindItem(ItemIds.RevivalPotion);
            if (kit == null || revival?.Icon == null)
                throw new InvalidOperationException("The existing recovery kit and revival potion are required.");
            string iconPath = ItemArtRoot + ItemIds.FieldRecoveryKit + ".png";
            if (kit.Icon != null && kit.Icon != revival.Icon) return;
            MatchExistingIconImport(iconPath, AssetDatabase.GetAssetPath(revival.Icon));
            var icon = AssetDatabase.LoadAssetAtPath<Sprite>(iconPath);
            if (icon == null) throw new InvalidOperationException("Could not import the recovery kit as a sprite.");
            kit.Icon = icon;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.ConsumableItemAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        /// <summary>Copies the effective importer settings from the existing icon the new art was derived from.</summary>
        public static void MatchExistingIconImport(string path, string templatePath)
        {
            var template = AssetImporter.GetAtPath(templatePath) as TextureImporter;
            var target = AssetImporter.GetAtPath(path) as TextureImporter;
            if (template == null || target == null) throw new InvalidOperationException("Item icon import settings are unavailable for " + path);
            var settings = new TextureImporterSettings();
            template.ReadTextureSettings(settings);
            target.SetTextureSettings(settings);
            target.mipmapEnabled = template.mipmapEnabled;
            target.sRGBTexture = template.sRGBTexture;
            target.isReadable = template.isReadable;
            target.alphaSource = template.alphaSource;
            target.alphaIsTransparency = template.alphaIsTransparency;
            target.maxTextureSize = template.maxTextureSize;
            target.textureCompression = template.textureCompression;
            target.compressionQuality = template.compressionQuality;
            target.filterMode = template.filterMode;
            target.wrapMode = template.wrapMode;
            target.npotScale = template.npotScale;
            target.spritePixelsPerUnit = template.spritePixelsPerUnit;
            // The existing icons carry an Android override (small ASTC icons for the shop and bag). The new icon mirrors it so it costs
            // the same memory on device; the other platforms keep the default import, as on the existing icons.
            var android = template.GetPlatformTextureSettings("Android");
            if (android != null && android.overridden) target.SetPlatformTextureSettings(android);
            target.SaveAndReimport();
        }
    }
}
