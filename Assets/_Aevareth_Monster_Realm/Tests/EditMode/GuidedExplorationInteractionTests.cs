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

        [Test] public void NearbyListsOffscreenDetoursAndReturnsToGuidedWithoutChangingProgress()
        {
            _session.VisitNode(_map,"arrival",0);
            Assert.That(_session.TryBeginTravel(_map,"keeper"),Is.True);
            Assert.That(_session.ArriveAtNode(),Is.True);
            Assert.That(_session.CompleteNode(_map,_session.GetCurrentNode(_map)),Is.True);
            _field.Refresh(_map,_session.GetCurrentNode(_map),null,null);
            var saved=_session.Progress;
            var next=ExplorationGuidance.NextStep(_session,_map);
            ((Button)typeof(AdventureFieldView).GetField("_exploreButton",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(_field)).onClick.Invoke();
            var nearby=_screen.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name=="NearbyStop_traveler");
            Assert.That(nearby,Is.Not.Null,"A close camera needs a readable list for valid offscreen detours.");
            Assert.That(nearby.interactable,Is.True);
            Assert.That(_screen.IsModalOpen,Is.True);
            Assert.That(_screen.CanOpenCommerce,Is.False,"The header bag and settings must remain behind Nearby's modal input owner.");
            _screen.GetComponentsInChildren<Button>().Single(b=>b.name=="NearbyGuidedButton").onClick.Invoke();
            Assert.That(_session.Progress,Is.SameAs(saved));
            Assert.That(ExplorationGuidance.NextStep(_session,_map),Is.SameAs(next));
            foreach(var node in _map.Nodes)
                Assert.That(_field.GetStopButton(node.Id).transform.parent.gameObject.activeSelf,
                    Is.EqualTo(node==_session.GetCurrentNode(_map)||node==next),node.Id);
        }

        [Test] public void AllWorldsShareAnEditableNodeStyleWithGenerousTouchBounds()
        {
            var style=Resources.Load<ScriptableObject>("Aevareth/UI/ExplorationNodeStyle");
            Assert.That(style,Is.Not.Null,"All worlds need the same Editor-editable node style.");
            var settings=new UnityEditor.SerializedObject(style);
            Assert.That(settings.FindProperty("_markerSize").vector2Value,Is.EqualTo(new Vector2(160,160)));
            Assert.That(settings.FindProperty("_touchTargetSize").vector2Value,Is.EqualTo(new Vector2(176,176)));
        }

        [Test] public void OnlyCurrentAndRecommendedNextStopAppearAndAcceptTaps()
        {
            MapNodeDefinition current = _session.GetCurrentNode(_map);
            MapNodeDefinition next = ExplorationGuidance.NextStep(_session, _map);
            foreach (MapNodeDefinition node in _map.Nodes.Where(node => _session.IsNodeVisible(_map, node)))
            {
                bool onPath = node == current || node == next;
                Button button = _field.GetStopButton(node.Id);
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

        [Test] public void SavedOptionalConnectionsRemainAvailableWhileTheFieldIsLinear()
        {
            _session.VisitNode(_map, _session.GetCurrentNode(_map).Id, 0);
            Assert.That(_session.TryBeginTravel(_map, "keeper"), Is.True);
            Assert.That(_session.ArriveAtNode(), Is.True);
            Assert.That(_session.CompleteNode(_map, _map.Nodes.Single(node => node.Id == "keeper")), Is.True);
            _field.Refresh(_map, _session.GetCurrentNode(_map), null, null);
            Assert.That(_field.Scroll.content.localScale.x, Is.GreaterThanOrEqualTo(0.85f),
                "A branching trail must not force a tiny zoomed-out camera.");
            MapNodeDefinition recommended = ExplorationGuidance.NextStep(_session, _map);
            foreach (MapNodeDefinition node in _map.Nodes.Where(node => _session.CanTravelTo(_map, node, out _)))
            {
                Button stop = _field.GetStopButton(node.Id);
                bool guided = node == _session.GetCurrentNode(_map) || node == recommended;
                Assert.That(stop.transform.parent.gameObject.activeSelf, Is.EqualTo(guided), node.Id);
                Assert.That(stop.interactable, Is.EqualTo(guided), node.Id + " guided tap");
            }
            Vector2 hero = _field.Scroll.content.anchoredPosition +
                _field.HeroMapPosition * _field.Scroll.content.localScale.x;
            Assert.That(hero.x, Is.InRange(45f, 1035f));
            Assert.That(hero.y, Is.InRange(300f, 1630f));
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
            Assert.That(type.text, Does.StartWith("NEXT"));
            Assert.That(root.Find("Current Location Halo").GetComponent<Image>().enabled, Is.True);
        }
    }
}
