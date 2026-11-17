using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Editor
{
    public static class AdventureArtworkImport
    {
        public const string Folder = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/Adventure/";
        public static readonly string[] Characters = { "elowen", "torren", "sivren" };
        public static readonly string[] Frames = { "Idle", "Blink", "Talk", "React", "Walk0", "Walk1", "Walk2", "Walk3", "Portrait", "Speaking", "Concerned", "Happy" };

        public static void Import()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string path in Directory.GetFiles(Folder, "*.png"))
            {
                string asset = path.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(asset);
                bool character = Characters.Contains(Path.GetFileNameWithoutExtension(path));
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 100;
                importer.mipmapEnabled = false; importer.isReadable = false;
                importer.alphaIsTransparency = true; importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp; importer.maxTextureSize = character ? 2048 : 1024;
                var android = importer.GetPlatformTextureSettings("Android"); android.overridden = true;
                android.maxTextureSize = character ? 2048 : 1024; android.format = TextureImporterFormat.ASTC_6x6;
                importer.SetPlatformTextureSettings(android);
                var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException(path);
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
                var existing = provider.GetSpriteRects().ToDictionary(r => r.name);
                var rects = new List<SpriteRect>();
                void Add(string name, Rect rect, Vector2 pivot)
                {
                    rects.Add(new SpriteRect { name = name, rect = rect, pivot = pivot, alignment = SpriteAlignment.Custom,
                        spriteID = existing.TryGetValue(name, out var old) ? old.spriteID : GUID.Generate() });
                }
                if (character)
                {
                    for (int i = 0; i < Frames.Length; i++)
                    {
                        int col = i % 4, row = i / 4;
                        var cell = new RectInt(col * source.width / 4, (2 - row) * source.height / 3,
                            source.width / 4, source.height / 3);
                        Rect tight = OpaqueBounds(source, cell);
                        Add(Frames[i], tight, new Vector2(.5f, row == 2 ? .5f : 0));
                    }
                }
                else if (Path.GetFileNameWithoutExtension(path) == "forest-earth")
                {
                    Add("Cap", new Rect(0, source.height * .82f, source.width, source.height * .18f), new Vector2(.5f, 1));
                    Add("Fill", new Rect(0, 0, source.width, source.height * .82f), new Vector2(.5f, 0));
                }
                else Add("Discovery", OpaqueBounds(source, new RectInt(0, 0, source.width, source.height)), new Vector2(.5f, 0));
                UnityEngine.Object.DestroyImmediate(source);
                provider.SetSpriteRects(rects.ToArray());
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToArray());
                provider.Apply(); importer.SaveAndReimport();
            }
        }

        private static Rect OpaqueBounds(Texture2D texture, RectInt cell)
        {
            var pixels = texture.GetPixels32();
            int left = cell.xMax, right = cell.xMin, bottom = cell.yMax, top = cell.yMin;
            for (int y = cell.yMin; y < cell.yMax; y++)
                for (int x = cell.xMin; x < cell.xMax; x++)
                    if (pixels[y * texture.width + x].a >= 96)
                    { left = Math.Min(left, x); right = Math.Max(right, x); bottom = Math.Min(bottom, y); top = Math.Max(top, y); }
            if (right <= left || top <= bottom) throw new InvalidOperationException("Empty generated sprite cell.");
            return new Rect(left, bottom, right - left + 1, top - bottom + 1);
        }
    }
}
