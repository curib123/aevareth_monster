using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Read-only audit of the impact sheets reachable from the battle catalog.</summary>
    public static class SkillTextureBudgetAudit
    {
        private const string ImpactRoot = "Assets/_Aevareth_Monster_Realm/Art/VFX/";

        public sealed class Result
        {
            public int SheetCount;
            public int DefaultAndroidCount;
            public int Astc8AndroidCount;
            public int OtherAndroidCount;
            public int ReadableCount;
            public int MipmappedCount;
            public long Rgba32Bytes;
            public long Etc2Rgba8Bytes;
            public long Astc8Bytes;
        }

        [MenuItem("Tools/Aevareth/Skills/Audit Impact Texture Budget")]
        public static void LogBudget()
        {
            Result result = Capture();
            Debug.Log($"Battle catalog reaches {result.SheetCount} impact sheets. Android settings: " +
                $"{result.DefaultAndroidCount} platform default, {result.Astc8AndroidCount} ASTC 8x8, " +
                $"{result.OtherAndroidCount} other overrides; {result.ReadableCount} readable, " +
                $"{result.MipmappedCount} with mipmaps. Source-size base-level texture payload estimates: " +
                $"RGBA32 {MiB(result.Rgba32Bytes):F1} MiB; ETC2 RGBA8 {MiB(result.Etc2Rgba8Bytes):F1} MiB; " +
                $"ASTC 8x8 {MiB(result.Astc8Bytes):F1} MiB. These are format scenarios, not measured memory: " +
                "actual residency, platform selection, downscaling, fallbacks, mipmaps and CPU copies differ. " +
                "Profile an Android build on target hardware before changing texture formats.");
        }

        public static Result Capture()
        {
            if (AssetDatabase.LoadMainAssetAtPath(ElementalSkillAssetBuilder.CatalogPath) == null)
                throw new InvalidOperationException("The authored skill presentation catalog is missing.");

            var result = new Result();
            var sheets = AssetDatabase.GetDependencies(ElementalSkillAssetBuilder.CatalogPath, true)
                .Where(path => path.StartsWith(ImpactRoot, StringComparison.Ordinal) &&
                    path.EndsWith("-impact.png", StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal);
            foreach (string path in sheets)
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing texture importer: " + path);
                importer.GetSourceTextureWidthAndHeight(out int width, out int height);
                if (width <= 0 || height <= 0) throw new InvalidOperationException("Invalid source dimensions: " + path);
                result.SheetCount++;
                if (importer.isReadable) result.ReadableCount++;
                if (importer.mipmapEnabled) result.MipmappedCount++;
                var android = importer.GetPlatformTextureSettings("Android");
                if (!android.overridden) result.DefaultAndroidCount++;
                else if (android.format == TextureImporterFormat.ASTC_8x8) result.Astc8AndroidCount++;
                else result.OtherAndroidCount++;
                result.Rgba32Bytes += (long)width * height * 4;
                result.Etc2Rgba8Bytes += BlockBytes(width, height, 4);
                result.Astc8Bytes += BlockBytes(width, height, 8);
            }
            return result;
        }

        private static long BlockBytes(int width, int height, int blockSize) =>
            ((long)width + blockSize - 1) / blockSize * (((long)height + blockSize - 1) / blockSize) * 16;

        private static double MiB(long bytes) => bytes / (1024.0 * 1024.0);
    }
}
