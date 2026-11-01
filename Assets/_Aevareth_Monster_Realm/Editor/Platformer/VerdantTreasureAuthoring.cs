using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Explicitly adds the existing Foxfire treasure to the saved Verdant course.</summary>
    public static class VerdantTreasureAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Course = Root + "Prefabs/VerdantCourse.prefab";
        private const string Sheet = Root + "Art/UI/Adventure/V2/verdant-platformer-chest.png";
        private const string Folder = Root + "Animations/PlatformerTreasure";

        [MenuItem("Tools/Aevareth/Story/Remove Legacy Platformer Notices")]
        public static void RemoveLegacyNotices()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var reward = course.transform.Find("Platformer HUD/Treasure Rewards");
                var feedback = course.transform.Find("Platformer HUD/Safe Controls/Feedback Notice");
                if (reward == null && feedback == null) return;
                if (reward == null || reward.Find("Reward Card/Continue") == null || feedback == null ||
                    course.transform.Find("Foxfire Chest")?.GetComponent<PlatformerTreasureChest>() == null)
                    throw new InvalidOperationException("The expected saved platformer notices are missing or were customized; preserve the course for review.");
                UnityEngine.Object.DestroyImmediate(reward.gameObject);
                UnityEngine.Object.DestroyImmediate(feedback.gameObject);
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null)
                    throw new InvalidOperationException("Could not save the course without the legacy notices.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
            AssetDatabase.DeleteAsset(Folder + "/RewardPanel.controller");
            AssetDatabase.DeleteAsset(Folder + "/RewardAppear.anim");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Story/Remove Legacy Reward Component")]
        public static void RemoveLegacyRewardComponent()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var course = AssetDatabase.LoadAssetAtPath<GameObject>(Course);
            if (course == null || course.transform.Find("Platformer HUD/Treasure Rewards") != null)
                throw new InvalidOperationException("Remove the saved legacy reward overlay first.");
            const string placeholderPath = Root + "Prefabs/TideglassPlaceholder.prefab";
            var placeholder = PrefabUtility.LoadPrefabContents(placeholderPath);
            try
            {
                if (placeholder.GetComponent<PlatformerAdventureView>() == null)
                    throw new InvalidOperationException("The placeholder course is missing its view.");
                if (PrefabUtility.SaveAsPrefabAsset(placeholder, placeholderPath) == null)
                    throw new InvalidOperationException("Could not remove the placeholder's old notice bindings.");
            }
            finally { PrefabUtility.UnloadPrefabContents(placeholder); }
            string path = Root + "Runtime/UI/Platformer/PlatformerRewardPanel.cs";
            if (AssetDatabase.AssetPathToGUID(path).Length != 0 && !AssetDatabase.DeleteAsset(path))
                throw new InvalidOperationException("Could not remove the legacy reward component.");
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Author Verdant Foxfire Chest")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            if (AssetDatabase.IsValidFolder(Folder)) throw new InvalidOperationException("Treasure animations already exist; edit them in the Inspector.");
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                if (course.transform.Find("Foxfire Chest") != null) throw new InvalidOperationException("The chest already exists.");
                var view = course.GetComponent<PlatformerAdventureView>();
                var motor = course.GetComponentInChildren<PlatformerMotor>(true);
                var respawn = course.GetComponent<PlatformerRespawn>();
                var groundCollider = course.transform.Find("Platform 1").GetComponent<BoxCollider2D>();
                var hud = course.transform.Find("Platformer HUD");
                if (view == null || motor == null || respawn == null || hud == null) throw new InvalidOperationException("The saved course is incomplete.");
                float ground = groundCollider.transform.TransformPoint(groundCollider.offset + Vector2.up * groundCollider.size.y * .5f).y;
                var sprites = ImportSprites();
                AssetDatabase.CreateFolder(Root + "Animations", "PlatformerTreasure");
                var chestController = CreateChestController(sprites);
                var checkpoint = new GameObject("Foxfire Chest Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);
                checkpoint.localPosition = new Vector3(82.05f, ground + .03f, 0f);
                var go = new GameObject("Foxfire Chest", typeof(BoxCollider2D), typeof(PlatformerStoryPoint), typeof(PlatformerTreasureChest));
                go.transform.SetParent(course.transform, false);
                go.transform.localPosition = new Vector3(83.5f, ground, 0f);
                var collider = go.GetComponent<BoxCollider2D>();
                collider.isTrigger = true; collider.offset = new Vector2(0f, .7f); collider.size = new Vector2(1.3f, 1.4f);
                var artwork = new GameObject("Chest Artwork", typeof(SpriteRenderer), typeof(Animator));
                artwork.transform.SetParent(go.transform, false);
                var renderer = artwork.GetComponent<SpriteRenderer>(); renderer.sprite = sprites[0]; renderer.sortingOrder = 4;
                var animator = artwork.GetComponent<Animator>(); animator.runtimeAnimatorController = chestController;
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var chest = go.GetComponent<PlatformerTreasureChest>();
                var chestFields = new SerializedObject(chest);
                chestFields.FindProperty("_animator").objectReferenceValue = animator;
                chestFields.ApplyModifiedPropertiesWithoutUndo();
                var point = go.GetComponent<PlatformerStoryPoint>();
                var pointFields = new SerializedObject(point);
                pointFields.FindProperty("_player").objectReferenceValue = motor.GetComponent<Rigidbody2D>();
                pointFields.FindProperty("_respawn").objectReferenceValue = respawn;
                pointFields.FindProperty("_checkpoint").objectReferenceValue = checkpoint;
                pointFields.FindProperty("_worldId").stringValue = "verdant-reach";
                pointFields.FindProperty("_locationId").stringValue = "treasure-hollow";
                pointFields.FindProperty("_chest").objectReferenceValue = chest;
                pointFields.ApplyModifiedPropertiesWithoutUndo();
                var viewFields = new SerializedObject(view);
                var points = viewFields.FindProperty("_storyPoints");
                int index = 0;
                while (index < points.arraySize && ((PlatformerStoryPoint)points.GetArrayElementAtIndex(index).objectReferenceValue).transform.localPosition.x < go.transform.localPosition.x) index++;
                points.InsertArrayElementAtIndex(index);
                points.GetArrayElementAtIndex(index).objectReferenceValue = point;
                viewFields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null) throw new InvalidOperationException("Could not save the course.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static Sprite[] ImportSprites()
        {
            var importer = AssetImporter.GetAtPath(Sheet) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The chest artwork is missing.");
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 550f; importer.alphaIsTransparency = true; importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 4096; importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer); provider.InitSpriteEditorDataProvider();
            var names = new[] { "ChestClosed", "ChestOpening", "ChestOpen" };
            var centers = new[] { 359f, 369f, 393f };
            var rects = names.Select((name, i) => new SpriteRect { name = name, spriteID = GUID.Generate(),
                rect = new Rect(i * 724, 0, 724, 724), alignment = SpriteAlignment.Custom,
                pivot = new Vector2(centers[i] / 724f, 49f / 724f) }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToArray());
            provider.Apply(); importer.SaveAndReimport();
            var imported = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
            return names.Select(n => imported[n]).ToArray();
        }

        private static RuntimeAnimatorController CreateChestController(Sprite[] sprites)
        {
            var idle = SpriteClip("Idle", true, new[] { sprites[0], sprites[0] }, new[] { 0f, 2.2f });
            AnimationUtility.SetEditorCurve(idle, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y"),
                new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1.1f, 1.018f), new Keyframe(2.2f, 1f)));
            var opening = SpriteClip("Opening", false, new[] { sprites[0], sprites[1], sprites[2], sprites[2] }, new[] { 0f, .12f, .27f, .45f });
            var opened = SpriteClip("Opened", true, new[] { sprites[2], sprites[2] }, new[] { 0f, .5f });
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + "/Chest.controller");
            controller.AddParameter("Open", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var idleState = machine.AddState("Idle"); idleState.motion = idle; machine.defaultState = idleState;
            var openingState = machine.AddState("Opening"); openingState.motion = opening;
            var openState = machine.AddState("Opened"); openState.motion = opened;
            var start = idleState.AddTransition(openingState); start.hasExitTime = false; start.duration = 0f;
            start.AddCondition(AnimatorConditionMode.If, 0f, "Open");
            var finish = openingState.AddTransition(openState); finish.hasExitTime = true; finish.exitTime = 1f; finish.duration = 0f;
            return controller;
        }

        private static AnimationClip SpriteClip(string name, bool loop, Sprite[] sprites, float[] times)
        {
            var clip = new AnimationClip { name = name, frameRate = 24f };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"),
                sprites.Select((sprite, i) => new ObjectReferenceKeyframe { time = times[i], value = sprite }).ToArray());
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, Folder + "/" + name + ".anim");
            return clip;
        }

    }
}
