using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationNodeFlowTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private Scene _scene;
        private WorldMapScreen _screen;
        private AdventureFieldView _field;
        private WorldSession _session;
        private MapDefinition _map;

        [SetUp] public void SetUp()
        {
            _scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            _screen = _scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            _map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            _session = new WorldSession(); _session.SelectMap(_map);
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, _session);
            _screen.PreviewMap(_map);
            _field = _screen.GetComponentInChildren<AdventureFieldView>(true);
        }

        [TearDown] public void TearDown() => EditorSceneManager.CloseScene(_scene, true);

        [Test] public void ExplorationRestoresSharedChromeAndRemovesMovementContinue()
        {
            var data = new SerializedObject(_field);
            var header = (RectTransform)data.FindProperty("_gildedHeader").objectReferenceValue;
            var navigation = (RectTransform)data.FindProperty("_navigation").objectReferenceValue;
            Assert.That(header.gameObject.activeInHierarchy, Is.True, "Keep the existing shared header.");
            Assert.That(header.GetComponent<CelestialHeader>(), Is.Not.Null);
            Assert.That(navigation.gameObject.activeInHierarchy, Is.True, "Keep the shared destination dock.");
            Assert.That(navigation.GetComponent<CelestialNavigation>(), Is.Not.Null);
            foreach (string key in new[] { "_gildedProfileButton", "_gildedBagButton", "_gildedSettingsButton", "_gildedHomeButton", "_worldButton", "_codexButton" })
            {
                var action = data.FindProperty(key).objectReferenceValue as Button;
                Assert.That(action, Is.Not.Null, key + " must reference its existing shared control.");
                Assert.That(action.gameObject.activeInHierarchy, Is.True, key);
            }
            foreach (string key in new[] { "_guideButton", "_exploreButton" })
            {
                var obsolete = data.FindProperty(key).objectReferenceValue as Button;
                Assert.That(obsolete == null || !obsolete.gameObject.activeInHierarchy, Is.True, key);
            }
        }

        [Test] public void EveryPermittedNeighborAtACrossingIsVisibleAndIndependentlyTappable()
        {
            _session.VisitNode(_map, "arrival", 0);
            Assert.That(_session.TryBeginTravel(_map, "keeper"), Is.True);
            Assert.That(_session.ArriveAtNode(), Is.True);
            Assert.That(_session.CompleteNode(_map, _session.GetCurrentNode(_map)), Is.True);
            _field.Refresh(_map, _session.GetCurrentNode(_map), null, null);
            var current = _session.GetCurrentNode(_map);
            var neighbors = _map.Nodes.Where(n => n != current && _session.IsNodeVisible(_map, n) && _session.CanTravelTo(_map, n, out _)).ToArray();
            Assert.That(neighbors.Length, Is.GreaterThanOrEqualTo(2), "Exercise a real branching junction.");
            foreach (var node in neighbors)
            {
                var button = _field.GetStopButton(node.Id);
                Assert.That(button.gameObject.activeInHierarchy, Is.True, node.Id);
                Assert.That(button.interactable, Is.True, node.Id);
            }
            foreach (var node in _map.Nodes.Where(n => !_session.CanTravelTo(_map, n, out _)))
            {
                var button = _field.GetStopButton(node.Id);
                Assert.That(button == null || !button.interactable, Is.True, node.Id + " remains blocked");
            }
        }

        [TestCase(NodeTrigger.Treasure)] [TestCase(NodeTrigger.Portal)]
        public void NonCharacterTriggersHaveAuthoredPngArtwork(NodeTrigger trigger)
        {
            var method = typeof(AdventureFieldView).GetMethod("NodePortrait", BindingFlags.Instance | BindingFlags.NonPublic);
            var sprite = (Sprite)method.Invoke(_field, new object[] { new MapNodeDefinition { Id = "art-probe", Trigger = trigger } });
            Assert.That(sprite, Is.Not.Null, trigger + " needs suitable retained PNG art beside the landing.");
            Assert.That(AssetDatabase.GetAssetPath(sprite), Does.EndWith(".png"));
        }

        [Test] public void FieldMarkersAreReusableAuthoredPrefabInstances()
        {
            var data = new SerializedObject(_field);
            var roots = data.FindProperty("_stopRoots");
            int maximum = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Max(m => m.Nodes.Max(n => n.NeighborNodeIds.Length) + 1);
            Assert.That(roots.arraySize, Is.GreaterThanOrEqualTo(maximum), "Author capacity before runtime; do not construct map UI during play.");
            var root = (RectTransform)roots.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(PrefabUtility.IsPartOfPrefabInstance(root), Is.True);
            Assert.That(root.GetComponentInChildren<FieldNodeView>(true), Is.Not.Null);
            Assert.That(root.GetComponentInChildren<Button>(true), Is.TypeOf<FieldNodeButton>());
            Assert.That(root.Find("Route Direction"), Is.Not.Null);
            Assert.That(root.Find("Current Location Halo"), Is.Not.Null);
            Assert.That(root.Find("Field Location Type"), Is.Not.Null);
        }

        [Test] public void CameraFramesEveryCrossingDestinationInsideTheUsableViewport()
        {
            Canvas.ForceUpdateCanvases(); _field.ApplyLayout();
            var camera = _field.GetComponentInChildren<AdventureFieldCamera>(true);
            var method = typeof(AdventureFieldCamera).GetMethod("FocusDestinations");
            Assert.That(method, Is.Not.Null, "A crossing must frame every selectable direction.");
            var player = new Vector2(1600, 2600);
            var destinations = new[] { new Vector2(900, 3000), new Vector2(2300, 3000), new Vector2(1600, 1600) };
            method.Invoke(camera, new object[] { player, destinations, true });
            var safe = (Rect)typeof(AdventureFieldCamera).GetField("_safeArea", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(camera);
            TestContext.WriteLine("FIELD_LAYOUT root=" + ((RectTransform)_field.transform).rect + " viewport=" + _field.Scroll.viewport.rect + " safe=" + safe);
            Assert.That(safe.width, Is.GreaterThan(300f)); Assert.That(safe.height, Is.GreaterThan(200f));
            foreach (var point in destinations.Concat(new[] { player }))
            {
                Vector2 projected = _field.Scroll.content.anchoredPosition + point * _field.Scroll.content.localScale.x;
                Assert.That(projected.x, Is.InRange(safe.xMin + 70, safe.xMax - 70));
                Assert.That(projected.y, Is.InRange(safe.yMin + 70, safe.yMax - 70));
            }
        }

        [Test] public void VisibleLandingAndAdventurerShareTheSameGroundAnchor()
        {
            var current = _session.GetCurrentNode(_map);
            var marker = (RectTransform)_field.GetStopButton(current.Id).transform.parent;
            var landing = (RectTransform)marker.Find("Golden Field Landing");
            var avatar = _field.GetComponentInChildren<ExplorationAvatarView>(true);
            Assert.That(Vector3.Distance(_field.Scroll.content.InverseTransformPoint(landing.TransformPoint(landing.rect.center)),
                _field.Scroll.content.InverseTransformPoint(avatar.GroundPoint)),
                Is.LessThan(.1f), "The visible landing, path endpoint and character's feet must agree.");
        }

        [Test] public void WildArtworkUsesTheExistingEncounterSeedWithoutRollingOrAwardingAnything()
        {
            var node = _map.Nodes.First(n => n.Trigger == NodeTrigger.Wild);
            int seed = _screen.GetEncounterSeed(node.Id);
            var random = Random.state; int coins = _session.Progress.Coins;
            var completed = _session.Progress.CompletedNodes.ToArray(); var seen = _session.Progress.SeenMonsterIds.ToArray();
            var expected = _session.GetWildPreview(_map, node, seed).GetFrontForLevel(node.Level);
            var method = typeof(AdventureFieldView).GetMethod("NodePortrait", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method.Invoke(_field, new object[] { node }), Is.SameAs(expected));
            Assert.That(method.Invoke(_field, new object[] { node }), Is.SameAs(expected));
            Assert.That(Random.state, Is.EqualTo(random));
            Assert.That(_session.Progress.Coins, Is.EqualTo(coins));
            Assert.That(_session.Progress.CompletedNodes, Is.EqualTo(completed));
            Assert.That(_session.Progress.SeenMonsterIds, Is.EqualTo(seen));
            Assert.That(_session.Encounter, Is.Null);
        }

        [Test] public void DistantRoutesStayTappableAtTheirPaintedRoadPositions()
        {
            _session.VisitNode(_map,"arrival",0); Assert.That(_session.TryBeginTravel(_map,"keeper"),Is.True);
            Assert.That(_session.ArriveAtNode(),Is.True); Assert.That(_session.CompleteNode(_map,_session.GetCurrentNode(_map)),Is.True);
            _field.Refresh(_map,_session.GetCurrentNode(_map),null,null);
            Canvas.ForceUpdateCanvases(); _field.ApplyLayout();
            typeof(AdventureFieldView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(_field,null);
            int grounded=0;
            foreach(var node in _map.Nodes.Where(n=>n!=_session.GetCurrentNode(_map)&&_session.CanTravelTo(_map,n,out _)))
            {
                var button=_field.GetStopButton(node.Id);var rect=(RectTransform)button.transform;
                Vector2 point=RectTransformUtility.WorldToScreenPoint(_screen.GetComponent<Canvas>().worldCamera,rect.TransformPoint(rect.rect.center));
                Assert.That(_field.ResolvePointerNode(point),Is.EqualTo(node.Id),node.Id+" must own its actual tap center.");
                grounded++;
                var landing = (RectTransform)button.transform.parent;
                Assert.That(landing.parent, Is.SameAs(_field.Scroll.content));
                Assert.That(landing.anchoredPosition, Is.EqualTo(_field.GetNodePosition(node.Id)));
                Assert.That(landing.Find("Route Direction").gameObject.activeSelf, Is.False);
                Vector2 visible = _field.Scroll.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                Assert.That(_field.Scroll.viewport.rect.Contains(visible), Is.True, node.Id + " must stay inside the viewport.");
            }
            Assert.That(grounded,Is.GreaterThan(1),"Exercise multiple connected road choices.");
        }
    }
}
