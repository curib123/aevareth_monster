using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// One ZIP for both rounds (12 clean illustrated skill sheets). Reuses
    /// canonical prefabs and GUIDs and repairs contact playback of the four
    /// untouched reference sprites. All visual authoring is Editor-only.
    /// </summary>
    public static class AllTwelveCleanSkillAtlasImport
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const int HdSize=2048;
        public static readonly string[] SkillIds=
        {
            VineLashAuthoring.Id,RootAegisAuthoring.Id,
            ThornbindAuthoring.Id,VerdantSurgeAuthoring.Id,
            "grass-bramble-feast","grass-earthguard",
            "grass-cleansing-grove","grass-eroding-roots",
            "grass-worldroot-rupture","water-aqua-slash",
            "water-tide-focus","water-aqua-wall"
        };
        private static readonly string[] OriginalSheets=
        {
            VineLashAuthoring.Sheet,RootAegisAuthoring.Sheet,
            ThornbindAuthoring.Sheet,VerdantSurgeAuthoring.Sheet
        };
        private static readonly string[] OriginalPrefixes=
        {
            "vine","aegis","thorn","verdant-surge"
        };

        [MenuItem("Tools/Aevareth/Skills/Import All 12 Clean Skill Animations")]
        public static void ImportAll()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            string file=EditorUtility.OpenFilePanel(
                "Choose Aevareth all 12 clean 16-frame skill ZIP",string.Empty,"zip");
            if(string.IsNullOrEmpty(file))return;
            var images=ReadAndValidateZip(file);
            ValidateProject();
            if(!EditorUtility.DisplayDialog("Install all 12 clean skill animations?",
                "Import 12 transparent 4x4 HD atlases (Rounds 1 and 2), " +
                "update the canonical animation prefabs, and ensure the " +
                "original four reference skills visibly play frames 9-16 " +
                "at battle contact. All four reference PNGs, combat mechanics, " +
                "skill-use counts, and normal saves remain untouched. " +
                "Existing sprite GUIDs are preserved.",
                "Import all 12 and repair contacts","Cancel"))return;

            for(int i=0;i<SkillIds.Length;i++)
            {
                string path=SheetPath(i);
                string directory=Path.GetDirectoryName(path);
                if(!Directory.Exists(directory))Directory.CreateDirectory(directory);
            }
            AssetDatabase.Refresh();

            try
            {
                for(int i=0;i<SkillIds.Length;i++)
                {
                    string path=SheetPath(i);
                    // Write bytes in place; never remove an existing .meta.
                    File.WriteAllBytes(path,images[SkillIds[i]]);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    Sprite[] frames=CinematicAssetAuthoring.ImportFrames(
                        path,i<OriginalSheets.Length?OriginalPrefixes[i]:
                            "b02-"+SkillIds[i]);
                    if(frames.Length!=16 || frames.Any(sprite=>sprite==null ||
                        Mathf.Abs(sprite.rect.width-512f)>1f ||
                        Mathf.Abs(sprite.rect.height-512f)>1f))
                        throw new InvalidOperationException(
                            "Could not slice all sixteen HD frames for "+SkillIds[i]);
                    ConfigureMobileTexture(path);
                }
                // Repair first only after every PNG has been verified and sliced.
                // Importing the originals never modifies Leaf Dart, Grove Focus,
                // Pressure Needle or Seed Lance's PNG files.
                SecondBatchSkillAuthoring.Author();
                SecondBatchSkillAuthoring.PolishExisting();
                OriginalFourContactFrameAuthoring.Install();

                for(int i=0;i<SkillIds.Length;i++)
                    if(i>=OriginalSheets.Length)
                        SecondBatchSkillAuthoring.Validate(SkillIds[i]);
                foreach(string id in OriginalFourContactFrameAuthoring.SkillIds)
                    OriginalFourContactFrameAuthoring.ValidateInstalled(id);
                AssetDatabase.SaveAssets();
            }
            finally
            {
                AssetDatabase.Refresh();
            }

            Debug.Log("AEVARETH_CLEAN_ALL12_READY: 12 transparent 16-frame atlases " +
                "imported, eight Batch 02 scores authored and four preserved " +
                "reference contact sequences installed.");
            EditorUtility.DisplayDialog("Twelve skill animations installed",
                "All 12 clean skill atlases are wired to Battle World. " +
                "The four original reference images are unchanged, but their " +
                "contact playback now shows on the correct battle recipient. " +
                "Run EditMode and PlayMode tests, then test all four frames of " +
                "each phase in the isolated three-monster showcase.",
                "OK");
        }

        public static string SheetPath(int index)
        {
            if(index<0 || index>=SkillIds.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            return index<OriginalSheets.Length?
                OriginalSheets[index]:
                SecondBatchSkillAuthoring.Atlas(SkillIds[index]);
        }

        private static Dictionary<string,byte[]> ReadAndValidateZip(string path)
        {
            var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            using(var stream=File.OpenRead(path))
            using(var archive=new ZipArchive(stream,ZipArchiveMode.Read,false))
            {
                foreach(string skillId in SkillIds)
                {
                    var entries=archive.Entries.Where(entry=>
                        string.Equals(entry.FullName,skillId+".png",
                            StringComparison.Ordinal)).ToArray();
                    if(entries.Length!=1 || entries[0].Length<1000 ||
                        entries[0].Length>25*1024*1024)
                        throw new InvalidOperationException(
                            "Exactly one valid 16-frame PNG is required: "+skillId);
                    byte[] data;
                    using(var input=entries[0].Open())
                    using(var memory=new MemoryStream())
                    { input.CopyTo(memory);data=memory.ToArray(); }
                    var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        if(!ImageConversion.LoadImage(texture,data,false) ||
                            texture.width!=HdSize || texture.height!=HdSize ||
                            texture.GetPixel(0,0).a>.12f)
                            throw new InvalidOperationException(
                                "The 4x4 transparent HD PNG must be 2048x2048: "+skillId);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(texture); }
                    files.Add(skillId,data);
                }
                if(archive.Entries.Count(entry=>entry.FullName.EndsWith(".png",
                    StringComparison.OrdinalIgnoreCase))!=SkillIds.Length)
                    throw new InvalidOperationException(
                        "This package must contain exactly the twelve expected PNGs.");
            }
            return files;
        }

        private static void ValidateProject()
        {
            if(SkillIds.Distinct(StringComparer.Ordinal).Count()!=12 ||
                SecondBatchSkillAuthoring.SkillIds.Except(SkillIds).Any() ||
                OriginalFourContactFrameAuthoring.SkillIds.Intersect(SkillIds).Any())
                throw new InvalidOperationException("Skill import manifest is inconsistent.");
            OriginalFourContactFrameAuthoring.ValidatePrerequisites();
            for(int i=0;i<SkillIds.Length;i++)
            {
                string id=SkillIds[i];
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    Root+"Prefabs/Skills/"+id+".prefab");
                var skill=BattleSkills.Find(id);
                if(owner==null || skill==null || owner.SkillId!=id ||
                    owner.Artwork==null)
                    throw new InvalidOperationException(
                        "The canonical skill prefab is missing: "+id);
                if(i<OriginalSheets.Length &&
                    AssetImporter.GetAtPath(OriginalSheets[i])==null)
                    throw new InvalidOperationException(
                        "The existing original atlas is missing: "+id);
                if(i>=OriginalSheets.Length)
                {
                    var preset=AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(
                        CinematicVfxFoundationAuthoring.Root+
                        "Presets/"+skill.Element+".asset");
                    if(preset==null || preset.ParticleMaterial==null ||
                        preset.ChargeMask==null || preset.DeliveryMask==null ||
                        preset.ImpactMask==null || preset.AftermathMask==null)
                        throw new InvalidOperationException(
                            "Author the shared cinematic foundation before importing: "+id);
                }
            }
            foreach(string name in new[]{"Circle","Ring","Slash","Spark","Cloud","Streak","Sigil"})
                if(CinematicVfxFoundationAuthoring.Sprite(name)==null)
                    throw new InvalidOperationException(
                        "Missing shared cinematic shape: "+name);
        }

        private static void ConfigureMobileTexture(string path)
        {
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new InvalidOperationException(
                "Expected a sprite importer for "+path);
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Multiple;
            importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Bilinear;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.maxTextureSize=HdSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name="Android",overridden=true,maxTextureSize=HdSize,
                format=TextureImporterFormat.ASTC_6x6,
                compressionQuality=65
            });
            importer.SaveAndReimport();
        }
    }
}
