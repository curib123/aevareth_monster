using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Finishes the bottom edge of the Middle and Foreground parallax tiles in the worlds after Verdant Reach. Each tile
    /// gains a "Bottom Blend" child (made by tools/artwork/build_parallax_bottom_blends.py from the tile's own bottom rows) that
    /// shares its sorting, colour and material and sits directly under it, so a tall phone or a lowered camera never shows a
    /// hard cut. Existing tiles, terrain, scrolling and layout are untouched. Explicit and idempotent: a second run updates the
    /// same children and never adds another.
    /// </summary>
    public static class PlatformerParallaxBlendAuthoring
    {
        private const string Prefabs = "Assets/_Aevareth_Monster_Realm/Prefabs/";
        /// <summary>Rows by which a blend overlaps its tile; must match OVERLAP in the generator.</summary>
        public const int OverlapRows = 2;

        public static readonly string[] CoursePrefabs = new[]
        {
            Prefabs + "TideglassPlaceholder.prefab", Prefabs + "EmberfallPeaksCourse.prefab", Prefabs + "ZephyrHeightsCourse.prefab",
            Prefabs + "StormforgeReachCourse.prefab", Prefabs + "FrostveilExpanseCourse.prefab", Prefabs + "DawnspireSanctuaryCourse.prefab",
            Prefabs + "UmbralHollowCourse.prefab", Prefabs + "VenomfenMarshCourse.prefab", Prefabs + "AstralReverieCourse.prefab",
        }.Concat(PlatformerWorldSceneAuthoring.AdditionalWorldIds.Select(id =>
            Prefabs + PlatformerWorldArtImport.AdditionalFolder(id).Replace(" ", "") + "Course.prefab")).ToArray();

        /// <summary>The blend sprite for a tile cut from "&lt;id&gt;-environment.png" (Middle or Foreground), or null when its world has none.</summary>
        public static Sprite BlendFor(Sprite tile)
        {
            if (tile == null || (tile.name != "Middle" && tile.name != "Foreground")) return null;
            string path = AssetDatabase.GetAssetPath(tile);
            const string suffix = "-environment.png";
            if (!path.EndsWith(suffix, StringComparison.Ordinal)) return null;
            return AssetDatabase.LoadAssetAtPath<Sprite>(path.Substring(0, path.Length - suffix.Length) + "-" + tile.name.ToLowerInvariant() + "-bottom-blend.png");
        }

        [MenuItem("Tools/Aevareth/Project/Author Parallax Bottom Blends")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string path in CoursePrefabs) AuthorCourse(path);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.PlatformerParallaxBlendAuthoring.ApplyBatch</summary>
        public static void ApplyBatch()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION and no Prefab Mode.");
            Apply();
        }

        private static void AuthorCourse(string path)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var parallax = root.GetComponentInChildren<PlatformerParallax>(true);
                if (parallax == null) throw new InvalidOperationException(path + " has no PlatformerParallax.");
                var layers = new SerializedObject(parallax).FindProperty("_layers");
                bool changed = false;
                for (int i = 0; i < layers.arraySize; i++)
                {
                    var tile = layers.GetArrayElementAtIndex(i).FindPropertyRelative("Transform").objectReferenceValue as Transform;
                    var renderer = tile != null ? tile.GetComponent<SpriteRenderer>() : null;
                    var blend = renderer != null ? BlendFor(renderer.sprite) : null;
                    if (blend == null) continue;
                    changed |= Author(renderer, blend);
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static bool Author(SpriteRenderer tile, Sprite blendSprite)
        {
            var child = tile.transform.Find(PlatformerParallax.BottomBlendName);
            bool created = child == null;
            if (created)
            {
                var go = new GameObject(PlatformerParallax.BottomBlendName, typeof(SpriteRenderer));
                go.layer = tile.gameObject.layer;
                go.transform.SetParent(tile.transform, false);
                child = go.transform;
            }
            var renderer = child.GetComponent<SpriteRenderer>();
            // The blend's pivot is its top centre, so its top edge sits OverlapRows above the tile's bottom edge.
            var position = new Vector3(0f, tile.sprite.bounds.min.y + OverlapRows / tile.sprite.pixelsPerUnit, 0f);
            bool same = !created && renderer.sprite == blendSprite && renderer.sortingLayerID == tile.sortingLayerID &&
                renderer.sortingOrder == tile.sortingOrder && renderer.flipX == tile.flipX && renderer.color == tile.color &&
                renderer.sharedMaterial == tile.sharedMaterial && Vector3.Distance(child.localPosition, position) < .0001f &&
                child.localScale == Vector3.one && child.localRotation == Quaternion.identity;
            if (same) return false;
            renderer.sprite = blendSprite;
            renderer.sortingLayerID = tile.sortingLayerID; renderer.sortingOrder = tile.sortingOrder;
            renderer.flipX = tile.flipX; renderer.color = tile.color; renderer.sharedMaterial = tile.sharedMaterial;
            renderer.maskInteraction = tile.maskInteraction; renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            child.localPosition = position; child.localScale = Vector3.one; child.localRotation = Quaternion.identity;
            return true;
        }
    }
}
