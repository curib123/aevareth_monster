using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldMonsterSizingTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SavedWorldIncludesNormalizedHabitatsGuardianAndHiddenLegendary(string worldId)
        {
            string mapPath = Root + "Data/Adventure/Maps/" + worldId + ".asset";
            string sceneName = AssetDatabase.LoadAssetAtPath<MapDefinition>(mapPath).DisplayName;
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + sceneName + ".unity");
            try
            {
                // Opening a preview can unload assets held only on the managed stack.
                // Reacquire the saved definitions after that scene-load boundary.
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(mapPath);
                var policy = MonsterStageSizing.Load();
                Assert.That(policy, Is.Not.Null);
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var renderers = course.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(renderer => renderer.sprite != null && policy.TryGetForm(renderer.sprite, out _, out _)).ToArray();
                foreach (var renderer in renderers)
                {
                    AssertMatchesPolicy(renderer, policy, worldId + "/" + renderer.name);
                    Assert.That(renderer.GetComponentsInChildren<Collider2D>(true), Is.Empty,
                        "Visual growth must not resize an authored interaction or movement collider.");
                }

                var presenter = course.GetComponent<PlatformerStoryPresentation>();
                var actors = Actors(presenter);
                var required = map.Nodes.Where(node => node.Id == "guardian" ||
                    node.Id.StartsWith("roaming-wild-", StringComparison.Ordinal) || WorldSession.HiddenLegendary(node) != null).ToArray();
                var encounterRenderers = new HashSet<SpriteRenderer>();
                Assert.That(required.Count(node => node.Id == "guardian"), Is.EqualTo(1));
                Assert.That(required.Count(node => WorldSession.HiddenLegendary(node) != null), Is.EqualTo(1));
                Assert.That(required.Count(node => node.Id.StartsWith("roaming-wild-", StringComparison.Ordinal)),
                    Is.EqualTo(8 + Array.IndexOf(RealmAdventureContent.WorldIds, worldId) / 2));
                foreach (var node in required)
                {
                    var actor = actors.Single(item => item.WorldId == worldId && item.LocationId == node.Id);
                    var renderer = actor.Visual.GetComponentsInChildren<SpriteRenderer>(true)
                        .Single(item => item.sprite != null && policy.TryGetForm(item.sprite, out _, out _));
                    Assert.That(renderers, Does.Contain(renderer), worldId + "/" + node.Id);
                    Assert.That(encounterRenderers.Add(renderer), Is.True, "Each encounter owns a distinct saved sprite.");
                    var expected = node.Id == "guardian" ? node.TrainerMonster : node.WildPool.Single();
                    Assert.That(renderer.sprite, Is.SameAs(expected.GetFrontForLevel(expected.ResolveEncounterLevel(node.Level))), worldId + "/" + node.Id);
                    Assert.That(policy.TryGetForm(renderer.sprite, out var family, out int stage), Is.True);
                    Assert.That(family, Is.SameAs(expected));
                    if (node.Id == "guardian") Assert.That(stage, Is.EqualTo(5), "Guardians retain their permanent fifth form.");
                    if (node.Legendary) Assert.That(stage, Is.EqualTo(1), "The hidden Legendary keeps its level-one form.");
                    Assert.That(actor.Trigger, Is.Not.Null);
                    Assert.That(actor.Trigger.isTrigger, Is.True);
                }

                foreach (var actor in actors.Where(actor => actor.Visual != null))
                {
                    var label = actor.Visual.transform.Find("Location Label");
                    if (label == null) continue;
                    foreach (var renderer in actor.Visual.GetComponentsInChildren<SpriteRenderer>(true)
                        .Where(renderer => renderer.sprite != null && policy.TryGetForm(renderer.sprite, out _, out _)))
                        Assert.That(label.position.y, Is.GreaterThanOrEqualTo(VisibleTop(renderer, policy) + .149f),
                            worldId + "/" + actor.LocationId + " caption must clear the visible monster.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(Worlds))]
        public void RefittingSavedCoursePreservesGameplayBindingsSortingAndHierarchy(string worldId)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var policy = MonsterStageSizing.Load();
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var components = course.GetComponentsInChildren<Component>(true);
                Component[] identities = components.ToArray();
                var owners = components.Where(component => component is PlatformerStoryPoint || component is PlatformerAdventureView ||
                    component is PlatformerStoryPresentation || component is PlatformerRespawn || component is PlatformerMotor ||
                    component is Collider2D || component is Rigidbody2D).ToArray();
                var serialized = owners.ToDictionary(component => component, EditorJsonUtility.ToJson);
                var physics = course.GetComponentsInChildren<Collider2D>(true).Select(collider => collider.transform).Distinct().ToArray();
                var positions = physics.ToDictionary(transform => transform, transform => transform.position);
                var scales = physics.ToDictionary(transform => transform, transform => transform.lossyScale);
                var renderers = course.GetComponentsInChildren<SpriteRenderer>(true);
                var presentation = renderers.ToDictionary(renderer => renderer, EditorJsonUtility.ToJson);
                var candidate = renderers.First(renderer => renderer.sprite != null && policy.TryGetForm(renderer.sprite, out _, out _));
                candidate.transform.localScale *= .7f;
                var ground = Contact(candidate, policy);

                Assert.That(MonsterStageSizingAuthoring.FitWorldCourse(course.gameObject, policy), Is.GreaterThan(0));
                Assert.That(Vector3.Distance(Contact(candidate, policy), ground), Is.LessThan(.0001f));
                Assert.That(MonsterStageSizingAuthoring.FitWorldCourse(course.gameObject, policy), Is.Zero, "A repeated explicit pass must not accumulate scaling or label drift.");
                var retained = course.GetComponentsInChildren<Component>(true);
                Assert.That(retained.Length, Is.EqualTo(identities.Length));
                for (int i = 0; i < identities.Length; i++) Assert.That(retained[i], Is.SameAs(identities[i]), "Retain each authored component instance.");
                foreach (var owner in owners) Assert.That(EditorJsonUtility.ToJson(owner), Is.EqualTo(serialized[owner]), owner.name);
                foreach (var transform in physics)
                {
                    Assert.That(transform.position, Is.EqualTo(positions[transform]), transform.name);
                    Assert.That(transform.lossyScale, Is.EqualTo(scales[transform]), transform.name);
                }
                foreach (var renderer in renderers) Assert.That(EditorJsonUtility.ToJson(renderer), Is.EqualTo(presentation[renderer]), renderer.name);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void WorldFitPreservesNaturalContactAndSourceAspectUnderNonuniformParents(bool mirrored)
        {
            var policy = MonsterStageSizing.Load();
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            var root = new GameObject("Course socket");
            var visual = new GameObject("Monster", typeof(SpriteRenderer));
            visual.transform.SetParent(root.transform, false);
            var trigger = new GameObject("Sibling encounter trigger", typeof(BoxCollider2D));
            trigger.transform.SetParent(root.transform, false);
            try
            {
                root.transform.localScale = new Vector3(mirrored ? -1.7f : 1.7f, .8f, 1f);
                root.transform.position = new Vector3(2f, 3f, 0f);
                visual.transform.localPosition = new Vector3(1f, 2f, 0f);
                var renderer = visual.GetComponent<SpriteRenderer>();
                renderer.sprite = monster.EvolutionFront[4]; renderer.flipX = mirrored; renderer.sortingOrder = 3;
                var collider = trigger.GetComponent<BoxCollider2D>(); collider.isTrigger = true; collider.size = new Vector2(1.4f, .8f);
                string before = EditorJsonUtility.ToJson(collider), appearance = EditorJsonUtility.ToJson(renderer);
                Vector3 ground = Contact(renderer, policy), triggerPosition = trigger.transform.position, triggerScale = trigger.transform.lossyScale;
                Assert.That(MonsterStageSizingAuthoring.FitWorld(renderer, policy), Is.True);
                Assert.That(Vector3.Distance(Contact(renderer, policy), ground), Is.LessThan(.0001f));
                Assert.That(Mathf.Abs(renderer.transform.lossyScale.x), Is.EqualTo(Mathf.Abs(renderer.transform.lossyScale.y)).Within(.0001f));
                AssertMatchesPolicy(renderer, policy, monster.Id);
                Assert.That(MonsterStageSizingAuthoring.FitWorld(renderer, policy), Is.False);
                Assert.That(trigger.transform.position, Is.EqualTo(triggerPosition));
                Assert.That(trigger.transform.lossyScale, Is.EqualTo(triggerScale));
                Assert.That(EditorJsonUtility.ToJson(collider), Is.EqualTo(before));
                Assert.That(EditorJsonUtility.ToJson(renderer), Is.EqualTo(appearance));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void ExplicitCameraAuthorFramesActualCheckpointGapsAndRetainsDesignerTuning()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/Astral Reverie.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var camera = course.CourseCamera;
                float originalLens = camera.orthographicSize;
                var follow = camera.GetComponent<PlatformerCamera>();
                var fields = new SerializedObject(follow);
                fields.FindProperty("_minimumHorizontalHalfSpan").floatValue = 3.2f;
                fields.FindProperty("_offset").vector2Value = new Vector2(.5f, 4f);
                fields.ApplyModifiedPropertiesWithoutUndo();
                var method = typeof(MonsterStageSizingAuthoring).GetMethod("AuthorWorldCamera", BindingFlags.NonPublic | BindingFlags.Static);
                var arguments = new object[] { course.gameObject, MonsterStageSizing.Load() };
                var transforms = course.GetComponentsInChildren<Transform>(true).ToDictionary(transform => transform, transform => transform.position);
                Assert.That((int)method.Invoke(null, arguments), Is.EqualTo(1));
                fields.Update();
                Assert.That(fields.FindProperty("_minimumHorizontalHalfSpan").floatValue, Is.GreaterThanOrEqualTo(3.44f),
                    "Recalculate an earlier generated minimum when a wider form needs more checkpoint clearance.");
                Assert.That((int)method.Invoke(null, arguments), Is.Zero, "The explicit author must remain stable on rerun.");
                Assert.That(camera.orthographicSize, Is.EqualTo(originalLens));
                foreach (var pair in transforms) Assert.That(pair.Key.position, Is.EqualTo(pair.Value), pair.Key.name);
                fields.FindProperty("_minimumHorizontalHalfSpan").floatValue = 3.75f;
                fields.FindProperty("_offset").vector2Value = new Vector2(.7f, 4.25f);
                fields.ApplyModifiedPropertiesWithoutUndo();
                Assert.That((int)method.Invoke(null, arguments), Is.Zero);
                fields.Update();
                Assert.That(fields.FindProperty("_minimumHorizontalHalfSpan").floatValue, Is.EqualTo(3.75f));
                Assert.That(fields.FindProperty("_offset").vector2Value, Is.EqualTo(new Vector2(.7f, 4.25f)));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Astral Reverie")]
        [TestCase("Verdant Reach")]
        public void FarCoverageAuthorPreservesArtworkCentersSeamsAndGameplay(string sceneName)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/" + sceneName + ".unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var follow = new SerializedObject(course.CourseCamera.GetComponent<PlatformerCamera>());
                follow.FindProperty("_minimumHorizontalHalfSpan").floatValue = 5f;
                follow.ApplyModifiedPropertiesWithoutUndo();
                var group = course.transform.Find("Elemental Presentation/Far Parallax");
                var tiles = (group != null ? group.GetComponentsInChildren<SpriteRenderer>(true) :
                    course.GetComponentsInChildren<SpriteRenderer>(true).Where(renderer => renderer.name.StartsWith("Distant Valley", StringComparison.Ordinal) ||
                        renderer.name.StartsWith("Regional Distant Valley", StringComparison.Ordinal)).ToArray()).OrderBy(renderer => renderer.bounds.center.x).ToArray();
                var middle = group != null ? tiles[tiles.Length / 2] : tiles.Single(tile => tile.name == "Distant Valley");
                Vector3 center = middle.bounds.center;
                Vector2 size = middle.bounds.size;
                var appearance = tiles.ToDictionary(tile => tile, EditorJsonUtility.ToJson);
                var physics = course.GetComponentsInChildren<Collider2D>(true).Select(collider => collider.transform).Distinct().ToArray();
                var positions = physics.ToDictionary(transform => transform, transform => transform.position);
                var scales = physics.ToDictionary(transform => transform, transform => transform.lossyScale);
                var components = course.GetComponentsInChildren<Component>(true);
                string parallax = EditorJsonUtility.ToJson(course.GetComponent<PlatformerParallax>());
                var method = typeof(MonsterStageSizingAuthoring).GetMethod("AuthorWorldFarCoverage", BindingFlags.NonPublic | BindingFlags.Static);
                var arguments = new object[] { course.gameObject };
                Assert.That((int)method.Invoke(null, arguments), Is.GreaterThan(0), "Wider Inspector tuning must increase saved coverage.");
                Assert.That((int)method.Invoke(null, arguments), Is.Zero, "The explicit coverage pass must be stable on rerun.");
                Assert.That(Vector3.Distance(middle.bounds.center, center), Is.LessThan(.0001f));
                Assert.That(middle.bounds.size.x / size.x, Is.EqualTo(middle.bounds.size.y / size.y).Within(.0001f));
                var retained = course.GetComponentsInChildren<Component>(true);
                Assert.That(retained.Length, Is.EqualTo(components.Length));
                for (int i = 0; i < components.Length; i++) Assert.That(retained[i], Is.SameAs(components[i]));
                foreach (var tile in tiles) Assert.That(EditorJsonUtility.ToJson(tile), Is.EqualTo(appearance[tile]));
                for (int i = 1; i < tiles.Length; i++)
                    Assert.That(tiles[i].bounds.min.x, Is.EqualTo(tiles[i - 1].bounds.max.x).Within(.01f));
                foreach (var transform in physics)
                {
                    Assert.That(transform.position, Is.EqualTo(positions[transform]));
                    Assert.That(transform.lossyScale, Is.EqualTo(scales[transform]));
                }
                Assert.That(EditorJsonUtility.ToJson(course.GetComponent<PlatformerParallax>()), Is.EqualTo(parallax));
                follow.Update();
                Assert.That(follow.FindProperty("_minimumHorizontalHalfSpan").floatValue, Is.EqualTo(5f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void WorldSizingRefusesToScaleAColliderWithArtwork()
        {
            var policy = MonsterStageSizing.Load();
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            var visual = new GameObject("Unsafe shared socket", typeof(SpriteRenderer), typeof(BoxCollider2D));
            try
            {
                visual.GetComponent<SpriteRenderer>().sprite = monster.Front;
                Assert.Throws<InvalidOperationException>(() => MonsterStageSizingAuthoring.FitWorld(visual.GetComponent<SpriteRenderer>(), policy));
                Assert.That(visual.transform.localScale, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(visual); }
        }

        private static PlatformerStoryPresentation.Actor[] Actors(PlatformerStoryPresentation presenter) =>
            (PlatformerStoryPresentation.Actor[])typeof(PlatformerStoryPresentation).GetField("_actors", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(presenter);

        private static void AssertMatchesPolicy(SpriteRenderer renderer, MonsterStageSizing policy, string context)
        {
            Vector2 expected = policy.FitSpriteSize(renderer.sprite, CommerceUiTheme.Load().VisibleBounds(renderer.sprite),
                policy.WorldReferenceSize * policy.MaximumScale, MonsterSizeContext.World);
            var scale = renderer.transform.lossyScale;
            Vector2 actual = new Vector2(renderer.sprite.bounds.size.x * Mathf.Abs(scale.x), renderer.sprite.bounds.size.y * Mathf.Abs(scale.y));
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(.002f), context + " width");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(.002f), context + " height");
            Assert.That(actual.x / actual.y, Is.EqualTo(renderer.sprite.bounds.size.x / renderer.sprite.bounds.size.y).Within(.0001f), context + " source aspect");
        }

        private static Vector3 Contact(SpriteRenderer renderer, MonsterStageSizing policy)
        {
            Rect visible = policy.VisibleBounds(renderer.sprite, CommerceUiTheme.Load().VisibleBounds(renderer.sprite));
            return Point(renderer, policy.GroundContact(renderer.sprite, visible));
        }

        private static float VisibleTop(SpriteRenderer renderer, MonsterStageSizing policy)
        {
            Rect visible = policy.VisibleBounds(renderer.sprite, CommerceUiTheme.Load().VisibleBounds(renderer.sprite));
            return new[] { new Vector2(visible.xMin, visible.yMin), new Vector2(visible.xMax, visible.yMin),
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMax) }.Max(corner => Point(renderer, corner).y);
        }

        private static Vector3 Point(SpriteRenderer renderer, Vector2 normalized)
        {
            Bounds bounds = renderer.sprite.bounds;
            return renderer.transform.TransformPoint(new Vector3((bounds.min.x + bounds.size.x * normalized.x) * (renderer.flipX ? -1f : 1f),
                (bounds.min.y + bounds.size.y * normalized.y) * (renderer.flipY ? -1f : 1f), 0f));
        }
    }
}
