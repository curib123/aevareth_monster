using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Select one ZIP containing eight transparent 4x4 sheets. Import/slice
    /// through Unity's editor, then author the existing prefab GUIDs in place.
    /// Never touches runtime saves, triggers from import, or changes combat data.
    /// </summary>
    public static class SecondBatchAtlasImport
    {
        private const string AtlasFolder="Assets/_Aevareth_Monster_Realm/Art/VFX/SecondBatch";
        private const string OwnedLabel="aevareth-skill-batch-02";
        private const int LegacySize=1280;
        private const int HdSize=2048;

        // Keep support for the original sprite ZIP while accepting 512px HD frames.
        public static bool SupportedAtlasDimensions(int width,int height) =>
            (width==LegacySize || width==HdSize) && height==width;

        [MenuItem("Tools/Aevareth/Skills/Import Batch 02 Animation ZIP")]
        public static void ImportZip()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            string zipPath=EditorUtility.OpenFilePanel(
                "Choose Aevareth Batch 02 16-frame animation ZIP",string.Empty,"zip");
            if(string.IsNullOrEmpty(zipPath))return;
            var imported=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            // Verify all content and the eight existing prefabs before changing assets.
            using(var stream=File.OpenRead(zipPath))
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,false))
            {
                foreach(string id in SecondBatchSkillAuthoring.SkillIds)
                {
                    var matches=archive.Entries.Where(entry=>
                        string.Equals(entry.Name,id+".png",StringComparison.Ordinal)).ToArray();
                    if(matches.Length!=1 || matches[0].Length<1000 ||
                        matches[0].Length>20*1024*1024)
                        throw new InvalidOperationException("ZIP must contain one 1280x1280 PNG for "+id);
                    byte[] bytes;
                    using(var input=matches[0].Open())
                    using(var output=new MemoryStream())
                    { input.CopyTo(output);bytes=output.ToArray(); }
                    var preview=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        if(!ImageConversion.LoadImage(preview,bytes,false) ||
                            !SupportedAtlasDimensions(preview.width,preview.height) ||
                            preview.GetPixel(0,0).a>.12f)
                            throw new InvalidOperationException(
                                "Expected transparent 1280x1280 or 2048x2048, 4x4 PNG: "+id);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(preview); }
                    imported[id]=bytes;
                    var skillPrefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                        "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+id+".prefab");
                    if(skillPrefab==null || skillPrefab.SkillId!=id ||
                        skillPrefab.AuthoredSequence!=null &&
                        !AssetDatabase.GetLabels(skillPrefab.gameObject).Contains(OwnedLabel))
                        throw new InvalidOperationException(
                            "Missing or already custom-authored skill: "+id);
                }
            }
            if(!EditorUtility.DisplayDialog("Install eight animated skills?",
                "Import 8 transparent 16-frame (legacy or 2048 HD) atlases and update only the " +
                "8 canonical Batch 02 prefabs. Existing atlas PNGs will be replaced " +
                "without deleting their .meta files or GUIDs. Normal saves and the " +
                "original first 8 skills are untouched.",
                "Import and author","Cancel"))return;

            Directory.CreateDirectory(AtlasFolder);
            AssetDatabase.Refresh();
            foreach(string id in SecondBatchSkillAuthoring.SkillIds)
            {
                string target=SecondBatchSkillAuthoring.Atlas(id);
                // Replace bytes in place. Unity retains a previous .meta and GUID.
                File.WriteAllBytes(target,imported[id]);
                AssetDatabase.ImportAsset(target,ImportAssetOptions.ForceSynchronousImport);
            }
            // The authoring step imports 16 equal SpriteRects and wires the
            // phase tracks, original SFX, camera, and persistent status loops.
            SecondBatchSkillAuthoring.Author();
            // Existing imported four-track prefabs may predate the polish pass.
            // This explicit idempotent step also marks freshly authored prefabs,
            // so a future ZIP re-import preserves any Inspector tuning.
            SecondBatchSkillAuthoring.PolishExisting();
            foreach(string id in SecondBatchSkillAuthoring.SkillIds)
            {
                string target=SecondBatchSkillAuthoring.Atlas(id);
                var importer=AssetImporter.GetAtPath(target) as TextureImporter;
                if(importer==null)throw new InvalidOperationException("Missing imported atlas: "+id);
                importer.textureType=TextureImporterType.Sprite;
                importer.spriteImportMode=SpriteImportMode.Multiple;
                importer.alphaIsTransparency=true;
                importer.mipmapEnabled=false;
                importer.filterMode=FilterMode.Bilinear;
                importer.wrapMode=TextureWrapMode.Clamp;
                importer.maxTextureSize=2048;
                importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name="Android",overridden=true,maxTextureSize=2048,
                    format=TextureImporterFormat.ASTC_6x6,compressionQuality=65
                });
                importer.SaveAndReimport();
                SecondBatchSkillAuthoring.Validate(id);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("BATCH_02_16_FRAME_ATLASES_IMPORTED: eight animated skills installed. "+
                "Original skill combat rules, audio behavior, and save identifiers preserved.");
            EditorUtility.DisplayDialog("Skill Batch 02 Installed",
                "Eight 16-frame skill atlases are imported and connected to their " +
                "existing prefabs. Run the SecondBatchSkillAssetTests in Unity Test Runner " +
                "before testing the isolated skill showcase.",
                "OK");
        }
    }
}
