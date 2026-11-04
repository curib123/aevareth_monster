using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerParallaxCoverageTests
    {
        [Test]
        public void VerdantPrefabHasThreeAuthoredDepthsUsingExistingScenery()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var parallax = new SerializedObject(prefab.GetComponent<PlatformerParallax>());
            var layers = parallax.FindProperty("_layers");
            var groups = new[] { "Distant Valley", "Midground Foliage", "Forest Canopy" };
            var factors = new[] { .8f, .55f, .3f };
            for (int group = 0; group < groups.Length; group++)
            {
                var entries = Enumerable.Range(0, layers.arraySize).Select(i => layers.GetArrayElementAtIndex(i))
                    .Where(p => ((Transform)p.FindPropertyRelative("Transform").objectReferenceValue).name.StartsWith(groups[group]) || ((Transform)p.FindPropertyRelative("Transform").objectReferenceValue).name.StartsWith("Regional " + groups[group])).ToArray();
                Assert.That(entries.Length, Is.GreaterThanOrEqualTo(3), groups[group]);
                foreach (var entry in entries)
                    Assert.That(entry.FindPropertyRelative("Factor").vector2Value.x, Is.EqualTo(factors[group]).Within(.001f));
            }
            var mid = prefab.transform.Find("Midground Foliage").GetComponent<SpriteRenderer>();
            Assert.That(mid.sprite, Is.EqualTo(prefab.transform.Find("Forest Canopy").GetComponent<SpriteRenderer>().sprite));
            Assert.That(mid.sortingOrder, Is.GreaterThan(prefab.transform.Find("Distant Valley").GetComponent<SpriteRenderer>().sortingOrder));
            Assert.That(mid.sortingOrder, Is.LessThan(prefab.transform.Find("Forest Canopy").GetComponent<SpriteRenderer>().sortingOrder));
        }

        [Test]
        public void VerdantPrefabCoversThePortraitViewportThroughoutTheCourse()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            Assert.That(prefab, Is.Not.Null);
            var course = Object.Instantiate(prefab);
            try
            {
                var parallax = course.GetComponent<PlatformerParallax>();
                var camera = course.GetComponentInChildren<PlatformerCamera>(true).transform;
                var renderers = course.GetComponentsInChildren<SpriteRenderer>(true);
                Set(parallax, "_camera", camera);
                Invoke(parallax, "OnEnable");
                foreach (var position in new[] { new Vector2(0f, 0f), new Vector2(40f, 3f), new Vector2(120f, 0f),
                             new Vector2(220f, 3f), new Vector2(278f, 0f), new Vector2(-3f, 3f), new Vector2(-27f, 0f), new Vector2(-160f, 3f), new Vector2(-282f, 0f) })
                {
                    float x = position.x;
                    camera.position = new Vector3(x, position.y, camera.position.z);
                    Invoke(parallax, "LateUpdate");
                    foreach (string name in new[] { "Distant Valley", "Midground Foliage", "Forest Canopy" })
                    {
                        var tiles = renderers.Where(r => (r.name.StartsWith(name) || r.name.StartsWith("Regional " + name))).OrderBy(r => r.bounds.center.x).ToArray();
                        Assert.That(tiles.Length, Is.GreaterThanOrEqualTo(3), name);
                        Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(x - 3.1f), name + " left edge at " + x);
                        Assert.That(tiles[tiles.Length - 1].bounds.max.x, Is.GreaterThanOrEqualTo(x + 3.1f), name + " right edge at " + x);
                        for (int i = 0; i < tiles.Length - 1; i++)
                        {
                            Assert.That(tiles[i + 1].bounds.min.x, Is.EqualTo(tiles[i].bounds.max.x).Within(.002f), name + " gap at " + x);
                            Assert.That(tiles[i + 1].flipX, Is.Not.EqualTo(tiles[i].flipX), name + " mirrored seam at " + x);
                        }
                        if (name == "Distant Valley")
                        {
                            Assert.That(tiles[0].bounds.min.y, Is.LessThanOrEqualTo(camera.position.y - 5.5f), "background bottom at " + x);
                            Assert.That(tiles[0].bounds.max.y, Is.GreaterThanOrEqualTo(camera.position.y + 5.5f), "background top at " + x);
                        }
                    }
                }
                Invoke(parallax, "OnEnable");
                camera.position += Vector3.right * 70f;
                Invoke(parallax, "LateUpdate");
                var valley = renderers.Where(r => (r.name.StartsWith("Distant Valley") || r.name.StartsWith("Regional Distant Valley"))).ToArray();
                Assert.That(valley.Min(r => r.bounds.min.x), Is.LessThan(camera.position.x - 3.1f));
                Assert.That(valley.Max(r => r.bounds.max.x), Is.GreaterThan(camera.position.x + 3.1f));
            }
            finally { Object.DestroyImmediate(course); }
        }

        [Test]
        public void RepeatedMirroredSceneryCoversTheCameraAfterLongAndReverseTravel()
        {
            var root = new GameObject("Course");
            var camera = new GameObject("Camera");
            var texture = new Texture2D(16, 16);
            var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(.5f, .5f), 8f);
            var renderers = new SpriteRenderer[3];
            try
            {
                root.SetActive(false);
                var parallax = root.AddComponent<PlatformerParallax>();
                var layers = new PlatformerParallax.Layer[renderers.Length];
                for (int i = 0; i < renderers.Length; i++)
                {
                    var tile = new GameObject("Tile " + i);
                    tile.transform.SetParent(root.transform);
                    tile.transform.localPosition = new Vector3(i * 2f, 0f, 0f);
                    renderers[i] = tile.AddComponent<SpriteRenderer>();
                    renderers[i].sprite = sprite;
                    renderers[i].flipX = i % 2 != 0;
                    layers[i] = new PlatformerParallax.Layer { Transform = tile.transform, Factor = new Vector2(.5f, .25f) };
                }
                Set(parallax, "_camera", camera.transform);
                Set(parallax, "_layers", layers);
                Invoke(parallax, "OnEnable");
                foreach (float x in new[] { 0f, 5f, 113f, -127f, 2f })
                {
                    camera.transform.position = new Vector3(x, 4f, -10f);
                    Invoke(parallax, "LateUpdate");
                    var ordered = renderers.OrderBy(r => r.bounds.center.x).ToArray();
                    Assert.That(ordered[0].bounds.min.x, Is.LessThanOrEqualTo(x - .8f), "left edge at " + x);
                    Assert.That(ordered[2].bounds.max.x, Is.GreaterThanOrEqualTo(x + .8f), "right edge at " + x);
                    for (int i = 0; i < ordered.Length - 1; i++)
                    {
                        Assert.That(ordered[i + 1].bounds.min.x, Is.EqualTo(ordered[i].bounds.max.x).Within(.001f), "gap at " + x);
                        Assert.That(ordered[i + 1].flipX, Is.Not.EqualTo(ordered[i].flipX), "mirrored seam at " + x);
                    }
                    Assert.That(ordered[0].transform.position.y, Is.EqualTo(1f).Within(.001f));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(camera);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
            }
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    }
}
