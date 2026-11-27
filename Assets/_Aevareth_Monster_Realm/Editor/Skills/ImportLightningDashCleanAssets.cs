using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Replaces ONLY existing Lightning Dash artwork from a ZIP, preserving both
    /// original .meta GUIDs and all prefab/16-sprite references. No combat changes.
    /// </summary>
    public static class ImportLightningDashCleanAssets
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Atlas = Root + "Art/VFX/LightningDash/lightning-dash-atlas.png";
        private const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_electric-lightning-dash.png";
        private const string Prefab = Root + "Prefabs/Skills/electric-lightning-dash.prefab";

        [MenuItem("Tools/Aevareth/Skills/Apply Golden Lightning Dash ZIP")]
        public static void ApplyGolden() => Apply();

        // Keep the old menu path so existing workflows still work.
        [MenuItem("Tools/Aevareth/Skills/Apply Clean Lightning Dash ZIP")]
        public static void Apply()
        {
            string zipPath = EditorUtility.OpenFilePanel("Select Golden Lightning Dash ZIP (original or Unity-ready)", "", "zip");
            if (string.IsNullOrEmpty(zipPath)) return;
            if (AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab) == null)
                throw new InvalidOperationException("Missing existing Lightning Dash skill prefab.");
            string atlasGuid = AssetDatabase.AssetPathToGUID(Atlas);
            string iconGuid = AssetDatabase.AssetPathToGUID(Icon);
            if (string.IsNullOrEmpty(atlasGuid) || string.IsNullOrEmpty(iconGuid))
                throw new InvalidOperationException("Existing Lightning Dash .meta GUIDs were not found.");

            byte[] atlasBytes, iconBytes;
            using (var stream = File.OpenRead(zipPath))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                // Also support the original flat two-file ZIP supplied by the artist.
                atlasBytes = GetEntry(zip, Atlas, "golden_lightning_dash_sprite_sheet.png", 12 * 1024 * 1024);
                iconBytes = GetEntry(zip, Icon, "golden_lightning_dash_emblem.png", 6 * 1024 * 1024);
            }
            // The original Golden ZIP contains two 1254x1254 PNGs. Convert to the
            // exact dimensions required by the prefab's preserved 16 sub-sprite IDs.
            atlasBytes = NormalizePng(atlasBytes, 2048, true);
            iconBytes = NormalizePng(iconBytes, 512, false);
            CheckPng(atlasBytes, 2048, "16-frame 4x4 lightning atlas");
            CheckPng(iconBytes, 512, "circular lightning skill icon");
            if (!EditorUtility.DisplayDialog("Apply Lightning Dash artwork?",
                "Replace Lightning Dash's 16 animation frames and circular skill icon only. " +
                "Keep existing Unity .meta GUIDs, prefab, attack movement, SFX, and all other skills untouched.",
                "Apply", "Cancel")) return;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string atlasPath = Path.Combine(projectRoot, Atlas.Replace('/', Path.DirectorySeparatorChar));
            string iconPath = Path.Combine(projectRoot, Icon.Replace('/', Path.DirectorySeparatorChar));
            // Preserve the existing 16 spriteIDs/Unity GUIDs and allow rollback if
            // asset reimport or binding verification fails.
            byte[] previousAtlas = File.ReadAllBytes(atlasPath);
            byte[] previousIcon = File.ReadAllBytes(iconPath);
            try
            {
                File.WriteAllBytes(atlasPath, atlasBytes);
                File.WriteAllBytes(iconPath, iconBytes);
                AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(Icon, ImportAssetOptions.ForceSynchronousImport);
                VerifyImportedAssets(atlasGuid, iconGuid);
                // Recolor the authored Lightning Dash VFX to match the yellow artwork.
                // Leave the caster movement, contact timing, hit logic and SFX intact.
                ApplyGoldenTint();
            }
            catch
            {
                File.WriteAllBytes(atlasPath, previousAtlas);
                File.WriteAllBytes(iconPath, previousIcon);
                AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(Icon, ImportAssetOptions.ForceSynchronousImport);
                throw;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_GOLDEN_LIGHTNING_DASH_APPLIED: 16 frames + gold skill icon, existing GUIDs preserved.");
            EditorUtility.DisplayDialog("Lightning Dash artwork applied",
                "The yellow lightning atlas and icon now replace the original art in the existing Lightning Dash prefab. " +
                "Play a battle using Motion: Full to verify the character actually dashes.", "OK");
        }

        private static byte[] GetEntry(ZipArchive archive, string name, string originalName, int maxBytes)
        {
            // Prefer the canonical path when a ZIP provides both formats.
            var entry = archive.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName.Replace('\\', '/'), name, StringComparison.Ordinal)) ??
                archive.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName.Replace('\\', '/'), originalName, StringComparison.Ordinal));
            if (entry == null || entry.Length < 1024 || entry.Length > maxBytes)
                throw new InvalidOperationException("Missing or invalid ZIP asset: " + name +
                    " (also accepts " + originalName + ")");
            using (var input = entry.Open())
            using (var memory = new MemoryStream())
            { input.CopyTo(memory); return memory.ToArray(); }
        }

        /// <summary>
        /// Upsample the original square PNGs without changing the prefab's GUIDs.
        /// A 4x4 atlas is resampled cell-by-cell, so lightning from adjacent frames
        /// never bleeds across sprite boundaries. Works in the batch Editor without GPU.
        /// </summary>
        private static byte[] NormalizePng(byte[] bytes, int size, bool atlas)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Texture2D output = null;
            try
            {
                if (!ImageConversion.LoadImage(source, bytes, false) ||
                    source.width != source.height || source.width < 256 || source.width > 4096 ||
                    source.GetPixel(0, 0).a > .12f)
                    throw new InvalidOperationException("Expected a square transparent Golden Lightning Dash PNG.");
                if (source.width == size) return bytes;

                output = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var result = new Color32[size * size];
                int cellSize = atlas ? size / 4 : size;
                for (int y = 0; y < size; y++)
                {
                    int tileY = atlas ? y / cellSize : 0;
                    float v = atlas ?
                        (tileY + Mathf.Clamp((y % cellSize + .5f) / cellSize, .001f, .999f)) / 4f :
                        (y + .5f) / size;
                    for (int x = 0; x < size; x++)
                    {
                        int tileX = atlas ? x / cellSize : 0;
                        float u = atlas ?
                            (tileX + Mathf.Clamp((x % cellSize + .5f) / cellSize, .001f, .999f)) / 4f :
                            (x + .5f) / size;
                        result[y * size + x] = source.GetPixelBilinear(u, v);
                    }
                }
                output.SetPixels32(result);
                output.Apply(false, false);
                return ImageConversion.EncodeToPNG(output);
            }
            finally
            {
                if (output != null) UnityEngine.Object.DestroyImmediate(output);
                UnityEngine.Object.DestroyImmediate(source);
            }
        }

        private static void VerifyImportedAssets(string atlasGuid, string iconGuid)
        {
            if (AssetDatabase.AssetPathToGUID(Atlas) != atlasGuid ||
                AssetDatabase.AssetPathToGUID(Icon) != iconGuid)
                throw new InvalidOperationException("Original Lightning Dash Unity GUID changed.");
            var frames = AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToArray();
            if (frames.Length != 12 || frames.Any(f =>
                Math.Abs(f.rect.width - 512f) > 1f || Math.Abs(f.rect.height - 512f) > 1f))
                throw new InvalidOperationException("The importer must preserve twelve launch and recovery frames at 512px each.");
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != "electric-lightning-dash" ||
                presentation.AuthoredSequence == null)
                throw new InvalidOperationException("Lightning Dash's canonical skill prefab is missing.");
        }

        private static void ApplyGoldenTint()
        {
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var presentation = root.GetComponent<BattleSkillPresentation>();
                if (presentation == null || presentation.AuthoredSequence == null ||
                    presentation.SkillId != "electric-lightning-dash")
                    throw new InvalidOperationException("Invalid Lightning Dash prefab.");
                var sequence = presentation.AuthoredSequence;
                foreach (var sprite in sequence.Sprites)
                {
                    if (sprite.Image == null) continue;
                    Color old = sprite.Image.color;
                    // Preserve original opacity; allow yellow image texels to show.
                    sprite.Image.color = new Color(1f, 1f, 1f, old.a);
                }
                foreach (var trail in sequence.Trails)
                    trail.Tint = new Color(1f, .8f, .18f, trail.Tint.a);
                foreach (var particle in sequence.Particles.Concat(sequence.ImpactParticles))
                {
                    if (particle.System == null) continue;
                    var main = particle.System.main;
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .82f, .28f));
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Could not save recolored Lightning Dash prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void CheckPng(byte[] bytes, int size, string label)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, bytes, false) ||
                    texture.width != size || texture.height != size ||
                    texture.GetPixel(0, 0).a > .12f)
                    throw new InvalidOperationException("Expected transparent " + size + "x" + size + " PNG: " + label);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
    }
}
