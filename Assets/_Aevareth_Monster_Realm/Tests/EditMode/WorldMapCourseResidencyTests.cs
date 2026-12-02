using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldMapCourseResidencyTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Object> _objects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in _objects) if (item != null) Object.DestroyImmediate(item);
            _objects.Clear();
        }

        [Test]
        public void OnlyTheActiveAndTheJustLeftCourseStayLoaded()
        {
            var host = Keep(new GameObject("World map"));
            host.SetActive(false);
            var screen = host.AddComponent<WorldMapScreen>();
            var loaded = (Dictionary<string, PlatformerAdventureView>)typeof(WorldMapScreen).GetField("_loadedCourses", Fields).GetValue(screen);
            var trim = typeof(WorldMapScreen).GetMethod("TrimLoadedCourses", Fields);
            Assert.That(trim, Is.Not.Null, "The screen releases courses it no longer needs.");
            var maps = new Dictionary<string, MapDefinition>();

            // A visit loads the course when it is not resident, makes its world current and activates it.
            PlatformerAdventureView Visit(string id)
            {
                if (!maps.ContainsKey(id))
                {
                    var map = Keep(ScriptableObject.CreateInstance<MapDefinition>());
                    map.Id = id;
                    maps[id] = map;
                }
                if (!loaded.TryGetValue(id, out var course) || course == null)
                {
                    var holder = Keep(new GameObject(id));
                    holder.SetActive(false);
                    loaded[id] = course = holder.AddComponent<PlatformerAdventureView>();
                }
                typeof(WorldMapScreen).GetField("_currentMap", Fields).SetValue(screen, maps[id]);
                trim.Invoke(screen, null);
                return course;
            }

            var a = Visit("a");
            Assert.That(loaded.Keys, Is.EquivalentTo(new[] { "a" }));
            var b = Visit("b");
            Assert.That(loaded.Keys, Is.EquivalentTo(new[] { "a", "b" }), "The world just left stays loaded for the way back.");
            var c = Visit("c");
            Assert.That(loaded.Keys, Is.EquivalentTo(new[] { "b", "c" }));
            Assert.That(a == null, Is.True, "An older course is destroyed, not just forgotten.");
            Assert.That(b != null && c != null, Is.True);

            Assert.That(Visit("b"), Is.SameAs(b), "Going back reuses the resident course.");
            Assert.That(loaded.Keys, Is.EquivalentTo(new[] { "b", "c" }));
            Visit("d");
            Assert.That(loaded.Keys, Is.EquivalentTo(new[] { "b", "d" }));
            Assert.That(c == null, Is.True);
        }

        private T Keep<T>(T value) where T : Object
        {
            _objects.Add(value);
            return value;
        }
    }
}
