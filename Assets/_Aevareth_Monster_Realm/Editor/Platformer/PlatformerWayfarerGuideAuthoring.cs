using System;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit Editor-only, inspector-authored reuse of the saved Verdant Wayfarer artwork.
    /// Never runs on import, assembly reload, startup or Play Mode entry.
    /// </summary>
    public static class PlatformerWayfarerGuideAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Prefabs/";
        private const string Source = Root + "VerdantCourse.prefab";

        private static readonly string[] OtherCourses =
        {
            "TideglassPlaceholder.prefab",
            "ZephyrHeightsCourse.prefab",
            "StormforgeReachCourse.prefab",
            "EmberfallPeaksCourse.prefab",
            "FrostveilExpanseCourse.prefab",
            "UmbralHollowCourse.prefab",
            "DawnspireSanctuaryCourse.prefab",
            "VenomfenMarshCourse.prefab",
            "AstralReverieCourse.prefab"
        };

        [MenuItem("Tools/Aevareth/Platformer/Install Wayfarer HUD In Other Courses")]
        public static void InstallSavedCourseHud()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException(
                    "Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            var template = source != null ? source.GetComponentInChildren<PlatformerQuestGuide>(true) : null;
            if (template == null || template.GetComponent<CanvasGroup>() == null)
                throw new InvalidOperationException("The saved Verdant Wayfarer compass is incomplete.");

            int added = 0, existing = 0, unsupported = 0;
            foreach (string filename in OtherCourses)
            {
                string path = Root + filename;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    throw new InvalidOperationException("Course prefab missing: " + path);
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = course.GetComponent<PlatformerAdventureView>();
                    var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
                    if (view == null)
                        throw new InvalidOperationException("No course presenter in " + path);

                    // Preserve existing customized guides. Never overwrite a course HUD.
                    if (view.GetComponentInChildren<PlatformerQuestGuide>(true) != null)
                    { existing++; continue; }

                    // Placeholder scenes without a real avatar/controls are deliberately skipped.
                    if (controls == null || controls.GetComponent<RectTransform>() == null)
                    {
                        unsupported++;
                        Debug.LogWarning("WAYFARER_NOT_INSTALLED: " + path + " (no authored player controls)");
                        continue;
                    }

                    var controlFields = new SerializedObject(controls);
                    var motor = controlFields.FindProperty("_motor")?.objectReferenceValue as PlatformerMotor;
                    var body = motor != null ? motor.GetComponent<Rigidbody2D>() : null;
                    if (body == null)
                        throw new InvalidOperationException("Authored player Rigidbody2D missing: " + path);

                    var copy = UnityEngine.Object.Instantiate(template.gameObject, controls.transform, false);
                    copy.name = "Wayfarer Quest Compass";
                    var guide = copy.GetComponent<PlatformerQuestGuide>();
                    if (guide == null) throw new InvalidOperationException("Cloned guide missing in " + path);
                    var guideFields = new SerializedObject(guide);
                    guideFields.FindProperty("_player").objectReferenceValue = body;
                    // Other worlds cannot inherit Verdant's coordinates: routes must be authored
                    // and verified against each physical course before they are enabled.
                    guideFields.FindProperty("_routes").arraySize = 0;
                    guideFields.ApplyModifiedPropertiesWithoutUndo();

                    var viewFields = new SerializedObject(view);
                    viewFields.FindProperty("_questGuide").objectReferenceValue = guide;
                    viewFields.ApplyModifiedPropertiesWithoutUndo();
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                        throw new InvalidOperationException("Could not save Wayfarer HUD in " + path);
                    added++;
                    Debug.Log("WAYFARER_INSTALLED: " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("WAYFARER_COURSES: added=" + added + "; existing=" + existing +
                      "; unsupported=" + unsupported +
                      ". Generic marker uses straight-line fallback until routes are authored.");
        }
    }
}
