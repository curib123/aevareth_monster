using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationLayoutTests
    {
        private const string Maps = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";

        [Test]
        public void LaterWorldsGrowWithoutChangingAuthoredLocations()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var field=screen.GetComponentsInChildren<AdventureFieldView>(true).Single();Vector2 previous=Vector2.zero;
                foreach(string id in PostgameRules.WorldIds)
                {
                    var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps+id+".asset");var location=map.Nodes[0].FieldPosition;
                    screen.PreviewMap(map);Vector2 size=field.Scroll.content.sizeDelta;
                    Assert.That(size.x*size.y,Is.GreaterThan(previous.x*previous.y),id);
                    Assert.That(size.x/size.y,Is.EqualTo(map.ExplorationArt.rect.width/map.ExplorationArt.rect.height).Within(.0001f),"Preserve the painting's proportions.");
                    Assert.That(map.Nodes[0].FieldPosition,Is.EqualTo(location));previous=size;
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("emberfall-peaks", 600f,1420f, 520f,143f)]
        [TestCase("zephyr-heights", 510f,1515f, 400f,132f)]
        [TestCase("stormforge-reach", 646f,1590f, 539f,164f)]
        [TestCase("frostveil-expanse", 370f,1450f, 398f,145f)]
        [TestCase("dawnspire-sanctuary", 45f,1475f, 565f,183f)]
        [TestCase("umbral-hollow", 580f,1650f, 581f,155f)]
        [TestCase("venomfen-marsh", 345f,1459f, 676f,141f)]
        [TestCase("astral-reverie", 245f,1446f, 611f,211f)]
        public void NewRealmArrivalsAndGuardianFeetMatchTheirReviewedPaintedLandings(string id,
            float arrivalX, float arrivalY, float guardianX, float guardianY)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            Vector2 PaintingPixel(string nodeId)
            {
                Vector2 point = map.Nodes.Single(node => node.Id == nodeId).FieldPosition;
                return new Vector2(point.x * map.ExplorationArt.rect.width, (1f - point.y) * map.ExplorationArt.rect.height);
            }
            Assert.That(Vector2.Distance(PaintingPixel("arrival"), new Vector2(arrivalX, arrivalY)), Is.LessThan(1f),
                "Arrival belongs on its source-painted dock, road or plaza.");
            Assert.That(Vector2.Distance(PaintingPixel("guardian"), new Vector2(guardianX, guardianY)), Is.LessThan(1f),
                "The guardian belongs on the source-painted crown plaza.");
        }

        [TestCase("verdant-reach")]
        [TestCase("emberfall-peaks")]
        [TestCase("astral-reverie")]
        public void EditorMapPreviewRendersTerrainAndCanFrameItsGuardian(string id)
        {
            const string scenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            string capturePath = Path.Combine(Path.GetTempPath(), "aevareth-map-preview-" + Guid.NewGuid().ToString("N") + ".png");
            Texture2D capture = null;
            try
            {
                WorldMapScreen screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                Canvas canvas = screen.GetComponent<Canvas>();
                MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
                screen.PreviewMap(map);
                Assert.That(screen.IsFieldOpen, Is.True, "An editor preview must activate the terrain instead of leaving every view hidden.");
                AdventureFieldView field = canvas.GetComponentsInChildren<AdventureFieldView>(true).Single();
                var terrain = field.GetComponentsInChildren<UnityEngine.UI.Image>(true).Single(image => image.name == "Exploration Field Environment");
                Assert.That(terrain.isActiveAndEnabled, Is.True);
                Assert.That(terrain.sprite, Is.SameAs(map.ExplorationArt));
                Canvas.ForceUpdateCanvases();
                canvas.GetComponent<PortraitFrame>().ApplyLayout();
                field.ApplyLayout();
                screen.FocusNode("guardian", true);
                Vector3 guardian = field.Scroll.content.TransformPoint(field.GetNodePosition("guardian"));
                Vector2 local = field.Scroll.viewport.InverseTransformPoint(guardian);
                Assert.That(field.Scroll.viewport.rect.Contains(local), Is.True, "Guardian focus must move the visible terrain camera.");
                typeof(StartupSceneBuilder).GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { canvas, canvas.worldCamera, 360, 640, capturePath,
                        (Action)(() => screen.FocusNode("guardian", true)) });
                capture = new Texture2D(2, 2);
                Assert.That(ImageConversion.LoadImage(capture, File.ReadAllBytes(capturePath)), Is.True);
                Color32[] pixels = capture.GetPixels32();
                var colors = new HashSet<int>();
                for (int i = 0; i < pixels.Length; i += 17)
                    colors.Add((pixels[i].r >> 4) << 8 | (pixels[i].g >> 4) << 4 | pixels[i].b >> 4);
                Assert.That(colors.Count, Is.GreaterThan(32), "A map render must contain painted terrain, not a solid navy frame.");
            }
            finally
            {
                if (capture != null) UnityEngine.Object.DestroyImmediate(capture);
                if (File.Exists(capturePath)) File.Delete(capturePath);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void FieldsAreWideAndLongAndUseTheirOwnTerrainInTheOverview(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            Assert.That(map.ExplorationArt != null, Is.True, "The authored sprite subasset must still exist after imports.");
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map.ExplorationArt)) as TextureImporter;
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(map.FieldSize.x, Is.GreaterThanOrEqualTo(3200f));
            Assert.That(map.FieldSize.y, Is.GreaterThanOrEqualTo(5500f));
            Assert.That(map.MapArt, Is.SameAs(map.ExplorationArt));
            Assert.That(map.FieldSize.x / map.FieldSize.y,
                Is.EqualTo(map.ExplorationArt.rect.width / map.ExplorationArt.rect.height).Within(0.0001f));
            foreach (MapNodeDefinition node in map.Nodes)
                Assert.That(node.Position, Is.EqualTo(node.FieldPosition), node.Id);
            Assert.That(map.Routes.Length, Is.EqualTo(map.FieldRoutes.Length));
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void OriginalMainRoadRetainsItsNonCombatSpacingWhileAuthoredBranchesAreAdded(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            string[] events = { "keeper", "wild-meadow", "wild-canopy", "lorekeeper", "wild-ruins", "sentinel", "guardian" };
            for (int i = 1; i < events.Length; i++)
            {
                int quiet = QuietDistance(map, events[i - 1], events[i]);
                Assert.That(quiet, Is.InRange(3, 5), events[i - 1] + " to " + events[i]);
            }
            foreach (MapNodeDefinition node in map.Nodes.Where(node => node.Id.StartsWith("trail-")))
            {
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.None));
                Assert.That(node.RewardCoins, Is.Zero, "Walking must not create a coin farm.");
                Assert.That(node.NeighborNodeIds.Count(neighbor=>!neighbor.StartsWith("adv-",StringComparison.Ordinal)), Is.EqualTo(2),
                    "Both original road edges must survive; new authored districts may add reciprocal junctions.");
                if(node.NeighborNodeIds.Any(neighbor=>neighbor.StartsWith("adv-",StringComparison.Ordinal)))
                    Assert.That(node.AdventureId, Is.Not.Empty, "A new branch on an original trail landing must belong to its authored interaction.");
                foreach (string neighbor in node.NeighborNodeIds)
                    Assert.That(map.Nodes.Single(other => other.Id == neighbor).NeighborNodeIds, Does.Contain(node.Id));
            }
        }

        [Test]
        public void AllTenElementalWorldsArePresentAndRetainTheOriginalFireCompanions()
        {
            MapDefinition[] worlds = AssetDatabase.FindAssets("t:MapDefinition", new[] { Maps.TrimEnd('/') })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            Assert.That(worlds.Select(world => world.Element), Is.EquivalentTo(Elements.All));
            MapDefinition fire = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + "emberfall-peaks.asset");
            Assert.That(fire, Is.Not.Null);
            Assert.That(fire.EncounterPool.Select(monster => monster.Id),
                Is.EquivalentTo(new[] { "flampio", "broncalf", "emberlyn", "glovik", "pyrekit" }));
            Assert.That(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Maps.Replace("Maps/", "Monsters/") + "flampio.asset"), Is.Not.Null);
        }

        private static int QuietDistance(MapDefinition map, string start, string end)
        {
            var queue = new Queue<(string id, int quiet)>();
            var visited = new HashSet<string> { start };
            queue.Enqueue((start, 0));
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                foreach (string id in map.Nodes.Single(node => node.Id == item.id).NeighborNodeIds)
                {
                    if (id == end) return item.quiet;
                    MapNodeDefinition next = map.Nodes.Single(node => node.Id == id);
                    if (!next.Id.StartsWith("adv-",StringComparison.Ordinal) && next.Trigger == NodeTrigger.None && visited.Add(id)) queue.Enqueue((id, item.quiet + 1));
                }
            }
            Assert.Fail("No quiet trail connects " + start + " to " + end);
            return -1;
        }

        [Test]
        public void EveryEnabledSceneExistsAndRetainsItsScriptsAfterCleanup()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes.Where(entry => entry.enabled))
                {
                    Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path), Is.Not.Null, entry.path);
                    var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (Component component in root.GetComponentsInChildren<Component>(true))
                            Assert.That(component, Is.Not.Null, "Missing script in " + entry.path + ": " + root.name);
                }
            }
            finally
            {
                if (previous.Any(scene => scene.isActive && scene.isLoaded && !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
