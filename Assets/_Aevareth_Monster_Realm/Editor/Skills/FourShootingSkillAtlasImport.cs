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
    /// Import four illustrated shooting-skill sheets from one ZIP.
    /// Replaces atlas bytes in place (never .meta), slices all sixteen frames,
    /// and updates only their saved prefab animation bindings. No player saves,
    /// skill balancing, SFX, original reference images, or camera rigs change.
    /// </summary>
    public static class FourShootingSkillAtlasImport
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const int AtlasSize=2048;
        public static readonly string[] SkillIds =
        {
            VerdantSurgeAuthoring.Id,
            "grass-bramble-feast",
            "grass-worldroot-rupture",
            "water-aqua-slash"
        };
        private static readonly string[] BatchTwoIds =
        {
            "grass-bramble-feast",
            "grass-worldroot-rupture",
            "water-aqua-slash"
        };

        public static string SheetPath(string id)
        {
            if(!SkillIds.Contains(id))throw new ArgumentOutOfRangeException(nameof(id));
            return id==VerdantSurgeAuthoring.Id?
                VerdantSurgeAuthoring.Sheet:SecondBatchSkillAuthoring.Atlas(id);
        }

        [MenuItem("Tools/Aevareth/Skills/Import 4 Redesigned Shooting Animations")]
        public static void Import()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            string file=EditorUtility.OpenFilePanel(
                "Choose the four redesigned shooting skill atlases ZIP",
                string.Empty,"zip");
            if(string.IsNullOrEmpty(file))return;
            ImportFromZipPath(file);
        }

        /// <summary>
        /// Import a user-selected shooting ZIP directly, including when it was
        /// accidentally opened from another skill importer. Avoid a second file dialog.
        /// </summary>
        public static void ImportFromZipPath(string file)
        {
            if(string.IsNullOrWhiteSpace(file))return;
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            var files=ReadZip(file);
            Preflight();
            if(!EditorUtility.DisplayDialog("Apply four shooting animation sheets?",
                "Install Verdant Surge, Bramble Feast, Worldroot Rupture and Aqua Slash. " +
                "Frames 1–4 charge, 5–8 travel, 9–12 hit the enemy, and " +
                "13–16 dissipate. The Leaf Dart, Seed Lance and Pressure Needle " +
                "reference sheets are untouched. Existing combat, audio, " +
                "camera rigs and saves remain unchanged.",
                "Import four animations","Cancel"))return;

            foreach(string id in SkillIds)
            {
                string path=SheetPath(id);
                var directory=Path.GetDirectoryName(path);
                if(!Directory.Exists(directory))Directory.CreateDirectory(directory);
            }
            AssetDatabase.Refresh();
            try
            {
                foreach(string id in SkillIds)
                {
                    string path=SheetPath(id);
                    // Overwrite PNG bytes only; keep the original sprite asset GUID.
                    File.WriteAllBytes(path,files[id]);
                    AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
                    var frames=CinematicAssetAuthoring.ImportFrames(path,
                        id==VerdantSurgeAuthoring.Id?"verdant-surge":"b02-"+id);
                    if(frames.Length!=16 || frames.Any(frame=>frame==null ||
                        Mathf.Abs(frame.rect.width-512f)>1f ||
                        Mathf.Abs(frame.rect.height-512f)>1f))
                        throw new InvalidOperationException(
                            "Failed to import 16 equal HD sprite frames for "+id);
                    ConfigureAndroid(path);
                }

                // The original Verdant Surge prefab retains its five existing
                // tracks and their timings, which point to the stable sprite IDs.
                VerdantSurgeAuthoring.Author();

                // Selected authoring lets a new project install just these
                // three Batch 02 skills without importing all eight Batch 02 PNGs.
                SecondBatchSkillAuthoring.AuthorSelected(BatchTwoIds);
                foreach(string id in BatchTwoIds)
                    SecondBatchSkillAuthoring.RefreshAtlasSprites(id);

                VerifyInstallation();
                AssetDatabase.SaveAssets();
            }
            finally { AssetDatabase.Refresh(); }
            Debug.Log("AEVARETH_FOUR_RANGED_SKILLS_IMPORTED: 4x16 HD frames, " +
                "correct enemy hit phases, existing SFX/VFX/Cinemachine preserved.");
            EditorUtility.DisplayDialog("Shooting Animations Installed",
                "All four atlases are connected to their skill prefabs. " +
                "Use the isolated three-monster skill showcase and run " +
                "FourShootingSkillAtlasTests before an Android build.",
                "OK");
        }

        private static Dictionary<string,byte[]> ReadZip(string path)
        {
            var files=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            using(var input=File.OpenRead(path))
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read))
            {
                foreach(string id in SkillIds)
                {
                    var matches=zip.Entries.Where(entry=>
                        string.Equals(entry.FullName,id+".png",
                            StringComparison.Ordinal)).ToArray();
                    if(matches.Length!=1 || matches[0].Length<1000 ||
                        matches[0].Length>25*1024*1024)
                        throw new InvalidOperationException(
                            "Expected one PNG named "+id+".png");
                    byte[] bytes;
                    using(var entry=matches[0].Open())
                    using(var memory=new MemoryStream())
                    {entry.CopyTo(memory);bytes=memory.ToArray();}
                    var preview=new Texture2D(2,2,TextureFormat.RGBA32,false);
                    try
                    {
                        if(!ImageConversion.LoadImage(preview,bytes,false) ||
                            preview.width!=AtlasSize ||
                            preview.height!=AtlasSize ||
                            preview.GetPixel(0,0).a>.12f)
                            throw new InvalidOperationException(
                                "Expected transparent 2048x2048 4x4 atlas: "+id);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(preview); }
                    files.Add(id,bytes);
                }
                if(zip.Entries.Count(entry=>entry.Name.EndsWith(".png",
                    StringComparison.OrdinalIgnoreCase))!=SkillIds.Length)
                    throw new InvalidOperationException(
                        "ZIP must contain exactly four canonical PNG sheets.");
            }
            return files;
        }

        public static void Preflight()
        {
            if(SkillIds.Distinct(StringComparer.Ordinal).Count()!=4 ||
                BatchTwoIds.Except(SecondBatchSkillAuthoring.SkillIds).Any() ||
                OriginalFourContactFrameAuthoring.SkillIds.Intersect(SkillIds).Any())
                throw new InvalidOperationException("Unexpected protected skill in import.");

            foreach(string id in SkillIds)
            {
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    Root+"Prefabs/Skills/"+id+".prefab");
                var skill=BattleSkills.Find(id);
                if(owner==null || skill==null || owner.SkillId!=id ||
                    owner.Artwork==null)
                    throw new InvalidOperationException(
                        "Missing original canonical skill prefab: "+id);
                if(id==VerdantSurgeAuthoring.Id)
                {
                    if(AssetImporter.GetAtPath(VerdantSurgeAuthoring.Sheet)==null)
                        throw new InvalidOperationException(
                            "Missing original Verdant Surge atlas and .meta file.");
                }
                else
                {
                    // Match the existing Batch 02 authoring requirements.
                    var preset=AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(
                        CinematicVfxFoundationAuthoring.Root+"Presets/"+
                        skill.Element+".asset");
                    if(preset==null || preset.ParticleMaterial==null ||
                        preset.ChargeMask==null || preset.DeliveryMask==null ||
                        preset.ImpactMask==null || preset.AftermathMask==null)
                        throw new InvalidOperationException(
                            "Build the cinematic foundation first: "+id);
                }
            }
            foreach(var shape in new[]{"Circle","Ring","Slash","Spark",
                "Cloud","Streak","Sigil"})
                if(CinematicVfxFoundationAuthoring.Sprite(shape)==null)
                    throw new InvalidOperationException(
                        "Missing shared cinematic mask: "+shape);
        }

        private static void ConfigureAndroid(string path)
        {
            var importer=AssetImporter.GetAtPath(path) as TextureImporter;
            if(importer==null)throw new InvalidOperationException(
                "Missing Unity texture importer: "+path);
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Multiple;
            importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Bilinear;
            importer.wrapMode=TextureWrapMode.Clamp;
            importer.maxTextureSize=AtlasSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name="Android",overridden=true,maxTextureSize=AtlasSize,
                format=TextureImporterFormat.ASTC_6x6,compressionQuality=65
            });
            importer.SaveAndReimport();
        }

        public static void VerifyInstallation()
        {
            var verdant=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Root+"Prefabs/Skills/"+VerdantSurgeAuthoring.Id+".prefab");
            if(verdant==null || verdant.AuthoredSequence==null ||
                !verdant.AuthoredSequence.Sprites.Any(track=>
                    track.Anchor==SkillAuthoredSequence.Anchor.Target &&
                    track.Start<=verdant.ContactTime+.01f &&
                    track.End>verdant.ContactTime &&
                    !track.Suppressed))
                throw new InvalidOperationException(
                    "Verdant Surge must play its real target impact frames.");
            foreach(string id in BatchTwoIds)
            {
                SecondBatchSkillAuthoring.Validate(id);
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    Root+"Prefabs/Skills/"+id+".prefab");
                var tracks=owner.AuthoredSequence.Sprites;
                if(tracks.Length!=4 ||
                    tracks.Any(track=>track.Frames.Length!=4) ||
                    tracks[2].Anchor!=SkillAuthoredSequence.Anchor.Target ||
                    tracks[2].Start>owner.ContactTime ||
                    tracks[2].End<=owner.ContactTime ||
                    tracks[2].Suppressed)
                    throw new InvalidOperationException(
                        "Impact frames must visibly hit the opponent: "+id);
            }
        }
    }
}
