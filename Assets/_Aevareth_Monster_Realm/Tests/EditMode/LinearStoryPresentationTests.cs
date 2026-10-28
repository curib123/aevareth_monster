using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class LinearStoryPresentationTests
    {
        private GameObject _root;
        private MapDefinition _map;
        private RealmAdventureCatalog _catalog;
        private CommerceCatalog _commerce;
        private MonsterDefinition _monster;
        private WorldSession _session;
        private AdventureActivity _activity;
        private AdventureActivityView _view;

        [SetUp] public void SetUp()
        {
            _root = new GameObject("Story presentation fixture", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_root.transform).sizeDelta = new Vector2(1080,1920);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>(); _monster.Id="leafkit"; _monster.MaxHp=100;
            _map=ScriptableObject.CreateInstance<MapDefinition>(); _map.Id="story-presentation";
            _map.Nodes=new[]{new MapNodeDefinition{Id="study",AdventureId="listen"}};
            _activity=new AdventureActivity{Id="listen",NodeId="study",MapId=_map.Id,Title="A ranger's lantern",Kind=AdventureKind.Discovery,
                Prompt="A ranger found the broken lantern beside the bridge. The glass still carries the old keeper's seal. "+
                    "The village has kept a long account of the bridge and every traveler who crossed it, with records of their repairs, their promises, and the shelters waiting along the road. "+
                    "Ask the keeper to preserve the original account before carrying the lantern to the next refuge.",
                Choices=new[]{new AdventureChoice{Id="listen",Caption="Hear the ranger",Response="The ranger entrusts the lantern to your care."}}};
            _catalog=ScriptableObject.CreateInstance<RealmAdventureCatalog>();_catalog.Activities=new[]{_activity};
            _catalog.Chapters=new[]{new RealmChapter{MapId=_map.Id,MainActivityIds=new[]{_activity.Id}}};
            _commerce=CommerceCatalog.CreateDefaults();_session=new WorldSession();_session.SelectMap(_map);
            Assert.That(_session.TryInitializeAdventure(_catalog,_commerce,_monster.Id,new[]{_monster}),Is.True);
            _session.GetAdventureActivity(_map,_map.Nodes[0]);
            _view=_root.AddComponent<AdventureActivityView>();
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_root);Object.DestroyImmediate(_map);Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_commerce);Object.DestroyImmediate(_monster);
        }

        private void Open() => _view.Open(_session,_catalog,_activity,_monster.Id,new[]{_monster},null,null,null);
        private Text Reading => _root.GetComponentsInChildren<Text>().Single(t=>t.name=="Authored Activity Prompt");

        [Test] public void NonPuzzleConversationIsBriefAndItsFullOriginalStoryCanBeReadWithoutSaving()
        {
            Open();var saved=_session.Progress;
            Assert.That(Reading.text.Length,Is.LessThan(300));
            Assert.That(_activity.Prompt,Does.StartWith(Reading.text));
            var details=_root.GetComponentsInChildren<Button>().SingleOrDefault(b=>b.name=="Activity Story Details");
            Assert.That(details,Is.Not.Null);details.onClick.Invoke();
            Assert.That(Reading.text,Is.EqualTo(_activity.Prompt));
            Assert.That(_session.Progress,Is.SameAs(saved));
        }

        [Test] public void PuzzleRetainsItsCompleteQuestionAndEvidence()
        {
            _activity.Kind=AdventureKind.Puzzle;Open();
            Assert.That(Reading.text,Is.EqualTo(_activity.Prompt));
        }

        [Test] public void ContinueHonorsTheEligibleAlternativeAlreadyRecordedInAnExistingSave()
        {
            _activity.RewardCoins=10;
            _activity.Choices=new[]{
                new AdventureChoice{Id="a",RequiredFlags=new[]{"saved-a"}},
                new AdventureChoice{Id="b",RequiredFlags=new[]{"saved-b"},Response="The second road remains your saved road."}};
            typeof(WorldProgress).GetMethod("GrantStoryFlag",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(_session.Progress,new object[]{"saved-b"});
            int coins=_session.Progress.Coins;Open();
            _root.GetComponentsInChildren<Button>().Single(button=>button.name=="Continue Adventure Activity").onClick.Invoke();
            Assert.That(_session.Progress.HasStoryFlag(AdventureFlags.Choice(_activity.Id,"b")),Is.True);
            Assert.That(_session.Progress.HasStoryFlag(AdventureFlags.Choice(_activity.Id,"a")),Is.False);
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins+10));
            _root.GetComponentsInChildren<Button>().Single(button=>button.name=="Continue Adventure Activity").onClick.Invoke();
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins+10));
        }

        [Test] public void AcceptedChoiceShowsItsResponseWithoutRepeatingTheWholeConversation()
        {
            Open();_view.Choose(0);
            Assert.That(_session.IsAdventureComplete(_activity.Id),Is.True);
            Assert.That(Reading.text,Is.EqualTo(_activity.Choices[0].Response));
            Assert.That(_root.GetComponentsInChildren<Button>().Any(b=>b.name=="Continue Adventure Activity"),Is.True);
        }

        [Test] public void FirstJourneyExplainsOptionalTravelBeforeIntroducingBattleControls()
        {
            var prefab=Resources.Load<GameObject>("Aevareth/UI/FirstJourneyExperience");
            var instance=Object.Instantiate(prefab,_root.transform);
            var tutorial=instance.GetComponentInChildren<FirstWorldTutorialView>(true);
            tutorial.Present(2,"Aelia","Leafkit",null,null);
            string text=string.Join(" ",tutorial.GetComponentsInChildren<Text>().Select(t=>t.text));
            Assert.That(text,Does.Contain("Side quests").And.Contain("Visit").And.Not.Contain("NEARBY").And.Not.Contain("four equipped moves"));
        }

        [Test] public void EveryEventTypeHasADistinctBoundedNativeIconFromTheSharedStyle()
        {
            var style=Resources.Load<ScriptableObject>("Aevareth/UI/ExplorationNodeStyle");
            Assert.That(style,Is.Not.Null);
            var symbolFor=style.GetType().GetMethod("SymbolFor");Assert.That(symbolFor,Is.Not.Null);
            var icon=new GameObject("Event icon",typeof(RectTransform),typeof(CanvasRenderer),typeof(MapElementGraphic));
            icon.transform.SetParent(_root.transform,false);((RectTransform)icon.transform).sizeDelta=new Vector2(100,100);
            var graphic=icon.GetComponent<MapElementGraphic>();
            var signatures=new HashSet<string>();
            var cases=new[]{(NodeTrigger.None,AdventureKind.Discovery),(NodeTrigger.Npc,(AdventureKind? )null),
                (NodeTrigger.Wild,(AdventureKind?)null),(NodeTrigger.Treasure,(AdventureKind?)null),
                (NodeTrigger.None,(AdventureKind?)AdventureKind.Camp),(NodeTrigger.Boss,(AdventureKind?)null),(NodeTrigger.Portal,(AdventureKind?)null)};
            foreach(var entry in cases)
            {
                var node=new MapNodeDefinition{Trigger=entry.Item1};
                var activity=entry.Item2.HasValue?new AdventureActivity{Kind=entry.Item2.Value}:null;
                graphic.Symbol=(MapNodeSymbol)symbolFor.Invoke(style,new object[]{node,activity,false});
                using(var vertices=new VertexHelper())
                {
                    typeof(MapElementGraphic).GetMethod("OnPopulateMesh",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(VertexHelper)},null).Invoke(graphic,new object[]{vertices});
                    var stream=new List<UIVertex>();vertices.GetUIVertexStream(stream);
                    Assert.That(stream.Count,Is.InRange(3,1500));
                    Assert.That(signatures.Add(string.Join(";",stream.Select(v=>v.position.ToString("F3")))),Is.True,entry.ToString());
                    foreach(var vertex in stream)
                    {Assert.That(vertex.position.x,Is.InRange(-50,50));Assert.That(vertex.position.y,Is.InRange(-50,50));}
                }
            }
        }
    }
}
