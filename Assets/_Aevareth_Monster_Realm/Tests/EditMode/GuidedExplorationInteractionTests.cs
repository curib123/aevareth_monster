using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class GuidedExplorationInteractionTests
    {
        private Scene _scene;
        private WorldMapScreen _screen;
        private AdventureFieldView _field;
        private WorldSession _session;
        private MapDefinition _map;
        [SetUp] public void SetUp()
        {
            _scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            _screen = _scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            _map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            _session = new WorldSession(); _session.SelectMap(_map);
            typeof(WorldMapScreen).GetField("_session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_screen, _session);
            _screen.PreviewMap(_map);
            _field = _screen.GetComponentInChildren<AdventureFieldView>(true);
        }
        [TearDown] public void TearDown() => EditorSceneManager.CloseScene(_scene, true);

        [Test] public void OptionalGuidedVisitsPreserveTheCanonObjectiveAndUseConnectedSteps()
        {
            _session.VisitNode(_map,"arrival",0);
            Assert.That(_session.TryBeginTravel(_map,"keeper"),Is.True);
            Assert.That(_session.ArriveAtNode(),Is.True);
            Assert.That(_session.CompleteNode(_map,_session.GetCurrentNode(_map)),Is.True);
            _field.Refresh(_map,_session.GetCurrentNode(_map),null,null);
            var canon=ExplorationGuidance.NextStep(_session,_map);
            var current=_session.GetCurrentNode(_map);int coins=_session.Progress.Coins;
            _screen.GuideTo("traveler");
            Assert.That(_screen.HasGuidedVisit,Is.True);
            var step=_screen.GuidedNextStep();Assert.That(step,Is.Not.Null);
            Assert.That(step==current||current.NeighborNodeIds.Contains(step.Id),Is.True);
            Assert.That(_session.GetCurrentNode(_map),Is.SameAs(current));
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins));
            Assert.That(ExplorationGuidance.NextStep(_session,_map),Is.SameAs(canon));
            _screen.OpenWorldSelection();_screen.PreviewMap(_map);
            Assert.That(_screen.HasGuidedVisit,Is.False,"Opening the atlas cancels the optional visit before returning to the canon route.");
            Assert.That(_screen.GuidedNextStep(),Is.SameAs(canon));
        }
        [Test] public void AllWorldsShareAnEditableNodeStyleWithGenerousTouchBounds()
        {
            var style=Resources.Load<ScriptableObject>("Aevareth/UI/ExplorationNodeStyle");
            Assert.That(style,Is.Not.Null,"All worlds need the same Editor-editable node style.");
            var settings=new UnityEditor.SerializedObject(style);
            Assert.That(settings.FindProperty("_markerSize").vector2Value,Is.EqualTo(new Vector2(160,160)));
            Assert.That(settings.FindProperty("_touchTargetSize").vector2Value,Is.EqualTo(new Vector2(176,176)));
        }

        [Test] public void CurrentAndEveryVisibleNeighborAppearWithAuthoritativeTapEligibility()
        {
            MapNodeDefinition current = _session.GetCurrentNode(_map);
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            foreach (MapNodeDefinition node in _map.Nodes.Where(node => _session.IsNodeVisible(_map, node)))
            {
                bool onPath = node == current || current.NeighborNodeIds.Contains(node.Id) && node.NeighborNodeIds.Contains(current.Id);
                Button button = _field.GetStopButton(node.Id);
                if (!onPath) { Assert.That(button, Is.Null, node.Id + " does not need an off-route UI object"); continue; }
                Assert.That(button.transform.parent.gameObject.activeSelf, Is.EqualTo(onPath), node.Id + " visible");
                Assert.That(button.interactable, Is.EqualTo(onPath && _session.CanTravelTo(_map, node, out _)),
                    node.Id + " touch eligibility");
            }
        }

        [Test] public void VisibleFieldLandingsShareIdenticalLargeTapTargets()
        {
            MapNodeDefinition current = _session.GetCurrentNode(_map);
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            foreach (MapNodeDefinition node in new[] { current, next })
            {
                Button stop = _field.GetStopButton(node.Id);
                Assert.That(((RectTransform)stop.transform).sizeDelta, Is.EqualTo(new Vector2(176f, 176f)));
                Assert.That(((RectTransform)stop.transform.parent).sizeDelta, Is.EqualTo(new Vector2(160f, 160f)));
                Assert.That(stop.GetComponent<Graphic>().raycastTarget,Is.True,"The full hit graphic belongs to the Button; its visual target can be a sibling ring.");
                foreach(var graphic in stop.transform.parent.GetComponentsInChildren<Graphic>(true))
                    if(graphic!=stop.GetComponent<Graphic>())Assert.That(graphic.raycastTarget,Is.False,"Decorations must not intercept landing taps: "+graphic.name);
            }
        }

        [Test] public void CurrentActionThenNextConnectedStopCarryTheVisibleGuide()
        {
            AssertGuide(_session.GetCurrentNode(_map).Id);
            _session.VisitNode(_map, _session.GetCurrentNode(_map).Id, 0);
            _field.Refresh(_map, _session.GetCurrentNode(_map), null, null);
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            Assert.That(next, Is.Not.Null);
            Assert.That(next, Is.Not.SameAs(_session.GetCurrentNode(_map)));
            AssertGuide(next.Id);
            Assert.That(_field.GetStopButton(next.Id).interactable, Is.True);
            Assert.That(_session.IsTravelling, Is.False, "Showing directions must not start walking.");
        }

        [Test] public void SavedOptionalConnectionsRemainVisibleAndTappableAtCrossings()
        {
            _session.VisitNode(_map, _session.GetCurrentNode(_map).Id, 0);
            Assert.That(_session.TryBeginTravel(_map, "keeper"), Is.True);
            Assert.That(_session.ArriveAtNode(), Is.True);
            Assert.That(_session.CompleteNode(_map, _map.Nodes.Single(node => node.Id == "keeper")), Is.True);
            _field.Refresh(_map, _session.GetCurrentNode(_map), null, null);
            typeof(AdventureFieldView).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_field, null);
            MapNodeDefinition recommended = ExplorationGuidance.NextStep(_session, _map);
            foreach (MapNodeDefinition node in _map.Nodes.Where(node => _session.CanTravelTo(_map, node, out _)))
            {
                Button stop = _field.GetStopButton(node.Id);
                Assert.That(stop.transform.parent.gameObject.activeSelf, Is.True, node.Id);
                Assert.That(stop.interactable, Is.True, node.Id + " branch tap");
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_field.Scroll.viewport, stop.transform);
                var root = (RectTransform)_field.transform;
                Assert.That(bounds.size.x * 360f / Mathf.Min(root.rect.width,root.rect.height), Is.GreaterThanOrEqualTo(44f), node.Id + " mobile touch width");
            }
            Vector2 hero = _field.Scroll.content.anchoredPosition +
                _field.HeroMapPosition * _field.Scroll.content.localScale.x;
            Assert.That(hero.x, Is.InRange(24f, _field.Scroll.viewport.rect.width - 24f));
            Assert.That(hero.y, Is.InRange(24f, _field.Scroll.viewport.rect.height - 24f));
            typeof(AdventureFieldView).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_field, null);
            MapNodeDefinition guide = ExplorationGuidance.NextStep(_session, _map);
            RectTransform landing = _field.GetStopButton(guide.Id).transform.parent as RectTransform;
            RectTransform plate = landing.Find("Field Location Nameplate") as RectTransform;
            Vector2 center = landing.anchoredPosition + plate.anchoredPosition;
            Rect caption = new Rect(center - plate.rect.size * .5f, plate.rect.size);
            Vector2 heroMap = _field.HeroMapPosition;
            Assert.That(caption.Overlaps(new Rect(heroMap + new Vector2(-64, 0), new Vector2(128, 128))), Is.False,
                "The NEXT plaque must leave the chibi avatar visible at a branch.");
        }
        private void AssertGuide(string id)
        {
            Transform root = _field.GetStopButton(id).transform.parent;
            Text type = root.Find("Field Location Type").GetComponent<Text>();
            Assert.That(type.gameObject.activeSelf, Is.True);
            Assert.That(type.text, Does.StartWith(id == _session.GetCurrentNode(_map).Id ? "HERE" : "NEXT"));
            Assert.That(root.Find("Current Location Halo").GetComponent<Image>().enabled, Is.True);
        }
    }
}
