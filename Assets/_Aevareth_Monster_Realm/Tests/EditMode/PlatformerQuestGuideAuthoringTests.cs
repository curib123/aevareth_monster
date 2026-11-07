using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerQuestGuideAuthoringTests
    {
        private const string CoursePath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private GameObject course;

        [SetUp]
        public void SetUp() => course = PrefabUtility.LoadPrefabContents(CoursePath);

        [TearDown]
        public void TearDown()
        {
            if (course != null) PrefabUtility.UnloadPrefabContents(course);
        }

        [Test]
        public void SavedCourseOwnsSmallNonBlockingTranslucentWayfarerCompass()
        {
            var hud = course.transform.Find("Platformer HUD/Safe Controls/Wayfarer Quest Compass");
            Assert.That(hud, Is.Not.Null, "HUD artwork must live in the saved course, not be generated at runtime.");

            var guide = hud.GetComponent<PlatformerQuestGuide>();
            var fade = hud.GetComponent<CanvasGroup>();
            var medallion = hud.GetComponent<Image>();
            var direction = hud.Find("Quest Direction");
            Assert.That(guide, Is.Not.Null);
            Assert.That(fade, Is.Not.Null);
            Assert.That(medallion != null && medallion.sprite != null, Is.True);
            Assert.That(direction, Is.Not.Null);
            Assert.That(direction.GetComponent<Image>().sprite, Is.Not.Null);

            Assert.That(fade.blocksRaycasts, Is.False);
            Assert.That(fade.interactable, Is.False);
            Assert.That(medallion.raycastTarget, Is.False);
            Assert.That(direction.GetComponent<Image>().raycastTarget, Is.False);
            Assert.That((hud as RectTransform).rect.width, Is.LessThanOrEqualTo(100));
            Assert.That((float)Field(guide, "_opacity"), Is.InRange(.5f, .7f));
            Assert.That(Field(guide, "_player"), Is.Not.Null);
            Assert.That(Field(guide, "_fade"), Is.SameAs(fade));
            Assert.That(Field(guide, "_direction"), Is.SameAs(direction));
        }

        [Test]
        public void CoursePresenterBindsTheSavedCompassWithoutRebuildingUi()
        {
            var view = course.GetComponent<PlatformerAdventureView>();
            Assert.That(view, Is.Not.Null);
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            Assert.That(guide, Is.Not.Null);
            Assert.That(Field(view, "_questGuide"), Is.SameAs(guide));
        }

        private static object Field(object instance, string name) =>
            instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);
    }
}
