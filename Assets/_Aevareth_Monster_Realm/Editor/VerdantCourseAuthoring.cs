using System;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Authors one Verdant traversal prefab without changing any open scene.</summary>
    public static class VerdantCourseAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Output = Root + "Prefabs/VerdantCourse.prefab";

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
            var distant = Required<Sprite>("Art/Worlds/Platformer/verdant-reach-distant.png");
            var canopy = Required<Sprite>("Art/Worlds/Platformer/verdant-reach-canopy.png");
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
                CreateFeedback(course);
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

        [MenuItem("Tools/Aevareth/Add Verdant Feedback Notice")]
        public static void AddFeedback()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring feedback.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring feedback.");
            var course = PrefabUtility.LoadPrefabContents(Output);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                if (view == null || new SerializedObject(view).FindProperty("_feedbackRoot").objectReferenceValue != null ||
                    course.transform.Find("Platformer HUD/Safe Controls/Feedback Notice") != null)
                    throw new InvalidOperationException("The course is missing its view or already has feedback; edit it in the Inspector.");
                CreateFeedback(course);
                if (PrefabUtility.SaveAsPrefabAsset(course, Output) == null)
                    throw new InvalidOperationException("The course feedback could not be saved.");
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
            const string path = Root + "Art/Worlds/Platformer/fernbrook-waymarker.png";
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
            const string path = Root + "Art/Worlds/Platformer/ranger-evidence-slates.png";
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

        private static void CreateFeedback(GameObject course)
        {
            var parent = course.transform.Find("Platformer HUD/Safe Controls");
            var view = course.GetComponent<PlatformerAdventureView>();
            if (parent == null || view == null) throw new InvalidOperationException("The course HUD or view is missing.");
            var notice = new GameObject("Feedback Notice", typeof(RectTransform), typeof(Image));
            notice.layer = 5;
            notice.transform.SetParent(parent, false);
            var rect = (RectTransform)notice.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -70f);
            rect.sizeDelta = new Vector2(920f, 180f);
            var image = notice.GetComponent<Image>();
            image.sprite = Required<Sprite>("Art/UI/Generated/Panels/toast.png");
            image.type = Image.Type.Sliced;
            image.raycastTarget = false;
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelObject.layer = 5;
            labelObject.transform.SetParent(notice.transform, false);
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(55f, 25f); labelRect.offsetMax = new Vector2(-55f, -25f);
            var label = labelObject.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 34;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 24; label.resizeTextMaxSize = 34;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(.98f, .88f, .68f);
            label.raycastTarget = false;
            notice.SetActive(false);
            var fields = new SerializedObject(view);
            fields.FindProperty("_feedbackRoot").objectReferenceValue = notice;
            fields.FindProperty("_feedbackLabel").objectReferenceValue = label;
            fields.ApplyModifiedPropertiesWithoutUndo();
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
