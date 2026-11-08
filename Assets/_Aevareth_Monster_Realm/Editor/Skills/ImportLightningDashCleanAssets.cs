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

        [MenuItem("Tools/Aevareth/Skills/Apply Clean Lightning Dash ZIP")]
        public static void Apply()
        {
            string zipPath = EditorUtility.OpenFilePanel("Select Clean Lightning Dash ZIP", "", "zip");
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
                atlasBytes = GetEntry(zip, Atlas, 12 * 1024 * 1024);
                iconBytes = GetEntry(zip, Icon, 6 * 1024 * 1024);
            }
            CheckPng(atlasBytes, 2048, "16-frame 4x4 lightning atlas");
            CheckPng(iconBytes, 512, "circular lightning skill icon");
            if (!EditorUtility.DisplayDialog("Apply Lightning Dash artwork?",
                "Replace Lightning Dash's 16 animation frames and circular skill icon only. " +
                "Keep existing Unity .meta GUIDs, prefab, attack movement, SFX, and all other skills untouched.",
                "Apply", "Cancel")) return;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            string atlasPath = Path.Combine(projectRoot, Atlas.Replace('/', Path.DirectorySeparatorChar));
            string iconPath = Path.Combine(projectRoot, Icon.Replace('/', Path.DirectorySeparatorChar));
            // Write image data ONLY. Never delete or overwrite .meta files.
            File.WriteAllBytes(atlasPath, atlasBytes);
            File.WriteAllBytes(iconPath, iconBytes);
            AssetDatabase.ImportAsset(Atlas, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(Icon, ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.AssetPathToGUID(Atlas) != atlasGuid ||
                AssetDatabase.AssetPathToGUID(Icon) != iconGuid)
                throw new InvalidOperationException("Unity GUID changed unexpectedly. Restore the original .meta files.");
            var frames = AssetDatabase.LoadAllAssetsAtPath(Atlas).OfType<Sprite>().ToArray();
            if (frames.Length != 16 || frames.Any(f =>
                Math.Abs(f.rect.width - 512f) > 1f || Math.Abs(f.rect.height - 512f) > 1f))
                throw new InvalidOperationException("The existing atlas importer must remain Sprite/Multiple/4x4 512px.");
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (presentation == null || presentation.SkillId != "electric-lightning-dash")
                throw new InvalidOperationException("Lightning Dash's canonical prefab was not found.");
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_LIGHTNING_DASH_ART_APPLIED: 16 frames + icon, original GUIDs preserved.");
            EditorUtility.DisplayDialog("Lightning Dash artwork applied",
                "Both cleaned PNGs now replace the original images in the existing Lightning Dash prefab. " +
                "Play a battle using Motion: Full to verify the character actually dashes.", "OK");
        }

        private static byte[] GetEntry(ZipArchive archive, string name, int maxBytes)
        {
            var matches = archive.Entries.Where(e =>
                string.Equals(e.FullName.Replace('\\', '/'), name,
                    StringComparison.Ordinal)).ToArray();
            if (matches.Length != 1 || matches[0].Length < 1024 || matches[0].Length > maxBytes)
                throw new InvalidOperationException("Missing or invalid ZIP asset: " + name);
            using (var input = matches[0].Open())
            using (var memory = new MemoryStream())
            { input.CopyTo(memory); return memory.ToArray(); }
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
