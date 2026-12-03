using System;
using Aevareth.UI;
using Aevareth.Adventure;
using Aevareth.Core;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Authors one Verdant traversal prefab without changing any open scene.</summary>
    public static partial class VerdantCourseAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Output = Root + "Prefabs/VerdantCourse.prefab";

        [MenuItem("Tools/Aevareth/Platformer/Improve Saved Course Objective Readability")]
        public static void ImproveCourseObjectiveReadability()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            int changed = 0;
            foreach (string file in PlatformerCourseAudit.CoursePrefabs)
            {
                string path = Root + "Prefabs/" + file;
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var panel = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
                    var objective = panel != null
                        ? new SerializedObject(panel).FindProperty("_objective").objectReferenceValue as Text : null;
                    if (objective == null || objective.transform.parent != panel.transform)
                        throw new InvalidOperationException(path + " needs its saved course objective binding.");
                    if (!StyleCourseObjective(objective)) continue;
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                        throw new InvalidOperationException("Could not save the course objective style at " + path);
                    changed++;
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            Debug.Log($"COURSE_OBJECTIVE_STYLING: Updated {changed} saved course objectives.");
        }

        [MenuItem("Tools/Aevareth/Platformer/Restore Course Objectives")]
        public static void RestoreCourseObjectives()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            var paths = AssetDatabase.FindAssets("t:Prefab", new[] { Root + "Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<PlatformerAdventureView>() != null).ToArray();
            int restored = 0;
            foreach (string path in paths)
            {
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
                    var panel = view.FindProperty("_objectivePanel").objectReferenceValue as PlatformerObjectivePanel;
                    if (panel == null) throw new InvalidOperationException(path + " has no saved objective panel.");
                    var fields = new SerializedObject(panel);
                    var objective = fields.FindProperty("_objective");
                    if (objective.objectReferenceValue != null) continue;
                    var title = fields.FindProperty("_worldName").objectReferenceValue as Text;
                    if (title == null || title.font == null)
                        throw new InvalidOperationException(path + " has no authored world title or font.");
                    objective.objectReferenceValue = panel.transform.Find("Quest Objective")?.GetComponent<Text>() ??
                        BuildObjectiveText((RectTransform)panel.transform, title.font);
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                        throw new InvalidOperationException("Could not save the course objective: " + path);
                    restored++;
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            Debug.Log("COURSE_OBJECTIVES_RESTORED: " + restored);
        }

        [MenuItem("Tools/Aevareth/Platformer/Shorten Verdant Opening Walk")]
        public static void ShortenOpeningWalk()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var visuals = course.GetComponentsInChildren<Transform>(true);
                var fields = new SerializedObject(course);
                fields.FindProperty("_arrivalAtCheckpoint").boolValue = true;
                bool changed = fields.ApplyModifiedPropertiesWithoutUndo();
                if (changed) PrefabUtility.RecordPrefabInstancePropertyModifications(course);
                foreach (var site in new[] { (Id: "gameplay-wild-001", X: 5.5f), (Id: "gameplay-wild-002", X: 11.5f) })
                {
                    var point = points.Single(value => value.Matches("verdant-reach", site.Id));
                    var checkpoint = new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue as Transform;
                    var visual = visuals.Single(value => value.name == "Course Visual - " + site.Id);
                    if (checkpoint == null || checkpoint.IsChildOf(point.transform) || visual.IsChildOf(point.transform))
                        throw new InvalidOperationException("The existing wild trigger, checkpoint and actor must have independent authored positions.");
                    float shift = site.X - point.transform.position.x;
                    if (Mathf.Abs(shift) < .001f) continue;
                    foreach (var target in new[] { point.transform, checkpoint, visual })
                        target.position += Vector3.right * shift;
                    changed = true;
                }
                if (changed)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the shorter Verdant opening.");
                }
            }
            finally { StartupSceneBuilder.RestoreScenes(previous); }
        }

        [MenuItem("Tools/Aevareth/Platformer/Author Verdant Beginner Guidance")]
        public static void AuthorBeginnerGuidance()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring beginner guidance.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring beginner guidance.");

            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var controls = course.transform.Find("Platformer HUD/Safe Controls");
                var world = controls != null ? controls.Find("World Name Panel") : null;
                var view = course.GetComponent<PlatformerAdventureView>();
                if (world == null || view == null || !world.TryGetComponent<PlatformerObjectivePanel>(out var objectivePanel))
                    throw new InvalidOperationException("The saved Verdant HUD is missing.");
                var font = Required<Font>("Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
                var objectiveFields = new SerializedObject(objectivePanel);
                var objectiveSlot = objectiveFields.FindProperty("_objective");
                bool addedObjective = objectiveSlot.objectReferenceValue == null;
                if (addedObjective)
                {
                    objectiveSlot.objectReferenceValue = BuildObjectiveText((RectTransform)world, font);
                    objectiveFields.ApplyModifiedPropertiesWithoutUndo();
                }
                var viewFields = new SerializedObject(view);
                if (viewFields.FindProperty("_movementTutorial").objectReferenceValue != null)
                {
                    if (addedObjective && PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                        throw new InvalidOperationException("The Verdant objective binding could not be saved.");
                    AuthorBeginnerGuideDialogue();
                    return;
                }

                var guidance = NewRect("Beginner Guidance", controls);
                Stretch(guidance);
                var tutorial = guidance.gameObject.AddComponent<FirstWorldTutorialView>();
                var panel = NewImage("Movement Lesson", world, null, new Vector2(620f, 72f));
                panel.color = new Color(.075f, .115f, .105f, .94f);
                panel.raycastTarget = false;
                panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(.5f, 0);
                panel.rectTransform.anchoredPosition = new Vector2(0, -27f);
                var label = WayfarerText("Instruction", panel.transform, font, 26, FontStyle.Bold,
                    new Vector2(-62f, 0), new Vector2(472f, 64f));
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Truncate;
                label.color = new Color(.99f, .94f, .84f);
                var skip = NewImage("Skip Movement Lesson", panel.transform, null, new Vector2(120f, 64f));
                skip.rectTransform.anchoredPosition = new Vector2(239f, 0);
                skip.color = new Color(.19f, .235f, .18f);
                var button = skip.gameObject.AddComponent<Button>();
                button.targetGraphic = skip;
                var caption = WayfarerText("Skip", skip.transform, font, 24, FontStyle.Normal, Vector2.zero, new Vector2(110f, 60f));
                caption.color = label.color;
                caption.text = "Skip";
                panel.gameObject.SetActive(false);

                var arrow = ((GameObject)PrefabUtility.InstantiatePrefab(HomeTutorialAuthoring.AuthorArrowPrefab(), guidance))
                    .GetComponent<TutorialArrowPresenter>();
                arrow.gameObject.SetActive(false);
                var left = Anchor("Left Gesture", new Vector2(.20f, .24f));
                var right = Anchor("Right Gesture", new Vector2(.80f, .24f));
                var jump = Anchor("Jump Gesture", new Vector2(.50f, .62f));
                var fields = new SerializedObject(tutorial);
                fields.FindProperty("_movementPanel").objectReferenceValue = panel.gameObject;
                fields.FindProperty("_movementLabel").objectReferenceValue = label;
                fields.FindProperty("_skipMovement").objectReferenceValue = button;
                fields.FindProperty("_movementArrow").objectReferenceValue = arrow;
                var lessons = fields.FindProperty("_movementLessons");
                lessons.arraySize = 5;
                SetLesson(0, 2, "verdant-move-right", "Tap right to walk", "Press D or Right Arrow to walk", right);
                SetLesson(1, 1, "verdant-move-left", "Tap left to walk", "Press A or Left Arrow to walk", left);
                SetLesson(2, 4, "verdant-run", "Hold either side to run", "Hold Shift while moving to run", right);
                SetLesson(3, 8, "verdant-jump", "Tap above your head to jump", "Press Space to jump", jump);
                SetLesson(4, 16, "verdant-slide", "Swipe across the ground to slide", "Press Ctrl while moving to slide", right);
                fields.ApplyModifiedPropertiesWithoutUndo();
                viewFields.FindProperty("_movementTutorial").objectReferenceValue = tutorial;
                viewFields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Verdant beginner guidance could not be saved.");
                AuthorBeginnerGuideDialogue();

                RectTransform Anchor(string name, Vector2 position)
                {
                    var anchor = NewRect(name, guidance);
                    anchor.anchorMin = anchor.anchorMax = position;
                    anchor.anchoredPosition = anchor.sizeDelta = Vector2.zero;
                    return anchor;
                }

                void SetLesson(int index, int action, string id, string touch, string keyboard, RectTransform target)
                {
                    var lesson = lessons.GetArrayElementAtIndex(index);
                    lesson.FindPropertyRelative("Action").intValue = action;
                    lesson.FindPropertyRelative("Id").stringValue = id;
                    lesson.FindPropertyRelative("Touch").stringValue = touch;
                    lesson.FindPropertyRelative("Keyboard").stringValue = keyboard;
                    lesson.FindPropertyRelative("Highlight").objectReferenceValue = target;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void AuthorBeginnerGuideDialogue()
        {
            var map = Required<MapDefinition>("Data/Adventure/Maps/verdant-reach.asset");
            var guide = Array.Find(map.Nodes, node => node?.Id == "gameplay-guide-001");
            if (guide == null) throw new InvalidOperationException("Verdant Reach needs its existing Trail Guide.");
            string dialogue = "Welcome to Verdant Reach. " + PlatformerWorldSceneAuthoring.ContactTapLine + " " +
                "Defeat or capture Wild monsters to advance objectives. Open Pause for Home or the Adventure Atlas.";
            if (guide.Dialogue == dialogue) return;
            guide.Dialogue = dialogue;
            EditorUtility.SetDirty(map);
            AssetDatabase.SaveAssetIfDirty(map);
        }

        [MenuItem("Tools/Aevareth/Author Verdant Gesture Surface")]
        public static void AuthorGestureSurface()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring touch controls.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring touch controls.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
                var camera = course.GetComponentInChildren<PlatformerCamera>(true);
                if (controls == null || camera == null || camera.GetComponent<Camera>() == null)
                    throw new InvalidOperationException("The existing course controls or camera are missing.");
                if (controls.transform.Find("Gesture Surface") != null)
                    throw new InvalidOperationException("The gesture surface already exists; edit it in the Inspector.");
                foreach (string name in new[] { "Left", "Right", "Jump" })
                {
                    var button = controls.transform.Find(name);
                    if (button == null || button.GetComponent<PlatformerTouchButton>() == null)
                        throw new InvalidOperationException("The existing " + name + " control is missing.");
                }
                var surface = new GameObject("Gesture Surface", typeof(RectTransform), typeof(Image));
                surface.layer = 5;
                surface.transform.SetParent(controls.transform, false);
                surface.transform.SetAsFirstSibling();
                var rect = (RectTransform)surface.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                var image = surface.GetComponent<Image>();
                image.color = Color.clear;
                image.raycastTarget = true;
                foreach (string name in new[] { "Left", "Right", "Jump" })
                    controls.transform.Find(name).gameObject.SetActive(false);
                var fields = new SerializedObject(controls);
                fields.FindProperty("_camera").objectReferenceValue = camera.GetComponent<Camera>();
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The gesture surface could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Add Verdant Midground Parallax")]
        public static void AddMidgroundParallax()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the midground.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the midground.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                CreateMidgroundParallax(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The midground could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateMidgroundParallax(GameObject course)
        {
            if (course.transform.Find("Midground Foliage") != null)
                throw new InvalidOperationException("The midground already exists; edit it in the Inspector.");
            var canopy = course.transform.Find("Forest Canopy");
            var source = canopy != null ? canopy.GetComponent<SpriteRenderer>() : null;
            var component = course.GetComponent<PlatformerParallax>();
            if (source == null || source.sprite == null || component == null)
                throw new InvalidOperationException("The existing canopy or parallax component is missing.");
            var serialized = new SerializedObject(component);
            var layers = serialized.FindProperty("_layers");
            float width = source.sprite.bounds.size.x * canopy.localScale.x;
            for (int i = 0; i < 3; i++)
            {
                var tile = Scenery(i == 0 ? "Midground Foliage" : "Midground Foliage Extension " + i,
                    course.transform, source.sprite, new Vector3(i * width, 6.5f, 0f),
                    new Vector3(canopy.localScale.x, .6f, canopy.localScale.z), -5);
                var renderer = tile.GetComponent<SpriteRenderer>();
                renderer.flipX = i % 2 != 0;
                renderer.color = new Color(.78f, .88f, .82f, 1f);
                layers.InsertArrayElementAtIndex(layers.arraySize);
                var entry = layers.GetArrayElementAtIndex(layers.arraySize - 1);
                entry.FindPropertyRelative("Transform").objectReferenceValue = tile;
                entry.FindPropertyRelative("Factor").vector2Value = new Vector2(.55f, .3f);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Author Verdant Course Prefab")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the course.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the course.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Output) != null)
                throw new InvalidOperationException("The course already exists; edit it in the Inspector.");
            var playerAsset = Required<GameObject>("Prefabs/PlatformerPlayer.prefab");
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            var distant = Required<Sprite>("Art/Worlds/Platformer/Verdant Reach/verdant-reach-distant.png");
            var canopy = Required<Sprite>("Art/Worlds/Platformer/Verdant Reach/verdant-reach-canopy.png");
            var buttonArt = Required<Sprite>("Art/UI/Generated/Buttons/button_round.png");

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject course = null;
            try
            {
                course = new GameObject("Verdant Course");
                SceneManager.MoveGameObjectToScene(course, preview);
                course.SetActive(false);
                BoxCollider2D first = null;
                for (int i = 0; i < 3; i++)
                {
                    var platform = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, preview);
                    platform.name = "Platform " + (i + 1);
                    platform.transform.SetParent(course.transform, false);
                    platform.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
                    if (i == 0) first = platform.GetComponent<BoxCollider2D>();
                }
                float ground = first.transform.TransformPoint(first.offset + Vector2.up * first.size.y * .5f).y;
                var spawn = new GameObject("Entry Spawn").transform;
                spawn.SetParent(course.transform, false);
                spawn.localPosition = new Vector3(-2.5f, ground + .03f, 0f);
                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerAsset, preview);
                player.name = "Adventurer";
                player.transform.SetParent(course.transform, false);
                player.transform.localPosition = spawn.localPosition;
                var motor = player.GetComponent<PlatformerMotor>();
                var body = player.GetComponent<Rigidbody2D>();

                var cameraObject = new GameObject("Platformer Camera", typeof(Camera), typeof(PlatformerCamera));
                cameraObject.transform.SetParent(course.transform, false);
                cameraObject.transform.localPosition = new Vector3(0f, 2f, -10f);
                var camera = cameraObject.GetComponent<Camera>();
                camera.orthographic = true;
                camera.orthographicSize = 5.5f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.38f, .68f, .78f);
                var follow = new SerializedObject(cameraObject.GetComponent<PlatformerCamera>());
                follow.FindProperty("_target").objectReferenceValue = player.transform;
                follow.FindProperty("_offset").vector2Value = new Vector2(0f, 2f);
                follow.FindProperty("_bounds").rectValue = new Rect(-4.4f, -5.5f, 27.8f, 14f);
                follow.ApplyModifiedPropertiesWithoutUndo();

                var farLayer = Scenery("Distant Valley", course.transform, distant, new Vector3(0f, 1.5f, 1f), new Vector3(1.8f, 1.8f, 1f), -10);
                var canopyLayer = Scenery("Forest Canopy", course.transform, canopy, new Vector3(0f, 8f, 0f), new Vector3(2f, .8f, 1f), 10);
                var parallax = course.AddComponent<PlatformerParallax>();
                var parallaxFields = new SerializedObject(parallax);
                parallaxFields.FindProperty("_camera").objectReferenceValue = cameraObject.transform;
                var layers = parallaxFields.FindProperty("_layers");
                layers.arraySize = 2;
                layers.GetArrayElementAtIndex(0).FindPropertyRelative("Transform").objectReferenceValue = farLayer;
                layers.GetArrayElementAtIndex(0).FindPropertyRelative("Factor").vector2Value = new Vector2(.8f, .5f);
                layers.GetArrayElementAtIndex(1).FindPropertyRelative("Transform").objectReferenceValue = canopyLayer;
                layers.GetArrayElementAtIndex(1).FindPropertyRelative("Factor").vector2Value = new Vector2(.3f, .15f);
                parallaxFields.ApplyModifiedPropertiesWithoutUndo();

                var respawn = new SerializedObject(course.AddComponent<PlatformerRespawn>());
                respawn.FindProperty("_player").objectReferenceValue = body;
                respawn.FindProperty("_spawn").objectReferenceValue = spawn;
                respawn.FindProperty("_fallHeight").floatValue = -5f;
                respawn.ApplyModifiedPropertiesWithoutUndo();
                CreateControls(course.transform, motor, buttonArt);
                ConfigureRespawnControls(course);
                CreateStoryPoints(course, body, ground);
                CreateNavigation(course);
                CreateMidgroundParallax(course);
                course.SetActive(true);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Verdant course prefab could not be saved.");
                Debug.Log("Authored " + Output);
            }
            finally
            {
                if (course != null) UnityEngine.Object.DestroyImmediate(course);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [MenuItem("Tools/Aevareth/Add Verdant Story Points")]
        public static void AddStoryPoints()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring story points.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring story points.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.GetComponent<PlatformerAdventureView>() != null)
                    throw new InvalidOperationException("The course already has story points; edit them in the Inspector.");
                var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
                var first = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>();
                float ground = first.transform.TransformPoint(first.offset + Vector2.up * first.size.y * .5f).y;
                CreateStoryPoints(course, body, ground);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The course story points could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Add Verdant Checkpoints")]
        public static void AddCheckpoints()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring checkpoints.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring checkpoints.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var entry = course.transform.Find("Entry Story").GetComponent<PlatformerStoryPoint>();
                var keeper = course.transform.Find("Keeper Story").GetComponent<PlatformerStoryPoint>();
                if (new SerializedObject(entry).FindProperty("_checkpoint").objectReferenceValue != null ||
                    new SerializedObject(keeper).FindProperty("_checkpoint").objectReferenceValue != null ||
                    course.transform.Find("Keeper Checkpoint") != null)
                    throw new InvalidOperationException("The course already has checkpoints; edit them in the Inspector.");
                var first = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>();
                float ground = first.transform.TransformPoint(first.offset + Vector2.up * first.size.y * .5f).y;
                var keeperCheckpoint = Checkpoint(course.transform, ground);
                var respawn = course.GetComponent<PlatformerRespawn>();
                ConfigureCheckpoint(entry, course.transform.Find("Entry Spawn"), respawn);
                ConfigureCheckpoint(keeper, keeperCheckpoint, respawn);
                var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
                view.FindProperty("_camera").objectReferenceValue = course.GetComponentInChildren<PlatformerCamera>(true);
                view.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The course checkpoints could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Bind Verdant Respawn Controls")]
        public static void BindRespawnControls()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before binding respawn controls.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before binding respawn controls.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var respawn = course.GetComponent<PlatformerRespawn>();
                if (respawn == null || new SerializedObject(respawn).FindProperty("_controls").objectReferenceValue != null)
                    throw new InvalidOperationException("The respawn is missing or already has controls; edit it in the Inspector.");
                ConfigureRespawnControls(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The respawn controls could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Bind Verdant Modal Controls")]
        public static void BindModalControls()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before binding modal controls.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before binding modal controls.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
                if (controls == null || controls.GetComponent<CanvasGroup>() != null)
                    throw new InvalidOperationException("The course controls are missing or already have a modal group.");
                ConfigureModalControls(controls);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The modal controls could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void ConfigureModalControls(PlatformerTouchControls controls)
        {
            var group = controls.gameObject.AddComponent<CanvasGroup>();
            var fields = new SerializedObject(controls);
            fields.FindProperty("_presentation").objectReferenceValue = group;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureRespawnControls(GameObject course)
        {
            var respawn = course.GetComponent<PlatformerRespawn>();
            var controls = course.GetComponentInChildren<PlatformerTouchControls>(true);
            if (respawn == null || controls == null) throw new InvalidOperationException("The course respawn or controls are missing.");
            var fields = new SerializedObject(respawn);
            fields.FindProperty("_controls").objectReferenceValue = controls;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Add Fernbrook Story Stop")]
        public static void AddFernbrook()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring Fernbrook.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring Fernbrook.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Fernbrook Story") != null || course.transform.Find("Fernbrook Checkpoint") != null ||
                    course.transform.Find("Fernbrook Waymarker") != null)
                    throw new InvalidOperationException("Fernbrook already exists; edit it in the Inspector.");
                var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
                var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
                float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
                CreateFernbrook(course, body, ground);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Fernbrook story stop could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateFernbrook(GameObject course, Rigidbody2D body, float ground)
        {
            const string path = Root + "Art/Worlds/Platformer/Verdant Reach/fernbrook-waymarker.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The Fernbrook waymarker is missing.");
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("The Fernbrook waymarker could not be loaded.");
            float scale = 2.3f / sprite.bounds.size.y;
            Scenery("Fernbrook Waymarker", course.transform, sprite,
                new Vector3(19.4f, ground + sprite.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
            var point = StoryPoint("Fernbrook Story", course.transform, body, "path-brook", 18.8f, ground);
            var checkpoint = new GameObject("Fernbrook Checkpoint").transform;
            checkpoint.SetParent(course.transform, false);
            checkpoint.localPosition = new Vector3(20.6f, ground + .03f, 0f);
            ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            int index = points.arraySize;
            points.InsertArrayElementAtIndex(index);
            points.GetArrayElementAtIndex(index).objectReferenceValue = point;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Add Ranger Evidence Stop")]
        public static void AddRangerEvidence()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the ranger evidence.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the ranger evidence.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Ranger Evidence Story") != null || course.transform.Find("Ranger Evidence Checkpoint") != null ||
                    course.transform.Find("Ranger Evidence Slates") != null)
                    throw new InvalidOperationException("The ranger evidence already exists; edit it in the Inspector.");
                var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
                var platform = course.transform.Find("Platform 2").GetComponent<BoxCollider2D>();
                float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
                CreateRangerEvidence(course, body, ground);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The ranger evidence stop could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateRangerEvidence(GameObject course, Rigidbody2D body, float ground)
        {
            const string path = Root + "Art/Worlds/Platformer/Verdant Reach/ranger-evidence-slates.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The ranger evidence slates are missing.");
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) throw new InvalidOperationException("The ranger evidence slates could not be loaded.");
            float scale = 1.8f / sprite.bounds.size.y;
            Scenery("Ranger Evidence Slates", course.transform, sprite,
                new Vector3(12.1f, ground + sprite.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
            var point = StoryPoint("Ranger Evidence Story", course.transform, body, "trail-keeper-path-brook-1", 11.8f, ground);
            var checkpoint = new GameObject("Ranger Evidence Checkpoint").transform;
            checkpoint.SetParent(course.transform, false);
            checkpoint.localPosition = new Vector3(10.4f, ground + .03f, 0f);
            ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            points.InsertArrayElementAtIndex(2);
            points.GetArrayElementAtIndex(2).objectReferenceValue = point;
            view.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Extend Verdant Ranger Investigation")]
        public static void ExtendRangerInvestigation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the ranger investigation.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the ranger investigation.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platform 4") != null || course.transform.Find("Ranger Witness Story") != null)
                    throw new InvalidOperationException("The ranger investigation already exists; edit it in the Inspector.");
                CreateRangerInvestigation(course);
                CreateRangerTrials(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The ranger investigation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateRangerInvestigation(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
            for (int i = 3; i < 7; i++)
            {
                var next = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, course.scene);
                next.name = "Platform " + (i + 1);
                next.transform.SetParent(course.transform, false);
                next.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
            }
            const string path = Root + "Art/Worlds/Platformer/Verdant Reach/ranger-signal-post.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The ranger signal post is missing.");
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            var signal = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (signal == null) throw new InvalidOperationException("The ranger signal post could not be loaded.");
            string[] names = { "Witness", "Record", "Approach", "Mechanism", "Dispute", "Action", "Balance", "Conclusion" };
            string[] suffixes = { "witness", "record", "approach", "mechanism", "dispute", "action", "balance", "conclusion" };
            float[] positions = { 17.3f, 21.1f, 26.4f, 30.2f, 35.9f, 39.7f, 45.4f, 49.2f };
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            var respawn = course.GetComponent<PlatformerRespawn>();
            for (int i = 0; i < names.Length; i++)
            {
                var point = StoryPoint("Ranger " + names[i] + " Story", course.transform, body,
                    "adv-verdant-reach-act-ranger-network-" + suffixes[i], positions[i], ground);
                var checkpoint = new GameObject("Ranger " + names[i] + " Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);
                checkpoint.localPosition = new Vector3(positions[i] - 1.3f, ground + .03f, 0f);
                ConfigureCheckpoint(point, checkpoint, respawn);
                points.InsertArrayElementAtIndex(3 + i);
                points.GetArrayElementAtIndex(3 + i).objectReferenceValue = point;
                if (i % 2 == 0)
                {
                    float scale = 2f / signal.bounds.size.y;
                    Scenery("Ranger Signal " + names[i], course.transform, signal,
                        new Vector3(positions[i] + .5f, ground + signal.bounds.extents.y * scale, 0f),
                        new Vector3(scale, scale, 1f), 2);
                }
            }
            var choice = StoryPoint("First Road Choice Story", course.transform, body, "trail-keeper-path-brook-2", 55f, ground);
            var choiceCheckpoint = new GameObject("First Road Choice Checkpoint").transform;
            choiceCheckpoint.SetParent(course.transform, false);
            choiceCheckpoint.localPosition = new Vector3(53.7f, ground + .03f, 0f);
            ConfigureCheckpoint(choice, choiceCheckpoint, respawn);
            points.InsertArrayElementAtIndex(11);
            points.GetArrayElementAtIndex(11).objectReferenceValue = choice;
            view.ApplyModifiedPropertiesWithoutUndo();
            course.transform.Find("Fernbrook Story").localPosition = new Vector3(58.5f, ground + 1f, 0f);
            course.transform.Find("Fernbrook Checkpoint").localPosition = new Vector3(60f, ground + .03f, 0f);
            var marker = course.transform.Find("Fernbrook Waymarker");
            marker.localPosition = new Vector3(59.1f, marker.localPosition.y, marker.localPosition.z);
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax = 61.1f; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
            var canopy = course.transform.Find("Forest Canopy");
            var canopySprite = canopy.GetComponent<SpriteRenderer>().sprite;
            var mirror = Scenery("Forest Canopy Extension", course.transform, canopySprite,
                canopy.localPosition + Vector3.right * (canopySprite.bounds.size.x * canopy.localScale.x), canopy.localScale, 10);
            mirror.GetComponent<SpriteRenderer>().flipX = true;
            var parallax = new SerializedObject(course.GetComponent<PlatformerParallax>());
            var layers = parallax.FindProperty("_layers");
            layers.InsertArrayElementAtIndex(layers.arraySize);
            var extension = layers.GetArrayElementAtIndex(layers.arraySize - 1);
            extension.FindPropertyRelative("Transform").objectReferenceValue = mirror;
            extension.FindPropertyRelative("Factor").vector2Value = new Vector2(.3f, .15f);
            parallax.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Add Ranger Trial Encounters")]
        public static void AddRangerTrials()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring ranger trials.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring ranger trials.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platform 8") != null || course.transform.Find("Ranger Trial A Story") != null)
                    throw new InvalidOperationException("The ranger trials already exist; edit them in the Inspector.");
                CreateRangerTrials(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The ranger trials could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateRangerTrials(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var existing = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = existing.transform.TransformPoint(existing.offset + Vector2.up * existing.size.y * .5f).y;
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            for (int i = 7; i < 9; i++)
            {
                var next = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, course.scene);
                next.name = "Platform " + (i + 1);
                next.transform.SetParent(course.transform, false);
                next.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
            }
            MoveStoryPoint(course, "Ranger Dispute Story", 45.4f);
            MoveStoryPoint(course, "Ranger Action Story", 49.2f);
            MoveStoryPoint(course, "Ranger Balance Story", 54.9f);
            MoveStoryPoint(course, "Ranger Conclusion Story", 68.2f);
            MoveStoryPoint(course, "First Road Choice Story", 73.9f);
            var disputeSignal = course.transform.Find("Ranger Signal Dispute");
            disputeSignal.localPosition = new Vector3(45.9f, disputeSignal.localPosition.y, disputeSignal.localPosition.z);
            var balanceSignal = course.transform.Find("Ranger Signal Balance");
            balanceSignal.localPosition = new Vector3(55.4f, balanceSignal.localPosition.y, balanceSignal.localPosition.z);
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            AddRangerTrialPoint(course, body, ground, points, 7, "Ranger Trial A Camp", "trial-a-camp", 35.9f);
            AddRangerTrialPoint(course, body, ground, points, 8, "Ranger Trial A", "trial-a", 39.7f);
            AddRangerTrialPoint(course, body, ground, points, 12, "Ranger Trial B Camp", "trial-b-camp", 58.7f);
            AddRangerTrialPoint(course, body, ground, points, 13, "Ranger Trial B", "trial-b", 64.4f);
            view.ApplyModifiedPropertiesWithoutUndo();
            course.transform.Find("Fernbrook Story").localPosition = new Vector3(77.4f, ground + 1f, 0f);
            course.transform.Find("Fernbrook Checkpoint").localPosition = new Vector3(79f, ground + .03f, 0f);
            var marker = course.transform.Find("Fernbrook Waymarker");
            marker.localPosition = new Vector3(78f, marker.localPosition.y, marker.localPosition.z);
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax = 80.1f; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
            var parallax = new SerializedObject(course.GetComponent<PlatformerParallax>());
            var layers = parallax.FindProperty("_layers");
            AddMirroredLayer(course, layers, "Forest Canopy", "Forest Canopy Extension 2", 2f, false, new Vector2(.3f, .15f), 10);
            AddMirroredLayer(course, layers, "Distant Valley", "Distant Valley Extension", 1f, true, new Vector2(.8f, .5f), -10);
            parallax.ApplyModifiedPropertiesWithoutUndo();
            CreateRangerTrialDecorations(course, ground);
        }

        [MenuItem("Tools/Aevareth/Add Ranger Trial Decorations")]
        public static void AddRangerTrialDecorations()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring ranger trial decorations.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring ranger trial decorations.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Ranger Trial A Shelter") != null || course.transform.Find("Ranger Trial A Marker") != null ||
                    course.transform.Find("Ranger Trial B Shelter") != null || course.transform.Find("Ranger Trial B Marker") != null)
                    throw new InvalidOperationException("The ranger trial decorations already exist; edit them in the Inspector.");
                var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
                float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
                CreateRangerTrialDecorations(course, ground);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The ranger trial decorations could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateRangerTrialDecorations(GameObject course, float ground)
        {
            var shelter = ImportWorldDecoration("ranger-camp.png");
            var marker = ImportWorldDecoration("ranger-trial-marker.png");
            foreach (var item in new[] { ("Ranger Trial A Shelter", shelter, 36.2f, 2f),
                ("Ranger Trial A Marker", marker, 40.2f, 1.7f), ("Ranger Trial B Shelter", shelter, 59f, 2f),
                ("Ranger Trial B Marker", marker, 64.9f, 1.7f) })
            {
                float scale = item.Item4 / item.Item2.bounds.size.y;
                Scenery(item.Item1, course.transform, item.Item2,
                    new Vector3(item.Item3, ground + item.Item2.bounds.extents.y * scale, 0f),
                    new Vector3(scale, scale, 1f), 2);
            }
        }

        private static Sprite ImportWorldDecoration(string file)
        {
            string path = Root + "Art/Worlds/Platformer/Verdant Reach/" + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The world decoration is missing: " + file);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("The world decoration could not be loaded: " + file);
        }

        [MenuItem("Tools/Aevareth/Extend Verdant Willow Refuge")]
        public static void ExtendWillowRefuge()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring Willow Refuge.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring Willow Refuge.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platform 10") != null || course.transform.Find("Willow Witness Story") != null)
                    throw new InvalidOperationException("Willow Refuge already exists; edit it in the Inspector.");
                CreateWillowRefuge(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Willow Refuge section could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateWillowRefuge(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            for (int i = 9; i < 15; i++)
            {
                var next = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, course.scene);
                next.name = "Platform " + (i + 1);
                next.transform.SetParent(course.transform, false);
                next.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
            }
            var refuge = ImportWorldDecoration("willow-refuge.png");
            var shelter = ImportWorldDecoration("ranger-camp.png");
            var marker = ImportWorldDecoration("ranger-trial-marker.png");
            string[] names = { "Witness", "Record", "Approach", "Mechanism", "Trial A Camp", "Trial A", "Dispute", "Action", "Balance", "Trial B Camp", "Trial B", "Conclusion" };
            string[] suffixes = { "witness", "record", "approach", "mechanism", "trial-a-camp", "trial-a", "dispute", "action", "balance", "trial-b-camp", "trial-b", "conclusion" };
            float[] positions = { 77.7f, 83.4f, 87.2f, 92.9f, 96.7f, 102.4f, 106.2f, 111.9f, 115.7f, 121.4f, 125.2f, 130.9f };
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            for (int i = 0; i < names.Length; i++)
            {
                var point = StoryPoint("Willow " + names[i] + " Story", course.transform, body,
                    "adv-verdant-reach-act-willow-refuge-" + suffixes[i], positions[i], ground);
                var checkpoint = new GameObject("Willow " + names[i] + " Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);
                checkpoint.localPosition = new Vector3(positions[i] - 1.3f, ground + .03f, 0f);
                ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
                points.InsertArrayElementAtIndex(16 + i);
                points.GetArrayElementAtIndex(16 + i).objectReferenceValue = point;
                Sprite art = i == 0 || i == 3 || i == 11 ? refuge : i == 4 || i == 9 ? shelter : i == 5 || i == 10 ? marker : null;
                if (art != null)
                {
                    float scale = (art == refuge ? 2.5f : 1.8f) / art.bounds.size.y;
                    Scenery("Willow Refuge " + names[i], course.transform, art,
                        new Vector3(positions[i] + .5f, ground + art.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
                }
            }
            view.ApplyModifiedPropertiesWithoutUndo();
            course.transform.Find("Fernbrook Story").localPosition = new Vector3(134.7f, ground + 1f, 0f);
            course.transform.Find("Fernbrook Checkpoint").localPosition = new Vector3(136.1f, ground + .03f, 0f);
            var waypoint = course.transform.Find("Fernbrook Waymarker");
            waypoint.localPosition = new Vector3(135.2f, waypoint.localPosition.y, waypoint.localPosition.z);
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax = 137.1f; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
            var parallax = new SerializedObject(course.GetComponent<PlatformerParallax>());
            AddMirroredLayer(course, parallax.FindProperty("_layers"), "Forest Canopy", "Forest Canopy Extension 3", 3f, true, new Vector2(.3f, .15f), 10);
            parallax.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Extend Verdant Hollow Investigation")]
        public static void ExtendHollowInvestigation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the Hollow investigation.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the Hollow investigation.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platform 16") != null || course.transform.Find("Hollow Witness Story") != null)
                    throw new InvalidOperationException("The Hollow investigation already exists; edit it in the Inspector.");
                CreateHollowInvestigation(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Hollow investigation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateHollowInvestigation(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            for (int i = 15; i < 23; i++)
            {
                var next = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, course.scene);
                next.name = "Platform " + (i + 1);
                next.transform.SetParent(course.transform, false);
                next.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
            }
            var hollow = ImportWorldDecoration("hollow-witness.png");
            var shelter = ImportWorldDecoration("ranger-camp.png");
            var marker = ImportWorldDecoration("ranger-trial-marker.png");
            string[] names = { "Meadow Shelter", "Emerald Falls", "Woodland Mechanism", "Hollow Witness", "Hollow Record", "Hollow Approach", "Hollow Mechanism", "Hollow Trial A Camp", "Hollow Trial A", "Hollow Dispute", "Hollow Action", "Hollow Balance", "Hollow Trial B Camp", "Hollow Trial B", "Hollow Conclusion" };
            string[] ids = { "trail-wild-meadow-path-brook-1", "wild-meadow", "trail-wild-meadow-path-bridge-1", "adv-verdant-reach-act-hollow-witness-witness", "adv-verdant-reach-act-hollow-witness-record", "adv-verdant-reach-act-hollow-witness-approach", "adv-verdant-reach-act-hollow-witness-mechanism", "adv-verdant-reach-act-hollow-witness-trial-a-camp", "adv-verdant-reach-act-hollow-witness-trial-a", "adv-verdant-reach-act-hollow-witness-dispute", "adv-verdant-reach-act-hollow-witness-action", "adv-verdant-reach-act-hollow-witness-balance", "adv-verdant-reach-act-hollow-witness-trial-b-camp", "adv-verdant-reach-act-hollow-witness-trial-b", "adv-verdant-reach-act-hollow-witness-conclusion" };
            float[] positions = { 140.4f, 144.2f, 149.9f, 153.7f, 159.4f, 163.2f, 168.9f, 172.7f, 178.4f, 182.2f, 187.9f, 191.7f, 197.4f, 201.2f, 206.9f };
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            for (int i = 0; i < names.Length; i++)
            {
                var point = StoryPoint(names[i] + " Story", course.transform, body, ids[i], positions[i], ground);
                var checkpoint = new GameObject(names[i] + " Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);
                checkpoint.localPosition = new Vector3(positions[i] - 1.3f, ground + .03f, 0f);
                ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
                points.InsertArrayElementAtIndex(points.arraySize);
                points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = point;
                Sprite art = i == 3 || i == 6 || i == 14 ? hollow : i == 0 || i == 7 || i == 12 ? shelter : i == 8 || i == 13 ? marker : null;
                if (art != null)
                {
                    float scale = (art == hollow ? 2.4f : 1.8f) / art.bounds.size.y;
                    Scenery((art == hollow ? "Hollow Witness " : "Hollow Landmark ") + names[i], course.transform, art,
                        new Vector3(positions[i] + .5f, ground + art.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
                }
            }
            view.ApplyModifiedPropertiesWithoutUndo();
            var map = Required<Aevareth.Adventure.MapDefinition>("Data/Adventure/Maps/verdant-reach.asset");
            var meadow = Array.Find(map.Nodes, node => node != null && node.Id == "wild-meadow");
            if (meadow?.WildPool == null || meadow.WildPool.Length == 0 || meadow.WildPool[0]?.Front == null)
                throw new InvalidOperationException("The Emerald Falls monster artwork is missing.");
            var monster = meadow.WildPool[0].Front;
            float monsterScale = 1.6f / monster.bounds.size.y;
            Scenery("Emerald Falls Companion", course.transform, monster,
                new Vector3(144.8f, ground + monster.bounds.extents.y * monsterScale, 0f),
                new Vector3(monsterScale, monsterScale, 1f), 3);
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax = 213.1f; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
            var parallax = new SerializedObject(course.GetComponent<PlatformerParallax>());
            var layers = parallax.FindProperty("_layers");
            AddMirroredLayer(course, layers, "Forest Canopy", "Forest Canopy Extension 4", 4f, false, new Vector2(.3f, .15f), 10);
            AddMirroredLayer(course, layers, "Forest Canopy", "Forest Canopy Extension 5", 5f, true, new Vector2(.3f, .15f), 10);
            parallax.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Extend Verdant Shrine and Passage")]
        public static void ExtendVerdantShrine()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the Verdant shrine.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the Verdant shrine.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platform 24") != null || course.transform.Find("Verdant Guardian Story") != null)
                    throw new InvalidOperationException("The Verdant shrine already exists; edit it in the Inspector.");
                CreateVerdantShrine(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Verdant shrine section could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateVerdantShrine(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
            var platformAsset = Required<GameObject>("Prefabs/VerdantPlatform.prefab");
            for (int i = 23; i < 30; i++)
            {
                var next = (GameObject)PrefabUtility.InstantiatePrefab(platformAsset, course.scene);
                next.name = "Platform " + (i + 1);
                next.transform.SetParent(course.transform, false);
                next.transform.localPosition = new Vector3(i * 9.5f, 0f, 0f);
            }
            var shrine = ImportWorldDecoration("verdant-shrine.png");
            var passage = ImportWorldDecoration("verdant-passage.png");
            var shelter = ImportWorldDecoration("ranger-camp.png");
            var map = Required<Aevareth.Adventure.MapDefinition>("Data/Adventure/Maps/verdant-reach.asset");
            string[] names = { "Willow Bridge", "Canopy Shelter", "Canopy Hollow", "Shared Resolution", "Lorekeeper", "Ancient Grove Shelter", "Ancient Grove", "Last Promise", "Shrine Rise", "Sentinel Shelter", "Shrine Sentinel", "Skyward Chapel", "Guardian Shelter", "Verdant Guardian", "Verdant Passage" };
            string[] ids = { "path-bridge", "trail-path-bridge-wild-canopy-1", "wild-canopy", "trail-wild-canopy-lorekeeper-1", "lorekeeper", "trail-wild-ruins-lorekeeper-1", "wild-ruins", "trail-wild-ruins-path-rise-1", "path-rise", "trail-sentinel-path-rise-1", "sentinel", "shrine", "trail-shrine-guardian-1", "guardian", "world-passage" };
            float[] positions = { 210.7f, 216.4f, 220.2f, 225.9f, 229.7f, 235.4f, 239.2f, 244.9f, 248.7f, 254.4f, 258.2f, 263.9f, 267.7f, 273.4f, 277.2f };
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            for (int i = 0; i < names.Length; i++)
            {
                var point = StoryPoint(names[i] + " Story", course.transform, body, ids[i], positions[i], ground);
                var checkpoint = new GameObject(names[i] + " Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);
                checkpoint.localPosition = new Vector3(positions[i] - 1.3f, ground + .03f, 0f);
                ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
                points.InsertArrayElementAtIndex(points.arraySize);
                points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = point;
                Sprite art = i == 11 ? shrine : i == 14 ? passage : i == 1 || i == 5 || i == 9 || i == 12 ? shelter : null;
                if (art != null)
                {
                    float scale = (art == shrine || art == passage ? 3f : 1.8f) / art.bounds.size.y;
                    string artName = i == 11 ? "Verdant Shrine Landmark" : i == 14 ? "Verdant Passage Landmark" : names[i] + " Landmark";
                    Scenery(artName, course.transform, art,
                        new Vector3(positions[i] + .6f, ground + art.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
                }
                if (i == 2 || i == 6 || i == 10 || i == 13)
                {
                    var node = Array.Find(map.Nodes, n => n != null && n.Id == ids[i]);
                    var monster = node?.TrainerMonster != null ? node.TrainerMonster : node?.WildPool != null && node.WildPool.Length > 0 ? node.WildPool[0] : null;
                    var sprite = node?.Trigger == NodeTrigger.Trainer ? PlatformerWorldSceneAuthoring.TrainerCharacterSprite(map, node, node.Speaker) : monster?.Front;
                    if (sprite == null) throw new InvalidOperationException("The encounter artwork is missing at " + ids[i]);
                    float scale = (node.Trigger == NodeTrigger.Trainer ? 1.9f : i == 13 ? 2.2f : 1.6f) / sprite.bounds.size.y;
                    Scenery(names[i] + (node.Trigger == NodeTrigger.Trainer ? " Trainer" : " Companion"), course.transform, sprite,
                        new Vector3(positions[i] + .6f, ground + sprite.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 3);
                }
            }
            view.ApplyModifiedPropertiesWithoutUndo();
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax = 279.6f; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
            var parallax = new SerializedObject(course.GetComponent<PlatformerParallax>());
            var layers = parallax.FindProperty("_layers");
            AddMirroredLayer(course, layers, "Forest Canopy", "Forest Canopy Extension 6", 6f, false, new Vector2(.3f, .15f), 10);
            AddMirroredLayer(course, layers, "Distant Valley", "Distant Valley Extension 2", 2f, false, new Vector2(.8f, .5f), -10);
            parallax.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Add Verdant First Road Witness")]
        public static void AddFirstRoadWitness()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the first road witness.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the first road witness.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("First Road Witness Story") != null || course.transform.Find("Platform 31") != null)
                    throw new InvalidOperationException("The first road witness already exists; edit it in the Inspector.");
                CreateFirstRoadWitness(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The first road witness could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateFirstRoadWitness(GameObject course)
        {
            var body = course.GetComponentInChildren<PlatformerMotor>(true).GetComponent<Rigidbody2D>();
            var platform = course.transform.Find("Platform 3").GetComponent<BoxCollider2D>();
            float ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y;
            var view = new SerializedObject(course.GetComponent<PlatformerAdventureView>());
            var points = view.FindProperty("_storyPoints");
            const float shift = 9.5f;
            for (int i = 0; i < points.arraySize; i++)
            {
                var point = (PlatformerStoryPoint)points.GetArrayElementAtIndex(i).objectReferenceValue;
                if (point.transform.localPosition.x < 76f) continue;
                point.transform.localPosition += Vector3.right * shift;
                var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
                checkpoint.localPosition += Vector3.right * shift;
            }
            foreach (Transform child in course.transform)
            {
                if (child.localPosition.x < 76f || child.GetComponent<SpriteRenderer>() == null ||
                    child.name.StartsWith("Platform ", StringComparison.Ordinal) ||
                    child.name.StartsWith("Forest Canopy", StringComparison.Ordinal) ||
                    child.name.StartsWith("Distant Valley", StringComparison.Ordinal)) continue;
                child.localPosition += Vector3.right * shift;
            }
            var next = (GameObject)PrefabUtility.InstantiatePrefab(Required<GameObject>("Prefabs/VerdantPlatform.prefab"), course.scene);
            next.name = "Platform 31";
            next.transform.SetParent(course.transform, false);
            next.transform.localPosition = new Vector3(30 * shift, 0f, 0f);

            var witness = StoryPoint("First Road Witness Story", course.transform, body, "adv-route-a", 79.6f, ground);
            var witnessFields = new SerializedObject(witness);
            witnessFields.FindProperty("_alternativeLocationId").stringValue = "adv-route-b";
            witnessFields.ApplyModifiedPropertiesWithoutUndo();
            var witnessCheckpoint = new GameObject("First Road Witness Checkpoint").transform;
            witnessCheckpoint.SetParent(course.transform, false);
            witnessCheckpoint.localPosition = new Vector3(78.3f, ground + .03f, 0f);
            ConfigureCheckpoint(witness, witnessCheckpoint, course.GetComponent<PlatformerRespawn>());
            points.InsertArrayElementAtIndex(16);
            points.GetArrayElementAtIndex(16).objectReferenceValue = witness;
            view.ApplyModifiedPropertiesWithoutUndo();

            var marker = ImportWorldDecoration("ranger-signal-post.png");
            float scale = 2f / marker.bounds.size.y;
            Scenery("First Road Witness Landmark", course.transform, marker,
                new Vector3(80.1f, ground + marker.bounds.extents.y * scale, 0f), new Vector3(scale, scale, 1f), 2);
            var camera = new SerializedObject(course.GetComponentInChildren<PlatformerCamera>(true));
            var bounds = camera.FindProperty("_bounds");
            var rect = bounds.rectValue; rect.xMax += shift; bounds.rectValue = rect;
            camera.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MoveStoryPoint(GameObject course, string name, float x)
        {
            var point = course.transform.Find(name);
            point.localPosition = new Vector3(x, point.localPosition.y, point.localPosition.z);
            var checkpoint = (Transform)new SerializedObject(point.GetComponent<PlatformerStoryPoint>()).FindProperty("_checkpoint").objectReferenceValue;
            checkpoint.localPosition = new Vector3(x - 1.3f, checkpoint.localPosition.y, checkpoint.localPosition.z);
        }

        private static void AddRangerTrialPoint(GameObject course, Rigidbody2D body, float ground, SerializedProperty points,
            int index, string name, string suffix, float x)
        {
            var point = StoryPoint(name + " Story", course.transform, body, "adv-verdant-reach-act-ranger-network-" + suffix, x, ground);
            var checkpoint = new GameObject(name + " Checkpoint").transform;
            checkpoint.SetParent(course.transform, false);
            checkpoint.localPosition = new Vector3(x - 1.3f, ground + .03f, 0f);
            ConfigureCheckpoint(point, checkpoint, course.GetComponent<PlatformerRespawn>());
            points.InsertArrayElementAtIndex(index);
            points.GetArrayElementAtIndex(index).objectReferenceValue = point;
        }

        private static void AddMirroredLayer(GameObject course, SerializedProperty layers, string sourceName,
            string name, float widths, bool flip, Vector2 factor, int order)
        {
            var source = course.transform.Find(sourceName);
            var sprite = source.GetComponent<SpriteRenderer>().sprite;
            var layer = Scenery(name, course.transform, sprite,
                source.localPosition + Vector3.right * (sprite.bounds.size.x * source.localScale.x * widths), source.localScale, order);
            layer.GetComponent<SpriteRenderer>().flipX = flip;
            layers.InsertArrayElementAtIndex(layers.arraySize);
            var entry = layers.GetArrayElementAtIndex(layers.arraySize - 1);
            entry.FindPropertyRelative("Transform").objectReferenceValue = layer;
            entry.FindPropertyRelative("Factor").vector2Value = factor;
        }

        [MenuItem("Tools/Aevareth/Add Verdant Course Navigation")]
        public static void AddNavigation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring course navigation.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring course navigation.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                if (course.transform.Find("Platformer HUD/Safe Controls/PlatformerHomeButton") != null ||
                    course.transform.Find("Platformer HUD/Safe Controls/PlatformerLocationsButton") != null)
                    throw new InvalidOperationException("Course navigation already exists; edit it in the Inspector.");
                CreateNavigation(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The course navigation could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void CreateNavigation(GameObject course)
        {
            var parent = course.transform.Find("Platformer HUD/Safe Controls");
            var view = course.GetComponent<PlatformerAdventureView>();
            if (parent == null || view == null) throw new InvalidOperationException("The course HUD or view is missing.");
            var artwork = Required<Sprite>("Art/UI/Generated/Buttons/button_secondary.png");
            var fields = new SerializedObject(view);
            fields.FindProperty("_homeButton").objectReferenceValue = NavigationButton(parent, artwork, "PlatformerHomeButton", "Home", -310f);
            fields.FindProperty("_worldsButton").objectReferenceValue = NavigationButton(parent, artwork, "PlatformerWorldsButton", "Worlds", 0f);
            fields.FindProperty("_journalButton").objectReferenceValue = NavigationButton(parent, artwork, "PlatformerJournalButton", "Journal", 310f);
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button NavigationButton(Transform parent, Sprite artwork, string name, string label, float x)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -34f);
            rect.sizeDelta = new Vector2(280f, 92f);
            var image = go.GetComponent<Image>();
            image.sprite = artwork;
            image.type = Image.Type.Sliced;
            var textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textObject.layer = 5;
            textObject.transform.SetParent(go.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label; text.fontSize = 34; text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.98f, .88f, .68f); text.raycastTarget = false;
            return go.GetComponent<Button>();
        }

        [MenuItem("Tools/Aevareth/Author Wayfarer Course HUD")]
        public static void AuthorWayfarerHud()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the course HUD.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the course HUD.");

            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                BuildWayfarerHud(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The Wayfarer course HUD could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void BuildWayfarerHud(GameObject course)
        {
            var canvas = course.transform.Find("Platformer HUD");
            var safe = canvas != null ? canvas.Find("Safe Controls") : null;
            var view = course.GetComponent<PlatformerAdventureView>();
            if (safe == null || view == null || canvas.Find("Safe Wayfarer HUD") != null)
                throw new InvalidOperationException("The original course HUD is missing or has already been redesigned.");

            var medallion = Required<Sprite>("Art/UI/Generated/Buttons/wayfarer_medallion.png");
            var parchment = Required<Sprite>("Art/UI/Generated/Panels/wayfarer_parchment.png");
            var arrow = Required<Sprite>("Art/UI/Generated/Icons/States/state_arrow.png");
            var pauseIcon = Required<Sprite>("Art/UI/Generated/Icons/States/state_pause.png");
            var homeIcon = Required<Sprite>("Art/UI/Generated/Icons/Navigation/nav_home.png");
            var mapIcon = Required<Sprite>("Art/UI/Generated/Icons/Navigation/nav_map.png");
            var codexIcon = Required<Sprite>("Art/UI/Generated/Icons/Navigation/nav_codex.png");
            var font = Required<Font>("Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");

            RestyleControl(safe.Find("Left"), medallion, arrow, 180f);
            RestyleControl(safe.Find("Right"), medallion, arrow, 0f);
            RestyleControl(safe.Find("Jump"), medallion, arrow, 90f);

            var overlay = NewRect("Safe Wayfarer HUD", canvas);
            overlay.gameObject.AddComponent<AevarethSafeArea>();
            Stretch(overlay);

            var worldPanel = NewImage("World Name Panel", safe, parchment, new Vector2(720f, 218f));
            worldPanel.type = Image.Type.Simple;
            worldPanel.raycastTarget = false;
            var worldRect = (RectTransform)worldPanel.transform;
            worldRect.anchorMin = worldRect.anchorMax = worldRect.pivot = new Vector2(.5f, 1f);
            worldRect.anchoredPosition = new Vector2(0f, -24f);
            var title = WayfarerText("World Name", worldRect, font, 42, FontStyle.Bold, new Vector2(0f, 42f), new Vector2(620f, 52f));
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 32;
            title.resizeTextMaxSize = 42;
            title.text = "Verdant Reach";
            var objective = BuildObjectiveText(worldRect, font);
            objective.text = "Follow the forest path";
            var objectivePanel = worldPanel.gameObject.AddComponent<PlatformerObjectivePanel>();
            var objectiveFields = new SerializedObject(objectivePanel);
            objectiveFields.FindProperty("_worldName").objectReferenceValue = title;
            objectiveFields.FindProperty("_objective").objectReferenceValue = objective;
            objectiveFields.ApplyModifiedPropertiesWithoutUndo();

            var pause = WayfarerButton("Pause Button", safe, medallion, pauseIcon, 0f);
            var pauseRect = (RectTransform)pause.transform;
            pauseRect.anchorMin = pauseRect.anchorMax = pauseRect.pivot = new Vector2(1f, 1f);
            pauseRect.anchoredPosition = new Vector2(-28f, -28f);
            pauseRect.sizeDelta = new Vector2(142f, 142f);

            var modal = NewRect("Pause Modal", overlay);
            Stretch(modal);
            var backdrop = NewImage("Backdrop", modal, null, Vector2.zero);
            Stretch((RectTransform)backdrop.transform);
            backdrop.color = new Color(.10f, .075f, .05f, .72f);
            var backdropButton = backdrop.gameObject.AddComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;
            var panel = NewImage("Navigation Panel", modal, parchment, new Vector2(790f, 330f));
            panel.type = Image.Type.Simple;
            panel.raycastTarget = true;
            var panelRect = (RectTransform)panel.transform;
            panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(.5f, .5f);
            panelRect.anchoredPosition = Vector2.zero;

            var home = MoveNavigation(safe, "PlatformerHomeButton", panelRect, "Home", medallion, homeIcon, -230f);
            var worlds = MoveNavigation(safe, "PlatformerWorldsButton", panelRect, "Adventure", medallion, mapIcon, 0f);
            var codex = MoveNavigation(safe, "PlatformerJournalButton", panelRect, "Codex", medallion, codexIcon, 230f);
            modal.gameObject.SetActive(false);

            var fields = new SerializedObject(view);
            fields.FindProperty("_pauseButton").objectReferenceValue = pause;
            fields.FindProperty("_pauseBackdropButton").objectReferenceValue = backdropButton;
            fields.FindProperty("_pauseRoot").objectReferenceValue = modal.gameObject;
            fields.FindProperty("_homeButton").objectReferenceValue = home;
            fields.FindProperty("_worldsButton").objectReferenceValue = worlds;
            fields.FindProperty("_codexButton").objectReferenceValue = codex;
            fields.FindProperty("_journalButton").objectReferenceValue = null;
            fields.FindProperty("_objectivePanel").objectReferenceValue = objectivePanel;
            fields.ApplyModifiedPropertiesWithoutUndo();

        }

        [MenuItem("Tools/Aevareth/Refine Wayfarer Course HUD")]
        public static void RefineWayfarerHud()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before refining the course HUD.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before refining the course HUD.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var world = course.transform.Find("Platformer HUD/Safe Controls/World Name Panel");
                var modal = course.transform.Find("Platformer HUD/Safe Wayfarer HUD/Pause Modal/Navigation Panel");
                var title = world != null ? world.Find("World Name") : null;
                var objective = world != null ? world.Find("Quest Objective") : null;
                if (world == null || modal == null || title == null || objective == null ||
                    ((RectTransform)world).sizeDelta != new Vector2(720f, 188f) ||
                    ((RectTransform)modal).sizeDelta != new Vector2(790f, 290f) ||
                    world.GetComponent<Image>().type != Image.Type.Sliced || modal.GetComponent<Image>().type != Image.Type.Sliced)
                    throw new InvalidOperationException("The expected initial Wayfarer HUD is missing or has already been edited; preserve the current Inspector design.");
                ((RectTransform)world).sizeDelta = new Vector2(720f, 218f);
                world.GetComponent<Image>().type = Image.Type.Simple;
                ((RectTransform)modal).sizeDelta = new Vector2(790f, 330f);
                modal.GetComponent<Image>().type = Image.Type.Simple;
                var titleRect = (RectTransform)title;
                titleRect.anchoredPosition = new Vector2(0f, 42f);
                titleRect.sizeDelta = new Vector2(620f, 52f);
                var titleText = title.GetComponent<Text>();
                titleText.fontSize = 42;
                titleText.resizeTextForBestFit = true;
                titleText.resizeTextMinSize = 32;
                titleText.resizeTextMaxSize = 42;
                var objectiveRect = (RectTransform)objective;
                objectiveRect.anchoredPosition = new Vector2(0f, -30f);
                objectiveRect.sizeDelta = new Vector2(610f, 80f);
                var objectiveText = objective.GetComponent<Text>();
                objectiveText.fontSize = 28;
                objectiveText.resizeTextForBestFit = true;
                objectiveText.resizeTextMinSize = 22;
                objectiveText.resizeTextMaxSize = 28;
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The refined Wayfarer HUD could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Project/Unify Course Navigation Artwork")]
        public static void UnifyCourseNavigationArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var fields = new SerializedObject(view);
                string[] names = { "_homeButton", "_worldsButton", "_codexButton" };
                string[] art = { "nav_art_home.png", "nav_art_adventure.png", "nav_art_codex.png" };
                for (int i = 0; i < names.Length; i++)
                {
                    var button = fields.FindProperty(names[i]).objectReferenceValue as Button;
                    var image = button != null ? button.transform.Find("Icon")?.GetComponent<Image>() : null;
                    var sprite = Required<Sprite>("Art/UI/Generated/Icons/Navigation/" + art[i]);
                    if (button == null || image == null || button.targetGraphic == null)
                        throw new InvalidOperationException("Missing existing course navigation control: " + names[i]);
                    image.sprite = sprite; image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;
                    var rect = image.rectTransform;
                    rect.anchorMin = new Vector2(.04f, .04f); rect.anchorMax = new Vector2(.96f, .96f);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var face = button.GetComponent<Image>();
                    if (face == null) throw new InvalidOperationException("The course button needs its authored hit target.");
                    button.targetGraphic = face; face.color = new Color(1f, 1f, 1f, 0f); face.raycastTarget = true;
                }
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("Could not save the course navigation artwork.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void RestyleControl(Transform control, Sprite medallion, Sprite arrow, float angle)
        {
            if (control == null || control.GetComponent<PlatformerTouchButton>() == null)
                throw new InvalidOperationException("A course touch control is missing.");
            control.GetComponent<Image>().sprite = medallion;
            var label = control.Find("Label");
            if (label != null) UnityEngine.Object.DestroyImmediate(label.gameObject);
            AddWayfarerIcon(control, arrow, angle);
        }

        private static Button MoveNavigation(Transform oldParent, string oldName, Transform parent, string name,
            Sprite medallion, Sprite icon, float x)
        {
            var existing = oldParent.Find(oldName);
            if (existing == null || existing.GetComponent<Button>() == null)
                throw new InvalidOperationException("A course navigation button is missing: " + oldName);
            existing.SetParent(parent, false);
            existing.name = name;
            var rect = (RectTransform)existing;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, 0f);
            rect.sizeDelta = new Vector2(180f, 180f);
            var image = existing.GetComponent<Image>();
            image.sprite = medallion;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            var label = existing.Find("Label");
            if (label != null) UnityEngine.Object.DestroyImmediate(label.gameObject);
            AddWayfarerIcon(existing, icon, 0f);
            return existing.GetComponent<Button>();
        }

        private static Button WayfarerButton(string name, Transform parent, Sprite background, Sprite icon, float angle)
        {
            var image = NewImage(name, parent, background, new Vector2(160f, 160f));
            image.preserveAspect = true;
            var button = image.gameObject.AddComponent<Button>();
            AddWayfarerIcon(image.transform, icon, angle);
            return button;
        }

        private static void AddWayfarerIcon(Transform parent, Sprite sprite, float angle)
        {
            var icon = NewImage("Icon", parent, sprite, Vector2.zero);
            var rect = (RectTransform)icon.transform;
            rect.anchorMin = new Vector2(.22f, .22f);
            rect.anchorMax = new Vector2(.78f, .78f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            icon.color = new Color(.32f, .19f, .10f, 1f);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        private static Text WayfarerText(string name, Transform parent, Font font, int size, FontStyle style,
            Vector2 position, Vector2 dimensions)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.28f, .16f, .09f);
            text.raycastTarget = false;
            return text;
        }

        private static Text BuildObjectiveText(RectTransform panel, Font font)
        {
            var objective = WayfarerText("Quest Objective", panel, font, 28, FontStyle.Normal, new Vector2(0f, -30f), new Vector2(610f, 80f));
            StyleCourseObjective(objective);
            return objective;
        }

        private static bool StyleCourseObjective(Text objective)
        {
            const int minimumFontSize = 28, maximumFontSize = 34;
            Color ink = new Color32(49, 29, 17, 255);
            if (objective.fontSize == maximumFontSize && objective.fontStyle == FontStyle.Bold && objective.color == ink &&
                objective.resizeTextForBestFit && objective.resizeTextMinSize == minimumFontSize && objective.resizeTextMaxSize == maximumFontSize)
                return false;
            objective.fontSize = maximumFontSize;
            objective.fontStyle = FontStyle.Bold;
            objective.color = ink;
            objective.resizeTextForBestFit = true;
            objective.resizeTextMinSize = minimumFontSize;
            objective.resizeTextMaxSize = maximumFontSize;
            return true;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Vector2 size)
        {
            var rect = NewRect(name, parent);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void CreateStoryPoints(GameObject course, Rigidbody2D body, float ground)
        {
            const string liraPath = Root + "Art/UI/Adventure/V2/lira-platformer.png";
            var importer = AssetImporter.GetAtPath(liraPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The Lira sprite is missing.");
            if (importer.spriteImportMode != SpriteImportMode.Single || importer.textureCompression != TextureImporterCompression.Uncompressed ||
                !importer.mipmapEnabled || importer.filterMode != FilterMode.Trilinear)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.SaveAndReimport();
            }
            var lira = AssetDatabase.LoadAssetAtPath<Sprite>(liraPath);
            if (lira == null) throw new InvalidOperationException("The Lira sprite could not be loaded.");
            float liraScale = 1.8f / lira.bounds.size.y;
            Scenery("Lira", course.transform, lira,
                new Vector3(8.6f, ground + lira.bounds.extents.y * liraScale, 0f),
                new Vector3(liraScale, liraScale, 1f), 4);
            var entry = StoryPoint("Entry Story", course.transform, body, "arrival", -2.5f, ground);
            var keeper = StoryPoint("Keeper Story", course.transform, body, "keeper", 8.1f, ground);
            var respawn = course.GetComponent<PlatformerRespawn>();
            ConfigureCheckpoint(entry, course.transform.Find("Entry Spawn"), respawn);
            ConfigureCheckpoint(keeper, Checkpoint(course.transform, ground), respawn);
            var view = new SerializedObject(course.AddComponent<PlatformerAdventureView>());
            view.FindProperty("_controls").objectReferenceValue = course.GetComponentInChildren<PlatformerTouchControls>(true);
            view.FindProperty("_camera").objectReferenceValue = course.GetComponentInChildren<PlatformerCamera>(true);
            var points = view.FindProperty("_storyPoints");
            points.arraySize = 2;
            points.GetArrayElementAtIndex(0).objectReferenceValue = entry;
            points.GetArrayElementAtIndex(1).objectReferenceValue = keeper;
            view.ApplyModifiedPropertiesWithoutUndo();
            CreateFernbrook(course, body, ground);
            CreateRangerEvidence(course, body, ground);
            CreateRangerInvestigation(course);
            CreateRangerTrials(course);
            CreateWillowRefuge(course);
            CreateHollowInvestigation(course);
            CreateVerdantShrine(course);
            CreateFirstRoadWitness(course);
        }

        private static Transform Checkpoint(Transform parent, float ground)
        {
            var checkpoint = new GameObject("Keeper Checkpoint").transform;
            checkpoint.SetParent(parent, false);
            checkpoint.localPosition = new Vector3(10f, ground + .03f, 0f);
            return checkpoint;
        }

        private static void ConfigureCheckpoint(PlatformerStoryPoint point, Transform checkpoint, PlatformerRespawn respawn)
        {
            var fields = new SerializedObject(point);
            fields.FindProperty("_checkpoint").objectReferenceValue = checkpoint;
            fields.FindProperty("_respawn").objectReferenceValue = respawn;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static PlatformerStoryPoint StoryPoint(string name, Transform parent, Rigidbody2D player, string location, float x, float ground)
        {
            var go = new GameObject(name, typeof(BoxCollider2D), typeof(PlatformerStoryPoint));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, ground + 1f, 0f);
            var collider = go.GetComponent<BoxCollider2D>();
            collider.isTrigger = true;
            collider.size = new Vector2(1.4f, 2.2f);
            var point = go.GetComponent<PlatformerStoryPoint>();
            var fields = new SerializedObject(point);
            fields.FindProperty("_player").objectReferenceValue = player;
            fields.FindProperty("_worldId").stringValue = "verdant-reach";
            fields.FindProperty("_locationId").stringValue = location;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return point;
        }

        private static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(Root + path) ?? throw new InvalidOperationException("Missing asset: " + path);

        private static Transform Scenery(string name, Transform parent, Sprite sprite, Vector3 position, Vector3 scale, int order)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return go.transform;
        }

        private static void CreateControls(Transform parent, PlatformerMotor motor, Sprite artwork)
        {
            var canvasObject = new GameObject("Platformer HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(parent, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0f;
            var safe = new GameObject("Safe Controls", typeof(RectTransform), typeof(AevarethSafeArea), typeof(PlatformerTouchControls));
            safe.layer = 5;
            safe.transform.SetParent(canvasObject.transform, false);
            var safeRect = (RectTransform)safe.transform;
            safeRect.anchorMin = Vector2.zero; safeRect.anchorMax = Vector2.one;
            safeRect.offsetMin = safeRect.offsetMax = Vector2.zero;
            var left = Control("Left", "<", safe.transform, artwork, new Vector2(0f, 0f), new Vector2(120f, 150f));
            var right = Control("Right", ">", safe.transform, artwork, new Vector2(0f, 0f), new Vector2(300f, 150f));
            var jump = Control("Jump", "^", safe.transform, artwork, new Vector2(1f, 0f), new Vector2(-130f, 150f));
            var fields = new SerializedObject(safe.GetComponent<PlatformerTouchControls>());
            fields.FindProperty("_motor").objectReferenceValue = motor;
            fields.FindProperty("_left").objectReferenceValue = left;
            fields.FindProperty("_right").objectReferenceValue = right;
            fields.FindProperty("_jump").objectReferenceValue = jump;
            fields.ApplyModifiedPropertiesWithoutUndo();
            ConfigureModalControls(safe.GetComponent<PlatformerTouchControls>());
        }

        private static PlatformerTouchButton Control(string name, string label, Transform parent, Sprite artwork, Vector2 anchor, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(PlatformerTouchButton));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(160f, 160f);
            var image = go.GetComponent<Image>();
            image.sprite = artwork;
            image.preserveAspect = true;
            var textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            textObject.layer = 5;
            textObject.transform.SetParent(go.transform, false);
            var textRect = (RectTransform)textObject.transform;
            textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
            var text = textObject.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label;
            text.fontSize = 74;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(.98f, .88f, .58f);
            text.raycastTarget = false;
            return go.GetComponent<PlatformerTouchButton>();
        }
    }
}
