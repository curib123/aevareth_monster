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
using TMPro;
using UnityEditor;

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
            var dialogue=Object.Instantiate(Resources.Load<GameObject>("Aevareth/UI/StoryDialogue"),_root.transform).GetComponent<StoryDialogueView>();
            var binding=new SerializedObject(_view);binding.FindProperty("_dialogue").objectReferenceValue=dialogue;binding.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_root);Object.DestroyImmediate(_map);Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_commerce);Object.DestroyImmediate(_monster);
        }

        private void Open() => _view.Open(_session,_catalog,_activity,_monster.Id,new[]{_monster},null,null,null);
        private TextMeshProUGUI Reading => _root.GetComponentsInChildren<TextMeshProUGUI>().Single();

        [Test] public void ConversationPresentsTheFullOriginalStoryWithoutSavingOrDetailsControls()
        {
            var saved=_session.Progress;Open();
            Assert.That(Reading.text,Is.EqualTo(_activity.Prompt));
            Assert.That(_root.GetComponentsInChildren<Button>(),Is.Empty);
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
            _view.Choose(1);
            Assert.That(_session.Progress.HasStoryFlag(AdventureFlags.Choice(_activity.Id,"b")),Is.True);
            Assert.That(_session.Progress.HasStoryFlag(AdventureFlags.Choice(_activity.Id,"a")),Is.False);
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins+10));
            _view.Choose(1);
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins+10));
        }

        [Test] public void AcceptedChoiceShowsItsResponseWithoutRepeatingTheWholeConversation()
        {
            Open();_view.Choose(0);
            Assert.That(_session.IsAdventureComplete(_activity.Id),Is.True);
            Assert.That(Reading.text,Is.EqualTo(_activity.Choices[0].Response));
            Assert.That(_view.IsOpen,Is.True);
        }

        [Test] public void FirstJourneyExplainsPhysicalControlsAndJournalDirectionsBeforeBattle()
        {
            var prefab=Resources.Load<GameObject>("Aevareth/UI/FirstJourneyExperience");
            var instance=Object.Instantiate(prefab,_root.transform);
            var tutorial=instance.GetComponentInChildren<FirstWorldTutorialView>(true);
            tutorial.Present(1,"Aelia","Leafkit",null,null);
            string controls=string.Join(" ",tutorial.GetComponentsInChildren<TextMeshProUGUI>().Select(t=>t.text));
            Assert.That(controls,Does.Contain("left or right").And.Contain("swipe").And.Contain("jump").And.Contain("reach them"));
            tutorial.Present(2,"Aelia","Leafkit",null,null);
            string text=string.Join(" ",tutorial.GetComponentsInChildren<TextMeshProUGUI>().Select(t=>t.text));
            Assert.That(text,Does.Contain("Journal").And.Contain("Visit").And.Contain("walk there").And.Contain("Atlas").And.Not.Contain("four equipped moves"));
        }

    }
}
