using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// One-click import of the yellow Lightning Strike sprite sheet, skill icons and
    /// four original WAV cues. Install this script in Assets/Editor (or pull main)
    /// BEFORE invoking its Tools menu; the ZIP itself cannot register a Unity menu.
    /// Existing sprite subasset GUIDs are retained when replacing a valid atlas.
    /// </summary>
    public static class ImportLightningStrikeYellowAssets
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Id = "electric-lightning-strike";
        private const string Sheet = Root + "Art/VFX/LightningStrike/lightning-strike-atlas.png";
        private const string Icon = Root + "Art/UI/Generated/Icons/Skills/rune_electric-lightning-strike.png";
        private const string SmallIcon = Root + "Art/UI/Generated/Icons/Skills/rune_electric-lightning-strike-small.png";
        private const string AudioRoot = Root + "Audio/Skills/V2/";
        private const string Prefab = Root + "Prefabs/Skills/electric-lightning-strike.prefab";
        private static readonly string[] Phases = { "charge", "release", "impact", "recovery" };

        [MenuItem("Tools/Aevareth/Skills/Import Yellow Lightning Strike ZIP", false, 342)]
        public static void ImportZip()
        {
            string zipPath = EditorUtility.OpenFilePanel("Choose Yellow Lightning Strike ZIP", "", "zip");
            if (string.IsNullOrEmpty(zipPath)) return;

            // Verify the complete ZIP before changing any project files.
            var fileNames = new List<string> { Sheet, Icon, SmallIcon };
            fileNames.AddRange(Phases.Select(p => AudioRoot + Id + "-" + p + ".wav"));
            var payload = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            using (var file = File.OpenRead(zipPath))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                foreach (string name in fileNames)
                {
                    var matches = archive.Entries.Where(e =>
                        string.Equals(e.FullName.Replace('\\', '/'), name, StringComparison.Ordinal)).ToArray();
                    if (matches.Length != 1 || matches[0].Length < 100 || matches[0].Length > 16 * 1024 * 1024)
                        throw new InvalidOperationException("Missing or invalid ZIP entry: " + name);
                    using (var input = matches[0].Open())
                    using (var bytes = new MemoryStream())
                    {
                        input.CopyTo(bytes);
                        payload.Add(name, bytes.ToArray());
                    }
                }
            }
            ValidatePng(payload[Sheet], 2048);
            ValidatePng(payload[Icon], 512);
            ValidatePng(payload[SmallIcon], 256);
            foreach (string phase in Phases) ValidateWav(payload[AudioRoot + Id + "-" + phase + ".wav"]);

            if (!EditorUtility.DisplayDialog("Import Yellow Lightning Strike?",
                "Install 16 yellow animation frames, two skill icons and four WAV sound effects. " +
                "Existing .meta GUIDs are preserved. If the Lightning Strike skill prefab " +
                "already exists, update its audio and artwork references; this does not add a new battle rule.",
                "Import Assets", "Cancel")) return;

            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            var backups = new Dictionary<string, byte[]>();
            foreach (string name in fileNames)
            {
                string path = Path.Combine(projectRoot, name.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(path)) backups.Add(name, File.ReadAllBytes(path));
            }
            try
            {
                foreach (var pair in payload)
                {
                    string path = Path.Combine(projectRoot, pair.Key.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, pair.Value); // Preserve .meta files and their GUIDs.
                    AssetDatabase.ImportAsset(pair.Key, ImportAssetOptions.ForceSynchronousImport);
                }
                ConfigureSprite(Sheet, true, 2048);
                ConfigureSprite(Icon, false, 512);
                ConfigureSprite(SmallIcon, false, 256);
                Sprite[] frames = CinematicAssetAuthoring.ImportFrames(Sheet, "lightning-strike");
                if (frames.Length != 16 || frames.Take(12).Any(s => s == null) || frames.Where(s => s != null).Any(s =>
                    Mathf.Abs(s.rect.width - 512f) > 1f || Mathf.Abs(s.rect.height - 512f) > 1f))
                    throw new InvalidOperationException("Expected all twelve buildup and bolt sprites in 512px cells.");

                bool prefabUpdated = UpdateExistingPrefab(frames);
                AssetDatabase.SaveAssets();
                Debug.Log("LIGHTNING_STRIKE_YELLOW_IMPORT_OK: 16 frames, two icons, 4 SFX; prefab wired=" + prefabUpdated);
                EditorUtility.DisplayDialog("Lightning Strike Assets Imported",
                    prefabUpdated
                        ? "Bolt sprites, icons and 4 SFX installed and bound to the existing Lightning Strike prefab."
                        : "Bolt sprites, icons and 4 SFX installed. The new skill is not yet registered, " +
                          "and no Lightning Strike prefab exists. Use your skill authoring workflow to add it to combat.",
                    "OK");
            }
            catch
            {
                foreach (string name in fileNames)
                {
                    string path = Path.Combine(projectRoot, name.Replace('/', Path.DirectorySeparatorChar));
                    if (backups.TryGetValue(name, out byte[] previous)) File.WriteAllBytes(path, previous);
                    else if (File.Exists(path)) File.Delete(path);
                    AssetDatabase.ImportAsset(name, ImportAssetOptions.ForceSynchronousImport);
                }
                throw;
            }
        }

        private static void ValidatePng(byte[] bytes, int size)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(image, bytes, false) ||
                    image.width != size || image.height != size || image.GetPixel(0, 0).a > .12f)
                    throw new InvalidOperationException("Expected transparent " + size + "x" + size + " PNG.");
            }
            finally { Object.DestroyImmediate(image); }
        }

        private static void ValidateWav(byte[] bytes)
        {
            if (bytes.Length < 44 || bytes[0] != 'R' || bytes[1] != 'I' ||
                bytes[2] != 'F' || bytes[3] != 'F' || bytes[8] != 'W' ||
                bytes[9] != 'A' || bytes[10] != 'V' || bytes[11] != 'E')
                throw new InvalidOperationException("Invalid WAV clip in Lightning Strike ZIP.");
        }

        private static void ConfigureSprite(string path, bool multiple, int maxSize)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing texture importer: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = multiple ? SpriteImportMode.Multiple : SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.spritePixelsPerUnit = multiple ? 1 : 100;
            importer.maxTextureSize = maxSize;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = maxSize,
                format = TextureImporterFormat.ASTC_6x6, compressionQuality = 65
            });
            importer.SaveAndReimport();
        }

        private static bool UpdateExistingPrefab(Sprite[] frames)
        {
            // Do not silently modify the fixed eight-skill catalog or monster learnsets.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefab) == null) return false;
            GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var view = root.GetComponent<BattleSkillPresentation>();
                if (view == null || view.SkillId != Id)
                    throw new InvalidOperationException("Lightning Strike prefab has an unexpected skill ID.");
                var serialized = new SerializedObject(view);
                serialized.FindProperty("_artwork").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(Icon);
                var cues = serialized.FindProperty("_cues");
                cues.arraySize = 4;
                for (int i = 0; i < 3; i++)
                    cues.GetArrayElementAtIndex(i).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + Id + "-" + Phases[i] + ".wav");
                // No new block audio supplied; preserve the existing block clip if present.
                serialized.FindProperty("_recoveryCue").objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<AudioClip>(AudioRoot + Id + "-recovery.wav");
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var sequence = view.AuthoredSequence;
                if (sequence != null)
                {
                    foreach (var track in sequence.Sprites)
                    {
                        if (track.Image == null || track.Suppressed) continue;
                        if (track.Frames.Length == 16) track.Frames = frames;
                    }
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null)
                    throw new InvalidOperationException("Unable to save the Lightning Strike prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            return true;
        }
    }
}
