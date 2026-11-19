using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Read-only walk through a saved course's scenery. The camera is moved across the whole course on the real parallax component (right to
    /// the far end, back to the far start, back to arrival), at the widest and tallest portrait shapes, and at the lowest and highest camera
    /// heights, always starting from the saved arrival view so every layer sits where it was authored. At every step each repeating depth
    /// of scenery must cover the view without a gap, and some picture must reach the top and bottom edges. Nothing is saved.
    /// </summary>
    public static class ExplorationParallaxAudit
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Portrait shapes (width / height) a phone can have, from the standard one to the tallest.</summary>
        public static readonly float[] Aspects = { 9f / 16f, 9f / 19.5f, 9f / 20f, 9f / 21f, 9f / 22.5f, 9f / 24f };

        private sealed class Tile
        {
            public SpriteRenderer Renderer;
            public Vector3 Position;
            public bool Flip;
            public float Factor;
        }

        public static List<ExplorationWorldAudit.Finding> Check(string worldId, GameObject course, float step = 4f)
        {
            var findings = new List<ExplorationWorldAudit.Finding>();
            void Add(string message) => findings.Add(new ExplorationWorldAudit.Finding { World = worldId, Category = "parallax", Message = message });
            var parallax = course.GetComponent<PlatformerParallax>();
            var follow = course.GetComponentInChildren<PlatformerCamera>(true);
            if (parallax == null || follow == null) { Add("the course has no parallax or camera"); return findings; }
            var camera = follow.GetComponent<Camera>();
            var cameraTransform = follow.transform;
            var follower = new SerializedObject(follow);
            Rect bounds = follower.FindProperty("_bounds").rectValue;
            float minimumHalfSpan = follower.FindProperty("_minimumHorizontalHalfSpan").floatValue;
            var layerList = new SerializedObject(parallax).FindProperty("_layers");
            var tiles = new List<Tile>();
            for (int i = 0; i < layerList.arraySize; i++)
            {
                var transform = layerList.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue as Transform;
                var renderer = transform != null ? transform.GetComponent<SpriteRenderer>() : null;
                if (renderer == null || renderer.sprite == null) { Add("a scenery layer has no tile or sprite"); continue; }
                tiles.Add(new Tile { Renderer = renderer, Position = transform.position, Flip = renderer.flipX,
                    Factor = layerList.GetArrayElementAtIndex(i).FindPropertyRelative("Factor").vector2Value.x });
            }
            // A repeating depth is what the parallax component itself repeats: the same picture, layer, order, parent and factor.
            var depths = tiles.GroupBy(t => (t.Renderer.sprite, t.Renderer.sortingLayerID, t.Renderer.sortingOrder, t.Renderer.transform.parent, Mathf.RoundToInt(t.Factor * 1000f)))
                .Where(g => g.Count() >= 2).OrderByDescending(g => g.First().Factor).ThenBy(g => g.First().Renderer.sortingOrder).ToArray();
            if (depths.Length == 0) { Add("the course has no repeating scenery layers"); return findings; }
            var far = depths[0];
            float authoredSize = camera.orthographicSize;
            Vector3 start = cameraTransform.position;
            var reported = new HashSet<string>();

            void Restore()
            {
                foreach (var tile in tiles) { tile.Renderer.transform.position = tile.Position; tile.Renderer.flipX = tile.Flip; }
                cameraTransform.position = start;
                Invoke(parallax, "OnEnable");
            }

            foreach (float aspect in Aspects)
            {
                camera.aspect = aspect;
                float halfHeight = Mathf.Max(authoredSize, minimumHalfSpan > 0f ? minimumHalfSpan / aspect : 0f);
                float halfWidth = halfHeight * aspect;
                float minX = bounds.xMin + halfWidth, maxX = bounds.xMax - halfWidth;
                if (maxX < minX) minX = maxX = (bounds.xMin + bounds.xMax) * .5f;
                float lowY = bounds.yMin + halfHeight, highY = bounds.yMax - halfHeight;
                if (highY < lowY) lowY = highY = (bounds.yMin + bounds.yMax) * .5f;
                float startX = Mathf.Clamp(start.x, minX, maxX), startY = Mathf.Clamp(start.y, lowY, highY);
                // Arrival height, lowest and highest the camera can go.
                foreach (float y in new[] { startY, lowY, highY }.Distinct())
                {
                    Restore();
                    // The follow camera snaps to its constrained start, then the walk begins from there.
                    Move(cameraTransform, parallax, startX, startY, start.z);
                    Move(cameraTransform, parallax, startX, y, start.z);
                    var path = new List<float>();
                    for (float x = startX; x < maxX; x += step) path.Add(x);
                    path.Add(maxX);
                    for (float x = maxX; x > minX; x -= step) path.Add(x);
                    path.Add(minX);
                    for (float x = minX; x < startX; x += step) path.Add(x);
                    path.Add(startX);
                    foreach (float x in path)
                    {
                        Move(cameraTransform, parallax, x, y, start.z);
                        float left = x - halfWidth, right = x + halfWidth, bottom = y - halfHeight, top = y + halfHeight;
                        for (int d = 0; d < depths.Length; d++)
                        {
                            var row = depths[d].Select(t => t.Renderer).OrderBy(r => r.bounds.min.x).ToArray();
                            string where = "x " + x.ToString("0") + ", y " + y.ToString("0.0") + ", shape 9:" + (9f / aspect).ToString("0.#") + ", depth " + d;
                            void Report(string key, string what) { if (reported.Add(key)) Add(what + " at " + where); }
                            if (row[0].bounds.min.x > left + .02f) Report("L" + d + aspect, "scenery ends short of the left edge");
                            if (row[row.Length - 1].bounds.max.x < right - .02f) Report("R" + d + aspect, "scenery ends short of the right edge");
                            for (int i = 1; i < row.Length; i++)
                                if (row[i].bounds.min.x > row[i - 1].bounds.max.x + .02f) Report("G" + d + aspect, "a gap opens between scenery tiles");
                            if (d == 0)
                            {
                                // Some picture must reach each edge: the far painting, or a nearer depth that overlaps it (a canopy).
                                float lowest = depths.Min(g => g.Min(t => t.Renderer.bounds.min.y)), highest = depths.Max(g => g.Max(t => t.Renderer.bounds.max.y));
                                if (lowest > bottom + .02f) Report("B" + aspect + y, "the scenery ends " + (lowest - bottom).ToString("0.00") + " above the bottom edge");
                                if (highest < top - .02f) Report("T" + aspect + y, "the scenery ends " + (top - highest).ToString("0.00") + " below the top edge");
                            }
                        }
                    }
                }
            }
            Restore();
            return findings;
        }

        private static void Move(Transform camera, PlatformerParallax parallax, float x, float y, float z)
        {
            camera.position = new Vector3(x, y, z);
            Invoke(parallax, "LateUpdate");
        }

        private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
    }
}
