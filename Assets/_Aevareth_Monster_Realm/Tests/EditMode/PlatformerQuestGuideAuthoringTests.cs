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
            Assert.That(medallion != null && !medallion.enabled, Is.True, "Only the arrow is visible; the round layer is hidden.");
            Assert.That(direction, Is.Not.Null);
            Assert.That(direction.GetComponent<Image>().sprite, Is.Not.Null);

            Assert.That(fade.blocksRaycasts, Is.False);
            Assert.That(fade.interactable, Is.False);
            Assert.That(medallion.raycastTarget, Is.False);
            Assert.That(direction.GetComponent<Image>().raycastTarget, Is.False);
            Assert.That((hud as RectTransform).rect.width, Is.LessThanOrEqualTo(160));
            Assert.That((float)Field(guide, "_opacity"), Is.InRange(.8f, 1f));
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

        private static readonly string[] AllCourses =
        {
            "VerdantCourse", "TideglassPlaceholder", "EmberfallPeaksCourse", "ZephyrHeightsCourse", "StormforgeReachCourse",
            "FrostveilExpanseCourse", "DawnspireSanctuaryCourse", "UmbralHollowCourse", "VenomfenMarshCourse", "AstralReverieCourse"
        };

        [TestCaseSource(nameof(AllCourses))]
        public void EveryWorldOwnsTheSameSmallBoundCompassInItsSavedCourse(string name)
        {
            var saved = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/" + name + ".prefab");
            try
            {
                var view = saved.GetComponent<PlatformerAdventureView>();
                var guide = saved.GetComponentInChildren<PlatformerQuestGuide>(true);
                Assert.That(guide, Is.Not.Null, name + " needs its direction arrow.");
                Assert.That(Field(view, "_questGuide"), Is.SameAs(guide));
                var motor = saved.GetComponentInChildren<PlatformerMotor>(true);
                Assert.That(Field(guide, "_player"), Is.SameAs(motor.GetComponent<Rigidbody2D>()), "The arrow must follow this course's avatar.");
                var fade = guide.GetComponent<CanvasGroup>();
                Assert.That(Field(guide, "_fade"), Is.SameAs(fade));
                Assert.That(fade.blocksRaycasts, Is.False);
                Assert.That(fade.interactable, Is.False);
                var arrow = Field(guide, "_arrow") as Image;
                Assert.That(arrow, Is.Not.Null);
                Assert.That(arrow.sprite, Is.Not.Null, "The arrow reuses an existing sprite.");
                Assert.That(arrow.raycastTarget, Is.False);
                Assert.That(((RectTransform)guide.transform).rect.width, Is.LessThanOrEqualTo(160f));
                Assert.That(((Image)Field(guide, "_medallion")).enabled, Is.False, name + " must hide the round layer.");
                Assert.That(arrow.rectTransform.rect.width, Is.GreaterThanOrEqualTo(100f), name + " arrow must be large enough to see.");
                Assert.That((float)Field(guide, "_spriteForwardDegrees"), Is.EqualTo(-90f), "The bold arrow art points down.");
                var panel = saved.GetComponentInChildren<PlatformerObjectivePanel>(true);
                RectTransform world = null;
                foreach (var r in saved.GetComponentsInChildren<RectTransform>(true)) if (r.name == "World Name Panel") world = r;
                Assert.That(world, Is.Not.Null);
                Assert.That(((RectTransform)guide.transform).anchoredPosition.y, Is.LessThanOrEqualTo(world.anchoredPosition.y - world.sizeDelta.y), "The arrow sits below the top panel.");
                Assert.That(guide.transform.parent.name, Is.EqualTo("Safe Controls"), "Keep the arrow inside the safe-area HUD.");
            }
            finally { PrefabUtility.UnloadPrefabContents(saved); }
        }

        private static object Field(object instance, string name) =>
            instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(instance);
    }
}
