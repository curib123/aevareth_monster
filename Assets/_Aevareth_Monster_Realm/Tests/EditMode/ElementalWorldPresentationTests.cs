using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalWorldPresentationTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static IEnumerable<string> SelectedWorlds
        {
            get
            {
                string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
                return RealmAdventureContent.WorldIds.Skip(1).Where(id => string.IsNullOrEmpty(selected) || selected == id);
            }
        }

        [TestCaseSource(nameof(SelectedWorlds))]
        public void WorldOwnsThreeUniqueAuthoredDepthsAndMobileSizedArt(string id)
        {
            var map = Map(id);var prefab = Course(map);RequireUpgraded(prefab, id);
            var data = new SerializedObject(prefab.GetComponent<PlatformerParallax>());
            var layers = data.FindProperty("_layers");Assert.That(layers.arraySize, Is.EqualTo(9));
            Assert.That(data.FindProperty("_camera").objectReferenceValue, Is.EqualTo(prefab.GetComponent<PlatformerAdventureView>().CourseCamera.transform));
            string directory = Root + "Art/Worlds/Platformer/" + map.DisplayName + "/";
            foreach (string suffix in new[] { "environment", "kit", "cast" })
            {
                string path = directory + id + "-" + suffix + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Multiple), path);
                Assert.That(importer.maxTextureSize, Is.LessThanOrEqualTo(2048), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
                Assert.That(importer.isReadable, Is.False, path);
                var android = importer.GetPlatformTextureSettings("Android");
                Assert.That(android.overridden, Is.True, path);
                Assert.That(android.maxTextureSize, Is.LessThanOrEqualTo(2048), path);
                Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_6x6), path);
                Assert.That(AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count(), Is.EqualTo(suffix == "environment" ? 3 : 8), path);
            }
            string[] depths = { "Far", "Middle", "Foreground" };float[] factors = { .86f, .58f, .25f };
            var artwork = new HashSet<Sprite>();
            for (int depth = 0; depth < depths.Length; depth++)
            {
                var group = prefab.transform.Find("Elemental Presentation/" + depths[depth] + " Parallax");
                Assert.That(group, Is.Not.Null, depths[depth]);
                // A "Bottom Blend" child is a companion of its tile (it finishes the tile's bottom edge), not a fourth tile.
                var tiles = group.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.name != PlatformerParallax.BottomBlendName).ToArray();
                Assert.That(tiles.Length, Is.EqualTo(3));Assert.That(artwork.Add(tiles[0].sprite), Is.True);
                foreach (var tile in tiles)
                {
                    Assert.That(tile.sprite, Is.EqualTo(tiles[0].sprite));
                    Assert.That(tile.sprite.name, Is.EqualTo(depths[depth]));
                    Assert.That(AssetDatabase.GetAssetPath(tile.sprite), Is.EqualTo(directory + id + (depth == 0 ? "-far.png" : "-environment.png")));
                    var saved = Enumerable.Range(0, layers.arraySize).Select(layers.GetArrayElementAtIndex)
                        .Single(item => item.FindPropertyRelative("Transform").objectReferenceValue == tile.transform);
                    Assert.That(saved.FindPropertyRelative("Factor").vector2Value.x, Is.EqualTo(factors[depth]).Within(.001f));
                    if (depth == 2) Assert.That(saved.FindPropertyRelative("Factor").vector2Value.y, Is.Zero, id + " foreground stays on the ground when the camera rises.");
                }
            }
        }

        [TestCaseSource(nameof(SelectedWorlds))]
        public void EveryDepthRepeatsWithoutGapsDuringLongReverseTravelAndVerticalMovement(string id)
        {
            var prefab = Course(Map(id));RequireUpgraded(prefab, id);
            var course = Object.Instantiate(prefab);
            try
            {
                var parallax = course.GetComponent<PlatformerParallax>();var camera = course.GetComponent<PlatformerAdventureView>().CourseCamera;
                camera.aspect = 9f / 16f;
                typeof(PlatformerParallax).GetMethod("OnEnable", Private).Invoke(parallax, null);
                foreach (var position in new[] { new Vector2(0f, 4f), new Vector2(500f, 7f), new Vector2(-1000f, 4f), new Vector2(12000f, 7f), new Vector2(-12000f, 4f), new Vector2(0f, 4f) })
                {
                    camera.transform.position = new Vector3(position.x, position.y, -10f);
                    typeof(PlatformerParallax).GetMethod("LateUpdate", Private).Invoke(parallax, null);
                    foreach (string depth in new[] { "Far", "Middle", "Foreground" })
                    {
                        var tiles = course.transform.Find("Elemental Presentation/" + depth + " Parallax").GetComponentsInChildren<SpriteRenderer>(true)
                            .Where(renderer => renderer.name != PlatformerParallax.BottomBlendName).OrderBy(renderer => renderer.bounds.center.x).ToArray();
                        float halfWidth = camera.orthographicSize * camera.aspect;
                        Assert.That(tiles[0].bounds.min.x, Is.LessThanOrEqualTo(position.x - halfWidth), id + "/" + depth);
                        Assert.That(tiles[2].bounds.max.x, Is.GreaterThanOrEqualTo(position.x + halfWidth), id + "/" + depth);
                        for (int i = 0; i < 2; i++)
                        {
                            Assert.That(tiles[i + 1].bounds.min.x, Is.EqualTo(tiles[i].bounds.max.x).Within(.02f), depth + " seam");
                            Assert.That(tiles[i + 1].flipX, Is.Not.EqualTo(tiles[i].flipX), depth + " mirrored seam");
                        }
                        if (depth == "Far")
                        {
                            Assert.That(tiles[0].bounds.min.y, Is.LessThanOrEqualTo(position.y - camera.orthographicSize), depth + " lower edge");
                            Assert.That(tiles[0].bounds.max.y, Is.GreaterThanOrEqualTo(position.y + camera.orthographicSize), depth + " upper edge");
                        }
                        else Assert.That(tiles[0].bounds.max.y, Is.GreaterThan(position.y - camera.orthographicSize), depth + " remains visible in portrait");
                    }
                }
            }
            finally { Object.DestroyImmediate(course); }
        }

        [TestCaseSource(nameof(SelectedWorlds))]
        public void OptionalDiscoveriesIncreaseAndHiddenLegendaryHasAReachableSupportedAlcove(string id)
        {
            var map = Map(id);var course = Course(map);RequireUpgraded(course, id);
            int index = Array.IndexOf(RealmAdventureContent.WorldIds, id) - 1;
            var root = course.transform.Find("Elemental Presentation");
            var branches = root.GetComponentsInChildren<Transform>(true).Where(item => item.name.StartsWith("Discovery - ", StringComparison.Ordinal)).ToArray();
            Assert.That(branches.Length, Is.EqualTo(4 + 2 * index), id);
            var secret = map.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(id));
            var hidden = secret.Legendary ? root.GetComponentsInChildren<Transform>(true)
                .Single(item => item.name == "Hidden Refuge - " + secret.Id) : null;
            foreach (var branch in branches.Concat(hidden != null ? new[] { hidden } : Array.Empty<Transform>()))
            {
                string location = branch.name.Substring(branch.name.IndexOf(" - ", StringComparison.Ordinal) + 3);
                var discovery = map.Nodes.Single(node => node.Id == location);
                Assert.That(discovery.Legendary || discovery.Trigger == NodeTrigger.Treasure || discovery.Trigger == NodeTrigger.Npc ||
                    discovery.Trigger == NodeTrigger.Trainer || !string.IsNullOrWhiteSpace(discovery.AdventureId), Is.True,
                    branch.name + " must reward a real interaction or authored adventure activity.");
                var steps = branch.GetComponentsInChildren<BoxCollider2D>(true).Where(collider => collider.name.StartsWith("Ascent ", StringComparison.Ordinal))
                    .OrderBy(Top).ToArray();
                Assert.That(steps.Length, Is.GreaterThanOrEqualTo(3), branch.name);
                float previous = 0f;
                foreach (var step in steps)
                {
                    Assert.That(Top(step) - previous, Is.InRange(.01f, .63f), branch.name + " rise");previous = Top(step);
                    Assert.That(step.usedByEffector, Is.True);Assert.That(step.GetComponent<PlatformEffector2D>().useOneWay, Is.True);
                }
                for (int i = 1; i < steps.Length; i++)
                    Assert.That(Mathf.Abs(steps[i].transform.position.x - steps[i - 1].transform.position.x), Is.LessThanOrEqualTo(1.31f), branch.name + " horizontal reach");
                foreach (var platform in branch.GetComponentsInChildren<BoxCollider2D>(true))
                {
                    var art = platform.transform.Find("Platform Artwork")?.GetComponent<SpriteRenderer>();
                    Assert.That(art, Is.Not.Null, platform.name + " needs its saved visual surface.");
                    float visualTop = art.transform.TransformPoint(art.sprite.bounds.max).y;
                    Assert.That(visualTop - PlatformerWorldArtImport.PlatformSurfaceOffset(map) - Top(platform), Is.InRange(-.1f, .2f), platform.name + " visual surface must meet its physical landing.");
                }
            }
            if (!secret.Legendary)
            {
                Assert.That(secret.Trigger, Is.EqualTo(NodeTrigger.None));
                Assert.That(secret.WildPool, Is.Empty);
                return;
            }
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var solids = course.GetComponentsInChildren<BoxCollider2D>(true).Where(collider => collider.enabled && !collider.isTrigger).ToArray();
            foreach (var node in map.Nodes)
            {
                var point = points.Single(item => item.Matches(map.Id, node.Id));
                var fields = new SerializedObject(point);var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                Assert.That(checkpoint, Is.Not.Null, node.Id);
                Assert.That(solids.Any(collider => Mathf.Abs(checkpoint.position.y - Top(collider)) < .1f &&
                    checkpoint.position.x >= Left(collider) + .35f && checkpoint.position.x <= Right(collider) - .35f), Is.True, node.Id + " standable checkpoint");
            }
            var secretPoint = points.Single(point => point.Matches(id, secret.Id));
            var secretCheckpoint = (Transform)new SerializedObject(secretPoint).FindProperty("_checkpoint").objectReferenceValue;
            Assert.That(secretCheckpoint.localPosition.y, Is.EqualTo(2.63f + index * .16f).Within(.01f));
            Assert.That(secretPoint.GetComponent<BoxCollider2D>().bounds.min.y, Is.GreaterThan(1.8f), "The secret cannot trigger from the ground walk.");
        }

        [TestCaseSource(nameof(SelectedWorlds))]
        public void SixLocalCharactersHaveMatchingDistinctChibiAndPortraitIdentities(string id)
        {
            var map = Map(id);var course = Course(map);RequireUpgraded(course, id);
            string[] roles = { "guide", "trainer", "scholar", "witness", "sentinel", "secondary-trainer" };
            string[] chibi = { "NpcChibi", "TrainerChibi", "SupportChibi1", "SupportChibi2", "SupportChibi3", "SupportChibi4" };
            string[] portraits = { "NpcPortrait", "TrainerPortrait", "SupportPortrait1", "SupportPortrait2", "SupportPortrait3", "SupportPortrait4" };
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            var cast = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            var sprites = new HashSet<Sprite>();
            for (int i = 0; i < roles.Length; i++)
            {
                string name = PlatformerWorldEncounterAuthoring.CharacterName(map, roles[i]);
                var character = cast.Characters.Single(item => item.Name == name);
                Assert.That(character.Portrait, Is.Not.Null, name);Assert.That(character.Portrait.name, Is.EqualTo(portraits[i]));
                var matches = Enumerable.Range(0, actors.arraySize).Select(actors.GetArrayElementAtIndex)
                    .Where(actor => actor.FindPropertyRelative("Identity").stringValue == name).ToArray();
                Assert.That(matches, Is.Not.Empty, name);
                foreach (var actor in matches)
                {
                    var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
                    var sprite = visual.GetComponentInChildren<SpriteRenderer>(true).sprite;
                    Assert.That(sprite.name, Is.EqualTo(chibi[i]), name);
                    sprites.Add(sprite);
                    Assert.That(AssetDatabase.GetAssetPath(sprite), Does.Contain("/" + map.DisplayName + "/" + id + "-"));
                }
            }
            Assert.That(sprites.Count, Is.EqualTo(6));
        }

        [TestCaseSource(nameof(SelectedWorlds))]
        public void WorldAtmosphereHasBoundedSavedParticleSystemsAndDedicatedTerrain(string id)
        {
            var map = Map(id);var course = Course(map);RequireUpgraded(course, id);
            var atmosphere = course.GetComponent<PlatformerAdventureView>().CourseCamera.transform.Find("Elemental Atmosphere");
            Assert.That(atmosphere, Is.Not.Null);
            var particles = atmosphere.GetComponentsInChildren<ParticleSystem>(true);Assert.That(particles.Length, Is.EqualTo(3));
            Assert.That(particles.Sum(system => system.main.maxParticles), Is.LessThanOrEqualTo(108));
            foreach (var system in particles)
            {
                Assert.That(system.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Local));
                Assert.That(system.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.Not.Null);
            }
            var artwork = course.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.name == "Elemental Terrain Artwork").ToArray();
            Assert.That(artwork.Length, Is.GreaterThan(10));
            foreach (var renderer in artwork)
                Assert.That(AssetDatabase.GetAssetPath(renderer.sprite), Is.EqualTo(Root + "Art/Worlds/Platformer/" + map.DisplayName + "/" + id + "-kit.png"));
        }

        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
        private static GameObject Course(MapDefinition map) => AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" +
            (map.Id == "tideglass-coast" ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab");
        private static void RequireUpgraded(GameObject prefab, string id)
        { Assert.That(prefab, Is.Not.Null, id);if (prefab.transform.Find("Elemental Presentation") == null) Assert.Ignore(id + " has not reached its sequential presentation authoring pass."); }
        private static float Top(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.up * collider.size.y * .5f).y;
        private static float Left(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset - Vector2.right * collider.size.x * .5f).x;
        private static float Right(BoxCollider2D collider) => collider.transform.TransformPoint(collider.offset + Vector2.right * collider.size.x * .5f).x;
    }
}
