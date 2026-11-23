using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class LandDragonicMythicWorldTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] NewIds = { "terra-crown-badlands", "dragonspire-aerie", "mythveil-gardens" };
        private static readonly string[] Names = { "Terra Crown Badlands", "Dragonspire Aerie", "Mythveil Gardens" };
        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
        private static string Prefab(int index) => Root + "Prefabs/" + Names[index].Replace(" ", "") + "Course.prefab";

        [Test]
        public void AtlasHasThirteenOrderedMarkersAndKeepsTheTenOriginalPlacements()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/World Map/World Map.unity");
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var view = owner.GetComponentInChildren<WorldSelectionView>(true);
                var data = new SerializedObject(view); var nodes = data.FindProperty("_nodes");
                var markers = Enumerable.Range(0, nodes.arraySize).Select(i => (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                // Later element batches append after these thirteen without moving them.
                Assert.That(markers.Take(13).Select(node => node.Map.Id), Is.EqualTo(PostgameRules.WorldIds.Concat(NewIds)));
                Vector2[] original = { new Vector2(560,930), new Vector2(870,380), new Vector2(1740,360), new Vector2(1320,1070),
                    new Vector2(2240,910), new Vector2(2830,360), new Vector2(1980,1480), new Vector2(2860,1460), new Vector2(3120,970), new Vector2(680,1500) };
                Assert.That(markers.Take(10).Select(node => node.Position), Is.EqualTo(original));
                var continents = view.Scroll.content.GetComponentsInChildren<AtlasContinent>(true);
                Assert.That(continents.Select(item => item.Map.Id), Is.SupersetOf(PostgameRules.WorldIds.Concat(NewIds)));
                Assert.That(view.Scroll.content.GetComponentsInChildren<MapRouteGraphic>(true).Length, Is.EqualTo(markers.Length - 1));
                Assert.That(view.Scroll.content.rect.height, Is.GreaterThanOrEqualTo(2600f));
                var registry = new SerializedObject(owner).FindProperty("_courseScenes");
                Assert.That(registry.arraySize, Is.EqualTo(markers.Length));
                for (int i = 0; i < 3; i++)
                {
                    var entry = registry.GetArrayElementAtIndex(10 + i);
                    Assert.That(entry.FindPropertyRelative("Map").objectReferenceValue, Is.SameAs(Map(NewIds[i])));
                    Assert.That(entry.FindPropertyRelative("ScenePath").stringValue, Is.EqualTo(Root + "Scenes/Platformer/" + Names[i] + ".unity"));
                    Assert.That(entry.FindPropertyRelative("Template").objectReferenceValue, Is.Not.Null);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void EverySavedMapConsumerIncludesTheThreeAppendedMaps(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + name + ".unity");
            try
            {
                int consumers = 0;
                foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if (component == null) continue;
                    var maps = new SerializedObject(component).FindProperty("_maps");
                    if (maps == null || !maps.isArray) continue;
                    var ids = Enumerable.Range(0, maps.arraySize).Select(i => ((MapDefinition)maps.GetArrayElementAtIndex(i).objectReferenceValue).Id).ToArray();
                    Assert.That(ids.Take(10), Is.EquivalentTo(PostgameRules.WorldIds), component.name);
                    Assert.That(ids.Skip(10).Take(3), Is.EqualTo(NewIds), component.name); consumers++;
                }
                Assert.That(consumers, Is.GreaterThan(0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void NewMapsAreEmptyUnlockedCoursesWithTheNewElementsAndMeasuredGround()
        {
            var session = new WorldSession { ExplorationContent = false };
            for (int i = 0; i < NewIds.Length; i++)
            {
                var map = Map(NewIds[i]);
                Assert.That(map, Is.Not.Null, NewIds[i]);
                Assert.That(map.Element, Is.EqualTo((MapElement)(10 + i)));
                Assert.That(map.MapArt, Is.Not.Null); Assert.That(map.ExplorationArt, Is.Not.Null); Assert.That(map.BattleArt, Is.Not.Null);
                Assert.That(map.EncounterPool, Is.Empty); Assert.That(map.RequiredWorldId, Is.Null.Or.Empty);
                Assert.That(session.IsWorldUnlocked(map), Is.True);
                Assert.That(map.Nodes.Select(node => node.Id), Is.EqualTo(new[] { "arrival", "passage-back", "passage-next-landing", "world-passage" }));
                foreach (var node in map.Nodes)
                {
                    Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.None).Or.EqualTo(NodeTrigger.Portal));
                    Assert.That(node.IsStory, Is.False); Assert.That(node.QuestId, Is.Null.Or.Empty);
                    Assert.That(node.AdventureId, Is.Null.Or.Empty); Assert.That(node.ScenarioEncounterId, Is.Null.Or.Empty);
                    Assert.That(node.StoryPhases, Is.Empty); Assert.That(node.PrerequisiteNodeIds, Is.Empty);
                    Assert.That(node.RequiredStoryFlag, Is.Null.Or.Empty); Assert.That(node.GrantedStoryFlag, Is.Null.Or.Empty);
                    Assert.That(node.AdventureRequiredFlags, Is.Empty);
                    Assert.That(session.HasNodeEvent(map, node), Is.False);
                    Assert.That(session.IsUnlocked(map, node), Is.True);
                    Assert.That(session.GetQuestObjective(), Is.Empty);
                }
                string path = Root + "Scenes/Platformer/" + Names[i] + ".unity";
                Assert.That(EditorBuildSettings.scenes.Count(scene => scene.enabled && scene.path == path), Is.EqualTo(1));
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(view.gameObject), Is.EqualTo(Prefab(i)));
                    foreach (var type in ExplorationContentReset.ContentComponents) Assert.That(view.GetComponentsInChildren(type, true), Is.Empty, type.Name);
                    Assert.That(view.GetComponentsInChildren<PlatformerStoryPoint>(true).Length, Is.EqualTo(4));
                    foreach (var node in map.Nodes) Assert.That(view.SupportsLocation(map.Id, node.Id), Is.True);
                    Assert.That(view.SupportsLocation(map.Id, "future-unauthored-checkpoint"), Is.False);
                    Assert.That(new SerializedObject(view.GetComponent<PlatformerParallax>()).FindProperty("_layers").arraySize, Is.EqualTo(9));
                    Assert.That(view.GetComponentsInChildren<PlatformerClimate>(true).Length, Is.EqualTo(1));
                    AssertMeasuredTreads(view, map);
                    AssertSupportedCheckpoints(view);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Assert.That(RealmAdventureContent.WorldIds, Has.Length.EqualTo(10));
            Assert.That(PostgameRules.WorldIds, Has.Length.EqualTo(10));
        }

        private static void AssertMeasuredTreads(PlatformerAdventureView view, MapDefinition map)
        {
            var layout = PlatformerWorldArtImport.ReadAdditionalLayout(map.Id);
            foreach (var art in view.GetComponentsInChildren<SpriteRenderer>(true).Where(item => item.enabled && (item.sprite?.name == "Platform" || item.sprite?.name == "Terrain")))
            {
                var support = art.GetComponentInParent<BoxCollider2D>();
                if (support == null || support.isTrigger || support.name.Contains("Boundary")) continue;
                float sourceHeight = art.sprite.texture.height;
                float edge = art.sprite.name == "Platform" ? layout.platform_walking_edge_y_from_top : layout.terrain_walking_edge_y_from_top;
                float local = (sourceHeight - edge - art.sprite.rect.y - art.sprite.pivot.y) / art.sprite.pixelsPerUnit;
                float top = support.transform.TransformPoint(support.offset + Vector2.up * support.size.y * .5f).y;
                Assert.That(art.transform.TransformPoint(0f, local, 0f).y, Is.EqualTo(top).Within(.005f), art.name);
            }
        }

        private static void AssertSupportedCheckpoints(PlatformerAdventureView view)
        {
            var ground = view.GetComponentsInChildren<BoxCollider2D>(true).Where(item => item.enabled && !item.isTrigger && !item.name.Contains("Boundary")).ToArray();
            foreach (var point in view.GetComponentsInChildren<PlatformerStoryPoint>(true))
            {
                var data = new SerializedObject(point);
                foreach (string field in new[] { "_entry", "_checkpoint" })
                {
                    var anchor = data.FindProperty(field).objectReferenceValue as Transform;
                    if (anchor == null) continue;
                    Assert.That(ground.Any(box =>
                    {
                        var center = box.transform.TransformPoint(box.offset);
                        float half = Mathf.Abs(box.size.x * box.transform.lossyScale.x) * .5f;
                        float top = box.transform.TransformPoint(box.offset + Vector2.up * box.size.y * .5f).y;
                        return anchor.position.x >= center.x - half + .3f && anchor.position.x <= center.x + half - .3f && Mathf.Abs(anchor.position.y - top) < .1f;
                    }), Is.True, point.name + "/" + field);
                }
                if (data.FindProperty("_passage").boolValue)
                {
                    Assert.That(data.FindProperty("_tapArtwork").objectReferenceValue, Is.Not.Null);
                    Assert.That(data.FindProperty("_passageLabel").objectReferenceValue, Is.Not.Null);
                    Assert.That(point.RequiresTap, Is.True);
                }
            }
        }

        [Test]
        public void PassagesConnectBothWaysAndTheFinalEasternExitLeadsOnToSteelcrest()
        {
            var astral = Map("astral-reverie").Nodes.Single(node => node.Id == "world-passage");
            Assert.That(astral.TargetWorldId, Is.EqualTo(NewIds[0])); Assert.That(astral.TargetNodeId, Is.EqualTo("arrival"));
            for (int i = 0; i < NewIds.Length; i++)
            {
                var map = Map(NewIds[i]);
                var back = map.Nodes.Single(node => node.Id == "passage-back");
                Assert.That(back.TargetWorldId, Is.EqualTo(i == 0 ? "astral-reverie" : NewIds[i - 1]));
                var next = map.Nodes.Single(node => node.Id == "world-passage");
                Assert.That(next.TargetWorldId, Is.EqualTo(i == 2 ? "steelcrest-citadel" : NewIds[i + 1]));
                foreach (var node in new[] { back, next }) Assert.That(Map(node.TargetWorldId).Nodes.Any(target => target.Id == node.TargetNodeId), Is.True);
            }
        }

        [TestCase("terra-crown-badlands", "bgm_world_emberfall_peaks")]
        [TestCase("dragonspire-aerie", "bgm_world_stormforge_reach")]
        [TestCase("mythveil-gardens", "bgm_world_dawnspire_sanctuary")]
        public void NewWorldUsesAnExistingCalmMusicCue(string id, string cue) => Assert.That(MusicContextResolver.WorldCue(id), Is.EqualTo(cue));

        [Test]
        public void BattleContactsUseTheDeliveredPaintingMeasurements()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var anchors = new SerializedObject(stage).FindProperty("_elementGroundAnchors");
                for (int i = 0; i < 3; i++)
                {
                    int element = 10 + i;
                    var anchor = Enumerable.Range(0, anchors.arraySize).Select(index => anchors.GetArrayElementAtIndex(index)).Single(item => item.FindPropertyRelative("Element").intValue == element);
                    var measured = PlatformerWorldArtImport.ReadAdditionalLayout(NewIds[i]).battle;
                    var size = new Vector2(measured.width, measured.height);
                    Assert.That(anchor.FindPropertyRelative("Player").vector2Value, Is.EqualTo(BattleStageLayout.PaintingContact(measured.player_contact_from_top, size)));
                    Assert.That(anchor.FindPropertyRelative("Enemy").vector2Value, Is.EqualTo(BattleStageLayout.PaintingContact(measured.enemy_contact_from_top, size)));
                    Assert.That(anchor.FindPropertyRelative("PaintingContacts").boolValue, Is.True);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void MissingOrIncompleteMeasuredLayoutsFailClosedWithTheSourcePath()
        {
            var reader = typeof(PlatformerWorldArtImport).GetMethod("ReadAdditionalLayoutAt", BindingFlags.Static | BindingFlags.NonPublic);
            string path = Path.Combine(Path.GetTempPath(), "aevareth-layout-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var missing = Assert.Throws<TargetInvocationException>(() => reader.Invoke(null, new object[] { NewIds[0], path }));
                Assert.That(missing.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(missing.InnerException.Message, Does.Contain(path));
                File.WriteAllText(path, "{\"id\":\"terra-crown-badlands\"}");
                var incomplete = Assert.Throws<TargetInvocationException>(() => reader.Invoke(null, new object[] { NewIds[0], path }));
                Assert.That(incomplete.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(incomplete.InnerException.Message, Does.Contain("environment_row_boundaries_from_top").And.Contain(path));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [Test]
        public void PaintingPixelsConvertFromTopLeftToTheExistingAnchorSpace()
        {
            Assert.That(BattleStageLayout.PaintingContact(new Vector2(470.5f, 836f), new Vector2(941f, 1672f)), Is.EqualTo(new Vector2(540f, 960f)));
            Assert.That(BattleStageLayout.PaintingContact(Vector2.zero, new Vector2(941f, 1672f)), Is.EqualTo(new Vector2(0f, 1920f)));
        }

        [Test]
        public void OriginalTenCourseAssetsAndNineUnchangedMapsRetainTheirBytesAndGuids()
        {
            var paths = PlatformerCourseAudit.CoursePrefabs.Take(10).Select(file => Root + "Prefabs/" + file)
                .Concat(PostgameRules.WorldIds.Select(id => Root + "Scenes/Platformer/" + Map(id).DisplayName + ".unity"))
                .Concat(PostgameRules.WorldIds.Take(9).Select(id => Root + "Data/Adventure/Maps/" + id + ".asset"))
                .SelectMany(path => new[] { path, path + ".meta" }).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            string Hash(byte[] bytes)
            {
                using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            }
            string receipt = string.Join("\n", paths.Select(path => path + ":" + Hash(File.ReadAllBytes(path))));
            Assert.That(Hash(Encoding.UTF8.GetBytes(receipt)), Is.EqualTo("d9a3d43efdf88d10a7702e0328a1700b40fe09ef9aa82619a41666f34e3d08aa"),
                "The additive world tool must preserve the original ten prefab/scene bytes, GUIDs and nine untouched maps.");
        }

        [Test]
        public void RepeatingTheCompleteAuthoringOperationDoesNotWriteAnyOutput()
        {
            var paths = NewIds.SelectMany((id, i) => new[] { Root + "Data/Adventure/Maps/" + id + ".asset", Prefab(i), Root + "Scenes/Platformer/" + Names[i] + ".unity",
                Root + "Prefabs/UI/AtlasContinents/" + id + ".prefab", PlatformerClimateAuthoring.PrefabPath(new[] { "Terra", "Dragonic", "Mythic" }[i]) })
                .Concat(new[] { Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Home/Home.unity", Root + "Scenes/Battle/Battle.unity",
                    WorldSceneBackdropAuthoring.CatalogPath, Root + "Data/Adventure/Maps/astral-reverie.asset", "ProjectSettings/EditorBuildSettings.asset" }).ToArray();
            var before = paths.ToDictionary(path => path, File.ReadAllBytes);
            PlatformerWorldSceneAuthoring.AuthorLandDragonicMythicWorlds();
            foreach (var pair in before) Assert.That(File.ReadAllBytes(pair.Key), Is.EqualTo(pair.Value), pair.Key);
        }
    }
}
