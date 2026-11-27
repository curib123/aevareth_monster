using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class MonsterStageSizingAuthoring
    {
        [MenuItem("Tools/Aevareth/Monsters/Bake Battle Final Form Sizes")]
        public static void BakeBattleFinalFormSizes()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var policy = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(PolicyPath);
            if (policy == null || EditorUtility.IsDirty(policy))
                throw new InvalidOperationException("Battle sizing requires the saved, clean monster sizing policy.");
            MeasureBattleFinalForms(policy);
            if (!policy.IsValid(out string error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(policy);
            AssetDatabase.SaveAssetIfDirty(policy);
            Debug.Log($"BATTLE_FINAL_FORM_SIZES: measured {policy.BattleFinalForms.Length} registered sprites.");
        }

        internal static void MeasureBattleFinalForms(MonsterStageSizing policy)
        {
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var sprites = policy.Forms.Where(form => form.Stage == MonsterGrowth.MaxEvolutionStage)
                .Select(form => form.Sprite).Distinct().OrderBy(sprite => AssetDatabase.GetAssetPath(sprite), StringComparer.Ordinal)
                .ThenBy(sprite => sprite.name, StringComparer.Ordinal);
            var measures = sprites.Select(sprite => MeasureBattleSilhouette(sprite, factories)).ToArray();
            if (measures.Length == 0) throw new InvalidOperationException("The sizing policy has no registered final forms.");
            policy.BattleFinalForms = measures;
            policy.InvalidateCache();
        }

        private static MonsterStageSizing.BattleFinalFormMeasure MeasureBattleSilhouette(Sprite sprite, SpriteDataProviderFactories factories)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path), false)) throw new IOException("Could not decode " + path);
                Rect sourceRect = new Rect(0f, 0f, source.width, source.height);
                if (importer.spriteImportMode == SpriteImportMode.Multiple)
                {
                    var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                    provider.InitSpriteEditorDataProvider();
                    sourceRect = provider.GetSpriteRects().Single(entry => entry.name == sprite.name).rect;
                }
                int left = Mathf.RoundToInt(sourceRect.xMin), right = Mathf.RoundToInt(sourceRect.xMax);
                int bottom = Mathf.RoundToInt(sourceRect.yMin), top = Mathf.RoundToInt(sourceRect.yMax);
                if (left < 0 || bottom < 0 || right > source.width || top > source.height || left >= right || bottom >= top)
                    throw new InvalidDataException("Invalid source sprite rectangle for " + path + "/" + sprite.name);

                var pixels = source.GetPixels32();
                var rows = new long[top - bottom];
                var columns = new long[right - left];
                long total = 0;
                for (int y = bottom; y < top; y++)
                {
                    long row = 0;
                    for (int x = left; x < right; x++)
                    {
                        int alpha = pixels[y * source.width + x].a;
                        row += alpha;
                        columns[x - left] += alpha;
                    }
                    rows[y - bottom] = row;
                    total += row;
                }
                if (total == 0) throw new InvalidDataException("Empty battle sprite: " + path + "/" + sprite.name);
                Vector2Int coreY = CentralMassInterval(rows, total);
                Vector2Int coreX = CentralMassInterval(columns, total);

                // Convert source pixels to imported sprite units before normalizing. This also
                // handles downscaled imports and sheets whose sprites occupy different rectangles.
                Vector2 size = sprite.rect.size;
                double unit = Math.Max(size.x, size.y);
                double xScale = size.x / sourceRect.width, yScale = size.y / sourceRect.height;
                double areaLength = Math.Sqrt(total / 255.0 * xScale * yScale) / unit;
                double coreHeight = (coreY.y - coreY.x) * yScale / unit;
                return new MonsterStageSizing.BattleFinalFormMeasure
                {
                    Sprite = sprite,
                    OpticalSpan = (float)(Math.Pow(areaLength, .7) * Math.Pow(coreHeight, .3)),
                    CoreX = new Vector2(coreX.x / (float)columns.Length, coreX.y / (float)columns.Length)
                };
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        // Trim less than 5% of the alpha mass from each end; retain the full quantile pixels.
        private static Vector2Int CentralMassInterval(long[] bins, long total)
        {
            int low = 0, high = bins.Length - 1;
            long tail = 0;
            while ((tail + bins[low]) * 20 < total) tail += bins[low++];
            tail = 0;
            while ((tail + bins[high]) * 20 < total) tail += bins[high--];
            return new Vector2Int(low, high + 1);
        }
    }
}
