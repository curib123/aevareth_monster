using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Imports only the two avatar atlases and bakes exact silhouettes without changing image pixels.</summary>
    internal static class ExplorationAvatarBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Art/UI/Adventure/";
        private sealed class AtlasData
        {
            public Texture2D Texture;
            public ExplorationAvatarFrame[] Frames;
            public float SourceHeight;
        }
        private sealed class Silhouette
        {
            public readonly List<Vector2> Pixels = new List<Vector2>();
            public int Left = int.MaxValue, Bottom = int.MaxValue, Right, Top;
            public Vector2 Center => new Vector2((Left + Right) * 0.5f, (Bottom + Top) * 0.5f);
        }
        private static readonly Dictionary<string, AtlasData> Cache = new Dictionary<string, AtlasData>();

        internal static ExplorationAvatarView Build(Transform parent, string name, Vector2 position, float height = 180f)
        {
            RectTransform ground = CreateRect(name, parent);
            AdventureUiBuilder.Place(ground, position.x, position.y, 1f, 1f);
            Image portrait = CreateImage("Exploration Avatar Portrait", ground, null);
            portrait.raycastTarget = false;
            return Attach(ground, portrait, height);
        }

        internal static ExplorationAvatarView Attach(RectTransform groundRoot, Image portrait, float height = 180f)
        {
            AtlasData male = LoadAtlas(Root + "V2/wanderer-directions-atlas.png");
            AtlasData female = LoadAtlas(Root + "V2/wayfarer-directions-atlas.png");
            Sprite maleFallback = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Reference/chibi-map-wanderer.png");
            Sprite femaleFallback = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Reference/chibi-map-wayfarer.png");
            ExplorationAvatarView view = groundRoot.GetComponent<ExplorationAvatarView>();
            if (view == null) view = groundRoot.gameObject.AddComponent<ExplorationAvatarView>();
            portrait.sprite = maleFallback;
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            view.ConfigureAssets(portrait, male?.Texture, male?.Frames, male?.SourceHeight ?? 250f,
                female?.Texture, female?.Frames, female?.SourceHeight ?? 250f, maleFallback, femaleFallback, height);
            return view;
        }

        private static AtlasData LoadAtlas(string path)
        {
            if (Cache.TryGetValue(path, out AtlasData cached) && cached.Texture != null) return cached;
            if (!File.Exists(path)) return null;
            AssetDatabase.ImportAsset(path);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Cannot import directional avatar atlas: " + path);
            bool compatibleType = importer.textureType == TextureImporterType.Default ||
                importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Multiple;
            bool changed = !compatibleType || importer.mipmapEnabled ||
                importer.isReadable || !importer.alphaIsTransparency || importer.maxTextureSize != 2048 ||
                importer.textureCompression != TextureImporterCompression.Uncompressed || importer.filterMode != FilterMode.Bilinear;
            if (changed)
            {
                if (!compatibleType) importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.alphaIsTransparency = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                if (!decoded.LoadImage(File.ReadAllBytes(path), false))
                    throw new InvalidOperationException("Cannot decode avatar source alpha: " + path);
                List<Silhouette> silhouettes = FindSilhouettes(decoded.GetPixels32(), decoded.width, decoded.height);
                if (silhouettes.Count != 24)
                    throw new InvalidOperationException("Directional atlas must contain 24 separate complete poses: " + path + " (found " + silhouettes.Count + ")");
                var frames = new ExplorationAvatarFrame[24];
                float sourceHeight = 0f;
                for (int row = 0; row < 4; row++)
                {
                    Silhouette[] poses = silhouettes.Where(shape => Mathf.Clamp(3 - (int)(shape.Center.y / (decoded.height / 4f)), 0, 3) == row)
                        .OrderBy(shape => shape.Center.x).ToArray();
                    if (poses.Length != 6) throw new InvalidOperationException("Every avatar direction needs six poses: " + path);
                    for (int column = 0; column < poses.Length; column++)
                    {
                        Silhouette shape = poses[column];
                        Rect rect = Rect.MinMaxRect(Mathf.Max(0, shape.Left - 2), Mathf.Max(0, shape.Bottom - 2),
                            Mathf.Min(decoded.width, shape.Right + 3), Mathf.Min(decoded.height, shape.Top + 3));
                        float soleBand = shape.Bottom + (shape.Top - shape.Bottom) * 0.12f;
                        Vector2[] soles = shape.Pixels.Where(point => point.y <= soleBand).ToArray();
                        float footX = (soles.Min(point => point.x) + soles.Max(point => point.x)) * 0.5f;
                        Vector2 foot = new Vector2(footX, shape.Bottom);
                        List<Vector2> hull = ConvexHull(shape.Pixels);
                        Vector2 center = shape.Center;
                        Vector2[] outline = hull.Select(point =>
                        {
                            Vector2 expanded = point + (point - center).normalized * 1.4f;
                            return new Vector2(Mathf.Clamp(expanded.x - rect.x, 0.01f, rect.width - 0.01f),
                                Mathf.Clamp(expanded.y - rect.y, 0.01f, rect.height - 0.01f));
                        }).ToArray();
                        frames[row * 6 + column] = new ExplorationAvatarFrame
                        {
                            Pixels = rect,
                            Pivot = new Vector2((foot.x - rect.x) / rect.width, (foot.y - rect.y) / rect.height),
                            Outline = outline
                        };
                        if (row == 0 && column == 0) sourceHeight = shape.Top - shape.Bottom + 1f;
                    }
                }
                var data = new AtlasData { Texture = atlas, Frames = frames, SourceHeight = sourceHeight };
                Cache[path] = data;
                return data;
            }
            finally { UnityEngine.Object.DestroyImmediate(decoded); }
        }

        private static List<Silhouette> FindSilhouettes(Color32[] pixels, int width, int height)
        {
            var visited = new bool[pixels.Length];
            var queue = new Queue<int>();
            var result = new List<Silhouette>();
            for (int seed = 0; seed < pixels.Length; seed++)
            {
                if (visited[seed] || pixels[seed].a < 32) continue;
                var shape = new Silhouette();
                visited[seed] = true;
                queue.Enqueue(seed);
                while (queue.Count > 0)
                {
                    int pixel = queue.Dequeue(), x = pixel % width, y = pixel / width;
                    shape.Pixels.Add(new Vector2(x + 0.5f, y + 0.5f));
                    shape.Left = Mathf.Min(shape.Left, x); shape.Right = Mathf.Max(shape.Right, x);
                    shape.Bottom = Mathf.Min(shape.Bottom, y); shape.Top = Mathf.Max(shape.Top, y);
                    if (x > 0) Add(pixel - 1);
                    if (x + 1 < width) Add(pixel + 1);
                    if (y > 0) Add(pixel - width);
                    if (y + 1 < height) Add(pixel + width);
                }
                if (shape.Pixels.Count > 1500) result.Add(shape);

                void Add(int index)
                {
                    if (visited[index] || pixels[index].a < 32) return;
                    visited[index] = true;
                    queue.Enqueue(index);
                }
            }
            return result;
        }

        private static List<Vector2> ConvexHull(List<Vector2> points)
        {
            Vector2[] sorted = points.OrderBy(point => point.x).ThenBy(point => point.y).ToArray();
            var hull = new List<Vector2>();
            foreach (Vector2 point in sorted)
            {
                while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            int lower = hull.Count;
            for (int i = sorted.Length - 2; i >= 0; i--)
            {
                Vector2 point = sorted[i];
                while (hull.Count > lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], point) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(point);
            }
            if (hull.Count > 1) hull.RemoveAt(hull.Count - 1);
            return hull;
        }

        private static float Cross(Vector2 origin, Vector2 first, Vector2 second) =>
            (first.x - origin.x) * (second.y - origin.y) - (first.y - origin.y) * (second.x - origin.x);
    }
}
