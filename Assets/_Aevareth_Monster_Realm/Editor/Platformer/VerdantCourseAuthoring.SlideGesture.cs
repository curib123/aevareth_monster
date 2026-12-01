using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class VerdantCourseAuthoring
    {
        /// <summary>
        /// The slide lesson used the tap arrow, which points down. It now demonstrates the swipe itself, left to right across the
        /// lower screen, with a shorter prompt. Additive: a course that already has the guide is left alone.
        /// </summary>
        [MenuItem("Tools/Aevareth/Platformer/Author Verdant Slide Gesture")]
        public static void AuthorSlideGesture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            var swipe = TutorialSwipeAuthoring.AuthorPrefab();
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var tutorial = course.GetComponentInChildren<FirstWorldTutorialView>(true);
                if (tutorial == null) throw new InvalidOperationException("Run Author Verdant Beginner Guidance first.");
                var fields = new SerializedObject(tutorial);
                if (fields.FindProperty("_movementSwipe").objectReferenceValue != null) return;
                var lessons = fields.FindProperty("_movementLessons");
                var slide = Enumerable.Range(0, lessons.arraySize).Select(index => lessons.GetArrayElementAtIndex(index))
                    .Single(lesson => lesson.FindPropertyRelative("Id").stringValue == "verdant-slide");

                var guidance = (RectTransform)tutorial.transform;
                RectTransform Anchor(string name, Vector2 position)
                {
                    var anchor = NewRect(name, guidance);
                    anchor.anchorMin = anchor.anchorMax = position;
                    anchor.anchoredPosition = anchor.sizeDelta = Vector2.zero;
                    return anchor;
                }
                // Level with each other: the game slides on a horizontal drag, so the demonstration must be one.
                var start = Anchor("Slide Start", new Vector2(.26f, .30f));
                var end = Anchor("Slide End", new Vector2(.64f, .30f));
                var gesture = ((GameObject)PrefabUtility.InstantiatePrefab(swipe, guidance)).GetComponent<TutorialSwipePresenter>();
                gesture.gameObject.SetActive(false);

                fields.FindProperty("_movementSwipe").objectReferenceValue = gesture;
                slide.FindPropertyRelative("Touch").stringValue = "Swipe to slide";
                slide.FindPropertyRelative("Highlight").objectReferenceValue = start;
                slide.FindPropertyRelative("SwipeTo").objectReferenceValue = end;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Verdant slide gesture could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }
    }
}
