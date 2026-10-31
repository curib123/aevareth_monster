using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionCollectionNavigationTests
    {
        private readonly List<MonsterDefinition> _catalog = new List<MonsterDefinition>();
        private GameObject _canvas;
        private EventSystem _events, _previousEvents;
        private CompanionCollectionView _collection;
        private string _directory, _path;
        private string _detailsId;
        private Action _detailsClosed;

        [SetUp] public void SetUp()
        {
            _detailsId = null; _detailsClosed = null;
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-collection-navigation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _canvas = new GameObject("Collection Navigation Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 1920);
            MethodInfo build = typeof(HomeSceneBuilder).GetMethod("BuildCollection", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(build, Is.Not.Null);
            _collection = (CompanionCollectionView)build.Invoke(null, new object[] { (RectTransform)_canvas.transform, null, null, null });
            _previousEvents = EventSystem.current;
            _events = new GameObject("Collection Navigation Test Events", typeof(EventSystem)).GetComponent<EventSystem>();
            // EventSystem.current accepts only systems registered by OnEnable. EditMode
            // does not dispatch that lifecycle for this ordinary MonoBehaviour.
            if (!IsRegistered(_events)) InvokeEventLifecycle(_events, "OnEnable");
            EventSystem.current = _events;
        }

        [TearDown] public void TearDown()
        {
            _collection?.Close();
            if (_events != null) _events.SetSelectedGameObject(null);
            if (_canvas != null) Object.DestroyImmediate(_canvas);
            if (_events != null)
            {
                if (IsRegistered(_events)) InvokeEventLifecycle(_events, "OnDisable");
                Object.DestroyImmediate(_events.gameObject);
            }
            if (_previousEvents != null && IsRegistered(_previousEvents)) EventSystem.current = _previousEvents;
            foreach (MonsterDefinition monster in _catalog) Object.DestroyImmediate(monster); _catalog.Clear();
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void FourteenDownMovesVisitFourteenFurtherCompanionsWithoutEnteringTheTrainingColumn()
        {
            Open(15);
            _events.SetSelectedGameObject(Row(0).gameObject);
            for (int i = 1; i < _catalog.Count; i++)
            {
                Move(MoveDirection.Down);
                Assert.That(_events.currentSelectedGameObject, Is.SameAs(Row(i).gameObject));
            }
            Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(CloseButton.gameObject));
            Move(MoveDirection.Up);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Row(14).gameObject));
            for (int i = 13; i >= 0; i--)
            {
                Move(MoveDirection.Up);
                Assert.That(_events.currentSelectedGameObject, Is.SameAs(Row(i).gameObject));
            }
            Move(MoveDirection.Up);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(CloseButton.gameObject));
            Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Row(0).gameObject));
        }

        [Test]
        public void HorizontalMovesChooseMonsterDetailsAndVerticalMovesPreserveThatColumn()
        {
            Open(3);
            _events.SetSelectedGameObject(Row(0).gameObject);
            Move(MoveDirection.Right);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Train(0).gameObject));
            Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Train(1).gameObject));
            Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Train(2).gameObject));
            Move(MoveDirection.Up);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Train(1).gameObject));
            Move(MoveDirection.Left);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(Row(1).gameObject));
            Assert.That(_detailsId, Is.Null, "Moving focus never activates a companion or opens details.");
            Assert.That(new WorldSession(_path).Progress.ActiveMonsterId, Is.Empty);
            _events.SetSelectedGameObject(Train(0).gameObject); Move(MoveDirection.Up);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(CloseButton.gameObject));
            _events.SetSelectedGameObject(Train(2).gameObject); Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(CloseButton.gameObject));
        }

        [Test]
        public void DetailRedirectReturnsToTheSameRowAndScrollWithoutSelectingACompanion()
        {
            Open(3);
            var training = Train(1);
            _events.SetSelectedGameObject(training.gameObject);
            var content = training.transform.parent.parent as RectTransform;
            Assert.That(content, Is.Not.Null);
            var offset = new Vector2(0, 47);
            content.anchoredPosition = offset;
            training.onClick.Invoke();
            Assert.That(_detailsId, Is.EqualTo(_catalog[1].Id));
            Assert.That(_detailsClosed, Is.Not.Null);
            Assert.That(_collection.IsOpen, Is.True);
            Assert.That(Row(1).interactable, Is.False);
            _collection.OnCancel(new BaseEventData(_events));
            Assert.That(_collection.IsOpen, Is.True, "Cancel is handled by the upper details view.");
            _detailsClosed();
            Assert.That(Row(1).interactable, Is.True);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(training.gameObject));
            Assert.That(content.anchoredPosition, Is.EqualTo(offset));
            Assert.That(new WorldSession(_path).Progress.ActiveMonsterId, Is.Empty);
            _collection.OnCancel(new BaseEventData(_events));
            Assert.That(_collection.IsOpen, Is.True, "One Cancel cannot close both views.");
        }

        [TestCase(0)] [TestCase(1)]
        public void EmptyAndSingleCompanionCollectionsKeepCloseNavigationInsideTheModal(int count)
        {
            Open(count);
            _events.SetSelectedGameObject(CloseButton.gameObject);
            Move(MoveDirection.Down);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(count == 0 ? CloseButton.gameObject : Row(0).gameObject));
            Move(MoveDirection.Up);
            Assert.That(_events.currentSelectedGameObject, Is.SameAs(CloseButton.gameObject));
        }

        private void Open(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                monster.Id = monster.DisplayName = "friend-" + i.ToString("00");
                monster.MaxHp = 60; monster.Attack = 12; _catalog.Add(monster);
            }
            string captures = string.Join(",", _catalog.Skip(1).Select(monster => "\"" + monster.Id + "\""));
            File.WriteAllText(_path, "{\"version\":8,\"capturedMonsterIds\":[" + captures + "]}");
            _collection.Open(new WorldSession(_path), count > 0 ? _catalog[0].Id : string.Empty, _catalog.ToArray(), null, null,
                (id, closed) => { _detailsId = id; _detailsClosed = closed; return true; });
        }
        private Button Row(int index) => _collection.GetComponentsInChildren<Button>()
            .Single(button => button.name == "Companion_" + _catalog[index].Id);
        private Button Train(int index) => Row(index).transform.Find("TrainButton").GetComponent<Button>();
        private Button CloseButton => _collection.GetComponentsInChildren<Button>().Single(button => button.name == "CloseCompanionsButton");
        private void Move(MoveDirection direction)
        {
            var data = new AxisEventData(_events) { moveDir = direction };
            ExecuteEvents.Execute(_events.currentSelectedGameObject, data, ExecuteEvents.moveHandler);
        }
        private static bool IsRegistered(EventSystem system)
        {
            FieldInfo registry = typeof(EventSystem).GetField("m_EventSystems", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(registry, Is.Not.Null);
            return ((IList<EventSystem>)registry.GetValue(null)).Contains(system);
        }
        private static void InvokeEventLifecycle(EventSystem system, string methodName)
        {
            MethodInfo method = typeof(EventSystem).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(system, null);
        }
    }
}
