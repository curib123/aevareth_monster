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
    /// Replaces only the four non-reference Batch 01 atlas images from the
    /// minimal redesign Round 1 ZIP. Keeps all existing sprite subasset GUIDs
    /// and authored skill prefabs; never changes combat or normal save data.
    /// </summary>
    public static class CleanOriginalSkillAtlasImport
    {
        private const int HdAtlasSize=2048;

        public static readonly string[] SkillIds =
        {
            VineLashAuthoring.Id, RootAegisAuthoring.Id,
            ThornbindAuthoring.Id, VerdantSurgeAuthoring.Id
        };
        private static readonly string[] Sheets =
        {
            VineLashAuthoring.Sheet, RootAegisAuthoring.Sheet,
            ThornbindAuthoring.Sheet, VerdantSurgeAuthoring.Sheet
        };
        private static readonly string[] FramePrefixes =
        {
            "vine", "aegis", "thorn", "verdant-surge"
        };

        /// <summary>
        /// Detect the separate four-shooting-skill ZIP by its actual image names.
        /// The original-four importer historically failed with a misleading
        /// "grass-vine-lash missing" error when this ZIP was selected.
        /// </summary>
        public static bool IsShootingSkillPackage(IEnumerable<string> pngNames)
        {
            if(pngNames==null)return false;
            var names=pngNames.ToArray();
            return names.Length==FourShootingSkillAtlasImport.SkillIds.Length &&
                names.Distinct(StringComparer.Ordinal).Count()==names.Length &&
                FourShootingSkillAtlasImport.SkillIds.All(id=>
                    names.Contains(id+".png",StringComparer.Ordinal));
        }

        [MenuItem("Tools/Aevareth/Skills/Import Clean Original Four Animation ZIP")]
        public static void ImportZip()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);

            var file=EditorUtility.OpenFilePanel(
                "Choose Clean Minimal Round 1 skill atlas ZIP",string.Empty,"zip");
            if(string.IsNullOrEmpty(file))return;

            // The shooting redesign package is different from the Round 1
            // original-four pack. Offer to import it with its own validated
            // workflow instead of throwing a missing Vine Lash exception.
            string[] suppliedPngNames;
            using(var input=File.OpenRead(file))
            using(var package=new ZipArchive(input,ZipArchiveMode.Read))
                suppliedPngNames=package.Entries
                    .Where(entry=>entry.Name.EndsWith(".png",
                        StringComparison.OrdinalIgnoreCase))
                    .Select(entry=>entry.Name).ToArray();

            if(IsShootingSkillPackage(suppliedPngNames))
            {
                if(EditorUtility.DisplayDialog("Shooting animation ZIP detected",
                    "This ZIP contains Verdant Surge, Bramble Feast, " +
                    "Worldroot Rupture and Aqua Slash, not the original " +
                    "four-skill pack. Import these four shooting animations now " +
                    "using their correct installer?",
                    "Import shooting animations","Cancel"))
                    FourShootingSkillAtlasImport.ImportFromZipPath(file);
                return;
            }
            if(!SkillIds.All(id=>suppliedPngNames.Contains(
                id+".png",StringComparer.Ordinal)))
                throw new InvalidOperationException(
                    "Selected ZIP does not include the four original skill sheets " +
                    "(Vine Lash, Root Aegis, Thornbind, Verdant Surge). " +
                    "Found: "+string.Join(", ",suppliedPngNames)+". " +
                    "For the shooting-skill package use Tools > Aevareth > Skills > " +
                    "Import 4 Redesigned Shooting Animations. For the 12-skill " +
                    "package use Import All 12 Clean Skill Animations.");

            // Validate every byte and canonical prefab before writing anything.
            var images=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            using(var stream=File.OpenRead(file))
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read))
            {
                foreach(string skillId in SkillIds)
                {
                    var entries=zip.Entries.Where(entry=>
                        string.Equals(entry.Name,skillId+".png",
                            StringComparison.Ordinal)).ToArray();
                    if(entries.Length!=1 || entries[0].Length<500 ||
                        entries[0].Length>25*1024*1024)
                        throw new InvalidOperationException(
                            "Missing or oversized 16-frame atlas for "+skillId);
                    byte[] bytes;
                    using(var input=entries[0].Open())
                    using(var memory=new MemoryStream())
                    { input.CopyTo(memory);bytes=memory.ToArray(); }
                    var preview=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        if(!ImageConversion.LoadImage(preview,bytes,false) ||
                            preview.width!=HdAtlasSize || preview.height!=HdAtlasSize ||
                            preview.GetPixel(0,0).a>.12f)
                            throw new InvalidOperationException(
                                "Expected a transparent 2048px four-by-four atlas: "+skillId);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(preview); }
                    images.Add(skillId,bytes);
                }
            }
            for(int index=0;index<SkillIds.Length;index++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/"+
                    SkillIds[index]+".prefab");
                if(prefab==null || prefab.SkillId!=SkillIds[index] ||
                    AssetImporter.GetAtPath(Sheets[index])==null)
                    throw new InvalidOperationException(
                        "Missing existing skill prefab or atlas: "+SkillIds[index]);
            }
            if(!EditorUtility.DisplayDialog("Import clean skill animations?",
                "Replace only Vine Lash, Root Aegis, Thornbind, and Verdant Surge " +
                "artwork from the ZIP. The original Leaf Dart, Pressure Needle, " +
                "Grove Focus, and Seed Lance reference sprites remain untouched. " +
                "Existing PNG meta GUIDs, prefab mechanics and normal saves are preserved.",
                "Import four skills","Cancel"))return;
            for(int index=0;index<SkillIds.Length;index++)
            {
                string sheet=Sheets[index];
                File.WriteAllBytes(sheet,images[SkillIds[index]]);
                AssetDatabase.ImportAsset(sheet,ImportAssetOptions.ForceSynchronousImport);
                var frames=CinematicAssetAuthoring.ImportFrames(
                    sheet,FramePrefixes[index]);
                if(frames.Length!=16 || frames.Any(sprite=>sprite==null ||
                    Mathf.Abs(sprite.rect.width-512)>1 ||
                    Mathf.Abs(sprite.rect.height-512)>1))
                    throw new InvalidOperationException(
                        "Failed to reslice HD animation for "+SkillIds[index]);
                var importer=AssetImporter.GetAtPath(sheet) as TextureImporter;
                if(importer==null)throw new InvalidOperationException(
                    "Missing texture importer for "+SkillIds[index]);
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
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_CLEAN_BATCH01_IMPORT: four existing sprite atlases replaced "+
                "with clean 16-frame artwork; protected four original skills untouched.");
            EditorUtility.DisplayDialog("Original Four Animations Imported",
                "Vine Lash, Root Aegis, Thornbind, and Verdant Surge now use " +
                "the clean redraws. Check their animations in the existing " +
                "three-monster skill showcase and run the Unity native tests.",
                "OK");
        }
    }
}
