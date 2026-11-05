using System;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Creates only the platformer player prefab; it never saves open scenes.</summary>
    public static class PlatformerPlayerAuthoring
    {
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab";

        [MenuItem("Tools/Aevareth/Platformer/Tune Authored Movement")]
        public static void TuneMovement()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !Aevareth.Core.JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var player = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var motor = player.GetComponent<PlatformerMotor>();
                if (motor == null) throw new InvalidOperationException("Preserve the existing player prefab and motor binding.");
                TuneMotor(motor);
                if (PrefabUtility.SaveAsPrefabAsset(player, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save the tuned player.");
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            // Courses retain nested player instances; only explicit old movement overrides need updating.
            foreach (string id in Aevareth.Adventure.RealmAdventureContent.WorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<Aevareth.Adventure.MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
                string path = "Assets/_Aevareth_Monster_Realm/Prefabs/" + (id == "verdant-reach" ? "VerdantCourse" :
                    id == "tideglass-coast" ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
                var course = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var motor in course.GetComponentsInChildren<PlatformerMotor>(true)) TuneMotor(motor);
                    if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(course); }
            }
            AssetDatabase.SaveAssets();
        }

        private static void TuneMotor(PlatformerMotor motor)
        {
            var fields = new SerializedObject(motor);
            fields.FindProperty("_moveSpeed").floatValue = 3f;
            fields.FindProperty("_jumpSpeed").floatValue = 8.3f;
            fields.FindProperty("_runMultiplier").floatValue = 1.2f;
            fields.FindProperty("_slideSpeed").floatValue = 4.2f;
            fields.FindProperty("_slideSeconds").floatValue = .22f;
            fields.FindProperty("_acceleration").floatValue = 32f;
            fields.FindProperty("_braking").floatValue = 48f;
            fields.FindProperty("_coyoteSeconds").floatValue = .1f;
            fields.FindProperty("_jumpBufferSeconds").floatValue = .12f;
            fields.FindProperty("_maximumFallSpeed").floatValue = 12f;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Author Platformer Player Prefab")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring the player prefab.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scene changes before authoring the player prefab.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                throw new InvalidOperationException("The platformer player prefab already exists; edit it in the Inspector.");

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject player = null;
            try
            {
                player = new GameObject("Platformer Player");
                SceneManager.MoveGameObjectToScene(player, preview);
                player.SetActive(false);
                var body = player.AddComponent<Rigidbody2D>();
                body.gravityScale = 3f;
                body.freezeRotation = true;
                body.interpolation = RigidbodyInterpolation2D.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                var collider = player.AddComponent<CapsuleCollider2D>();
                collider.size = new Vector2(.7f, 1.8f);
                collider.offset = new Vector2(0f, .9f);
                var motor = player.AddComponent<PlatformerMotor>();
                var presentation = player.AddComponent<PlatformerAvatar>();

                var art = new GameObject("Adventurer Artwork", typeof(RectTransform), typeof(Canvas));
                art.transform.SetParent(player.transform, false);
                art.layer = 5;
                var rect = (RectTransform)art.transform;
                rect.sizeDelta = new Vector2(256f, 256f);
                rect.localScale = Vector3.one * .01f;
                var canvas = art.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.sortingOrder = 5;
                var view = ExplorationAvatarBuilder.Build(rect, "Directional Adventurer", new Vector2(128f, 128f), 180f);
                view.AuthorMesh();

                var motorFields = new SerializedObject(motor);
                motorFields.FindProperty("_body").objectReferenceValue = body;
                motorFields.ApplyModifiedPropertiesWithoutUndo();
                var presentationFields = new SerializedObject(presentation);
                presentationFields.FindProperty("_body").objectReferenceValue = body;
                presentationFields.FindProperty("_view").objectReferenceValue = view;
                presentationFields.ApplyModifiedPropertiesWithoutUndo();
                player.SetActive(true);
                if (PrefabUtility.SaveAsPrefabAsset(player, PrefabPath) == null)
                    throw new InvalidOperationException("The platformer player prefab could not be saved.");
                Debug.Log("Authored " + PrefabPath);
            }
            finally
            {
                if (player != null) UnityEngine.Object.DestroyImmediate(player);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
