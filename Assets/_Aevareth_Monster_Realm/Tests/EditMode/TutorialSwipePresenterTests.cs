using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The slide lesson demonstrates the swipe itself; an arrow that points down cannot say which way to slide.</summary>
    public sealed class TutorialSwipePresenterTests
    {
        private const string Course = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab";
        private const string Scene = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        private const float Press = .25f, Swipe = .75f, Release = .3f, Rest = .7f, Share = .9f;
        private const float Cycle = Press + Swipe + Release + Rest;

        private static TutorialSwipePresenter.Pose At(float time) => TutorialSwipePresenter.Sample(time, Press, Swipe, Release, Rest, Share);

        [Test]
        public void TheFingerLandsSweepsForwardLiftsAndRestsThenLoopsSeamlessly()
        {
            Assert.That(At(0f).TouchAlpha, Is.Zero, "It starts unseen and lands.");
            Assert.That(At(Press).TouchAlpha, Is.EqualTo(1f));
            Assert.That(At(Press).Travel, Is.Zero, "It lands on the start.");
            Assert.That(At(Press + Swipe * .5f).Travel, Is.EqualTo(.5f).Within(.01f));
            Assert.That(At(Press + Swipe).Travel, Is.EqualTo(1f).Within(1e-4f), "It sweeps to the end.");
            Assert.That(At(Press + Swipe + Release + Rest * .5f).TouchAlpha, Is.Zero, "It rests unseen between demonstrations.");
            foreach (float time in new[] { 0f, .3f, .9f, 1.4f, 1.9f })
            {
                var now = At(time);
                var next = At(time + Cycle);
                Assert.That(next.Travel, Is.EqualTo(now.Travel).Within(1e-4f), "time " + time);
                Assert.That(next.HeadAlpha, Is.EqualTo(now.HeadAlpha).Within(1e-4f), "time " + time);
            }
        }

        [Test]
        public void TheSweepNeverMovesBackAndTheTrailAndArrowStayInRange()
        {
            float previous = 0f;
            for (float time = Press; time <= Press + Swipe; time += .01f)
            {
                float travel = At(time).Travel;
                Assert.That(travel, Is.GreaterThanOrEqualTo(previous - 1e-5f), "never backward at " + time);
                previous = travel;
            }
            for (float time = 0f; time < Cycle; time += .01f)
            {
                var pose = At(time);
                Assert.That(pose.TrailFrom, Is.InRange(0f, pose.TrailTo + 1e-5f), "the tail follows the head at " + time);
                Assert.That(pose.TrailTo - pose.TrailFrom, Is.LessThanOrEqualTo(Share + 1e-4f), "at " + time);
                foreach (float alpha in new[] { pose.TouchAlpha, pose.TrailAlpha, pose.HeadAlpha })
                    Assert.That(alpha, Is.InRange(0f, 1f), "at " + time);
            }
            Assert.That(At(Press * .5f).HeadAlpha, Is.GreaterThan(0f), "The arrow shows the way from the landing.");
            Assert.That(At(Press + Swipe).HeadAlpha, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void TheSlideLessonSwipesLeftToRightWhileTheOtherLessonsKeepTheArrow()
        {
            AssertLessons(AssetDatabase.LoadAssetAtPath<GameObject>(Course).GetComponentInChildren<FirstWorldTutorialView>(true));
            var scene = EditorSceneManager.OpenPreviewScene(Scene);
            try
            {
                AssertLessons(scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FirstWorldTutorialView>(true))
                    .Single(view => new SerializedObject(view).FindProperty("_movementLessons").arraySize > 0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ShowingTheSlideLessonSwapsTheArrowForTheSwipeAndTheOtherLessonsSwapItBack()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Course));
            try
            {
                var tutorial = root.GetComponentInChildren<FirstWorldTutorialView>(true);
                var fields = new SerializedObject(tutorial);
                var arrow = (TutorialArrowPresenter)fields.FindProperty("_movementArrow").objectReferenceValue;
                var swipe = (TutorialSwipePresenter)fields.FindProperty("_movementSwipe").objectReferenceValue;
                var lessons = fields.FindProperty("_movementLessons");
                int slide = Enumerable.Range(0, lessons.arraySize)
                    .Single(index => lessons.GetArrayElementAtIndex(index).FindPropertyRelative("Id").stringValue == "verdant-slide");
                var hint = typeof(FirstWorldTutorialView).GetMethod("SetMovementHint", BindingFlags.Instance | BindingFlags.NonPublic);

                hint.Invoke(tutorial, new object[] { slide });
                Assert.That(swipe.IsShowing, Is.True);
                Assert.That(arrow.IsShowing, Is.False, "A tap arrow would point down at a swipe.");
                hint.Invoke(tutorial, new object[] { 0 });
                Assert.That(arrow.IsShowing, Is.True);
                Assert.That(swipe.IsShowing, Is.False);
                hint.Invoke(tutorial, new object[] { -1 });
                Assert.That(arrow.IsShowing || swipe.IsShowing, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static void AssertLessons(FirstWorldTutorialView tutorial)
        {
            var fields = new SerializedObject(tutorial);
            var swipe = fields.FindProperty("_movementSwipe").objectReferenceValue as TutorialSwipePresenter;
            Assert.That(swipe, Is.Not.Null, "Run Tools/Aevareth/Platformer/Author Verdant Slide Gesture; source changes alone do not migrate the saved course.");
            Assert.That(swipe.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
            Assert.That(swipe.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic.raycastTarget), Is.Empty, "The guide never takes a touch.");
            var lessons = fields.FindProperty("_movementLessons");
            Assert.That(lessons.arraySize, Is.EqualTo(5));
            for (int index = 0; index < lessons.arraySize; index++)
            {
                var lesson = lessons.GetArrayElementAtIndex(index);
                string id = lesson.FindPropertyRelative("Id").stringValue;
                var end = lesson.FindPropertyRelative("SwipeTo").objectReferenceValue as RectTransform;
                Assert.That(end != null, Is.EqualTo(id == "verdant-slide"), id + ": only the slide lesson demonstrates a swipe.");
                if (end == null) continue;
                var start = (RectTransform)lesson.FindPropertyRelative("Highlight").objectReferenceValue;
                Assert.That(start.parent, Is.SameAs(end.parent), "Both anchors share the guide's canvas.");
                Assert.That(end.anchorMin.x - start.anchorMin.x, Is.GreaterThan(.2f), "A clear left-to-right sweep.");
                Assert.That(end.anchorMin.y, Is.EqualTo(start.anchorMin.y).Within(.001f), "The game slides on a horizontal drag.");
                Assert.That(lesson.FindPropertyRelative("Touch").stringValue.Split(' ').Length, Is.LessThanOrEqualTo(4), "A short prompt.");
            }
        }
    }
}
