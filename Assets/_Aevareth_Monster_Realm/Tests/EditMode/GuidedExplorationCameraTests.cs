using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class GuidedExplorationCameraTests
    {
        private GameObject _root;
        private ScrollRect _scroll;
        private AdventureFieldCamera _camera;
        [SetUp] public void SetUp()
        {
            _root = new GameObject("Portrait camera", typeof(RectTransform), typeof(ScrollRect));
            var viewport = _root.GetComponent<RectTransform>();
            viewport.sizeDelta = new Vector2(1080, 1920);
            var content = new GameObject("Terrain", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = Vector2.zero;
            content.sizeDelta = new Vector2(3200, 5800);
            _scroll = _root.GetComponent<ScrollRect>();
            _scroll.viewport = viewport; _scroll.content = content;
            _camera = _root.AddComponent<AdventureFieldCamera>();
            _camera.Configure(_scroll);
        }
        [TearDown] public void TearDown() => Object.DestroyImmediate(_root);

        [Test] public void ExplorationRejectsBothDragAxesWheelAndInertia()
        {
            Assert.That(_scroll.horizontal || _scroll.vertical || _scroll.inertia, Is.False);
            Assert.That(_scroll.scrollSensitivity, Is.Zero);
        }

        [Test] public void BranchFramingCentersNarrowTerrainInALandscapeViewport()
        {
            _scroll.viewport.sizeDelta = new Vector2(1920, 1080);
            _camera.SetSafeArea(new Rect(24, 24, 1872, 1032));
            var player = new Vector2(1600, 1200);
            _camera.FocusDestinations(player, new[] { new Vector2(1600, 4000) }, true);
            Vector2 projected = _scroll.content.anchoredPosition + player * _scroll.content.localScale.x;
            Assert.That(projected.x, Is.EqualTo(960f).Within(.1f), "A narrow painting must not pin the field's subjects to the left edge of a wide host.");
        }

        [Test] public void ExplorationKeepsAReadablePaintedCameraForDistantConnectedRoutes()
        {
            _camera.FocusExploration(new Vector2(1600,2200),new[]{new Vector2(1600,5500)},true);
            Assert.That(_scroll.content.localScale.x,Is.GreaterThanOrEqualTo(.9f));
            AssertVisible(new Vector2(1600,2200),"The adventurer remains in view; distant routes use authored edge markers.");
        }

        [Test] public void ExplicitFocusCentersTheSubjectsInsideTheUnobscuredViewport()
        {
            var point=new Vector2(1600,2500);_camera.Focus(point,true);
            Vector2 projected=_scroll.content.anchoredPosition+(point+Vector2.up*30f)*_scroll.content.localScale.x;
            Assert.That(projected.x,Is.EqualTo(540f).Within(.01f));Assert.That(projected.y,Is.EqualTo(965f).Within(.01f));
        }

        [TestCase("verdant-reach")][TestCase("tideglass-coast")][TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")][TestCase("stormforge-reach")][TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")][TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")][TestCase("astral-reverie")]
        public void EveryConnectedDestinationAndAvatarFitBetweenPortraitOverlays(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
            _scroll.content.sizeDelta = map.FieldSize;
            foreach (MapNodeDefinition from in map.Nodes)
                foreach (string neighbor in from.NeighborNodeIds)
                {
                    MapNodeDefinition to = map.Nodes.Single(node => node.Id == neighbor);
                    Vector2 player = Vector2.Scale(from.FieldPosition, map.FieldSize);
                    Vector2 destination = Vector2.Scale(to.FieldPosition, map.FieldSize);
                    Frame(player, destination);
                    AssertVisible(player, from.Id + " avatar");
                    AssertVisible(destination, to.Id + " destination");
                    Assert.That(_scroll.content.localScale.x, Is.EqualTo(_scroll.content.localScale.y));
                    Assert.That(_scroll.content.anchoredPosition.x, Is.InRange(
                        Mathf.Min(0, 1080 - map.FieldSize.x * _scroll.content.localScale.x) - 135.1f, 135.1f));
                    Assert.That(_scroll.content.anchoredPosition.y, Is.InRange(
                        Mathf.Min(0, 1920 - map.FieldSize.y * _scroll.content.localScale.y) - 450.1f, 400.1f));
                }
        }

        [Test] public void GuidedCameraKeepsTheAdventurerLargeEvenForADistantStop()
        {
            Vector2 player = new Vector2(1500f, 2200f);
            _camera.FocusGuided(player, new Vector2(1500f, 5200f), true);
            Assert.That(_scroll.content.localScale.x, Is.InRange(1.32f, 1.65f));
            Vector2 projected = _scroll.content.anchoredPosition + player * _scroll.content.localScale.x;
            Assert.That(projected.x, Is.InRange(45f, 1035f));
            Assert.That(projected.y, Is.InRange(300f, 1630f));
        }

        [Test] public void GuidedZoomUsesTheInspectorSettingWithoutAHiddenRuntimeFloor()
        {
            var settings = new SerializedObject(_camera);
            settings.FindProperty("_guidedZoom").floatValue = 1.24f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            _camera.FocusGuided(new Vector2(1500, 2200), new Vector2(1500, 5200), true);
            Assert.That(_scroll.content.localScale.x, Is.EqualTo(1.24f).Within(.001f));
        }

        [Test] public void GuidedFollowKeepsTheAvatarInsideTheSafeAreaWhileEasing()
        {
            var settings = new SerializedObject(_camera);
            settings.FindProperty("_easeTime").floatValue = 1000f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            _camera.FocusGuided(new Vector2(1500, 2200), new Vector2(1500, 2500), true);
            _camera.FollowGuided(new Vector2(2700, 5000), new Vector2(2800, 5400));
            typeof(AdventureFieldCamera).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_camera, null);
            AssertVisible(new Vector2(2700, 5000), "Moving adventurer");
            Assert.That(_scroll.content.localScale.x, Is.EqualTo(1.32f).Within(.001f));
        }

        [Test] public void CloseStopsDoNotMoveAnAlreadyComfortableCamera()
        {
            Frame(new Vector2(1500, 2400), new Vector2(1750, 2700));
            Vector2 before = _scroll.content.anchoredPosition;
            Frame(new Vector2(1510, 2410), new Vector2(1750, 2700));
            Assert.That(Vector2.Distance(before, _scroll.content.anchoredPosition), Is.LessThan(.01f));
        }

        private void Frame(Vector2 player, Vector2 destination)
        {
            MethodInfo method = typeof(AdventureFieldCamera).GetMethod("FocusPair");
            Assert.That(method, Is.Not.Null, "The camera must fit both player and next destination.");
            method.Invoke(_camera, new object[] { player, destination, true });
        }
        private void AssertVisible(Vector2 point, string label)
        {
            Vector2 screen = _scroll.content.anchoredPosition + point * _scroll.content.localScale.x;
            Assert.That(screen.x, Is.InRange(45f, 1035f), label);
            Assert.That(screen.y, Is.InRange(300f, 1630f), label + " must clear the footer and quest HUD");
        }
    }
}
