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
    /// <summary>Explicitly adds world-only character artwork to the existing Verdant course.</summary>
    public static class VerdantNpcAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Sheet = Root + "Art/UI/Adventure/V2/verdant-platformer-npcs.png";
        private const string TenderArt = Root + "Art/UI/Adventure/V2/verdant-lantern-tender.png";
        private const string Course = Root + "Prefabs/VerdantCourse.prefab";
        private const string Folder = Root + "Animations/PlatformerNpcs";

        [MenuItem("Tools/Aevareth/Author Verdant Platformer Characters")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            if (AssetDatabase.IsValidFolder(Folder)) throw new InvalidOperationException("NPC animations already exist; edit them in the Inspector.");
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var lira = course.transform.Find("Lira");
                if (lira == null || lira.GetComponent<SpriteRenderer>() == null || lira.GetComponent<Animator>() != null)
                    throw new InvalidOperationException("The original Lira presentation is missing or already animated.");
                var sprites = ImportSheet();
                var tender = ImportTender();
                AssetDatabase.CreateFolder(Root + "Animations", "PlatformerNpcs");
                float scale = lira.localScale.y;
                float centerY = lira.localPosition.y;
                float halfHeight = lira.GetComponent<SpriteRenderer>().sprite.bounds.extents.y * scale;
                var liraController = Controller("Lira", scale, centerY, halfHeight);
                var npcController = Controller("Character", 1f, 0f, 0f);
                AttachAnimator(lira.gameObject, liraController);
                AddLira(course.transform, lira, "Ranger Witness Lira", "Ranger Witness Story");
                AddLira(course.transform, lira, "First Road Lira", "First Road Witness Story");
                AddLira(course.transform, lira, "Willow Witness Lira", "Willow Witness Story");
                AddLira(course.transform, lira, "Hollow Witness Lira", "Hollow Witness Story");
                AddLira(course.transform, lira, "Lorekeeper Lira", "Lorekeeper Story");
                foreach (string section in new[] { "Ranger", "Willow", "Hollow" })
                {
                    AddNpc(course.transform, section + " Practical Keeper", section + " Trial A Story", sprites[0], npcController);
                    AddNpc(course.transform, section + " Neighbor Witness", section + " Trial B Story", sprites[1], npcController);
                    AddNpc(course.transform, section + " Shelter Tender A", section + " Trial A Camp Story", tender, npcController);
                    AddNpc(course.transform, section + " Shelter Tender B", section + " Trial B Camp Story", tender, npcController);
                }
                AddNpc(course.transform, "Shrine Sentinel", "Shrine Sentinel Story", sprites[2], npcController);
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null) throw new InvalidOperationException("Could not save the course.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        [MenuItem("Tools/Aevareth/Assign Verdant Shelter Tender Artwork")]
        public static void AssignTender()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            var tender = ImportTender();
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                foreach (string section in new[] { "Ranger", "Willow", "Hollow" })
                    foreach (string trial in new[] { "A", "B" })
                    {
                        var go = course.transform.Find(section + " Shelter Tender " + trial);
                        if (go == null || go.GetComponent<SpriteRenderer>() == null) throw new InvalidOperationException("Missing shelter tender.");
                        go.GetComponent<SpriteRenderer>().sprite = tender;
                    }
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null) throw new InvalidOperationException("Could not save the course.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static Sprite ImportTender()
        {
            var importer = AssetImporter.GetAtPath(TenderArt) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The shelter tender artwork is missing.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 690f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = new Vector2(.5f, 16f / 1295f);
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(TenderArt);
        }

        private static Sprite[] ImportSheet()
        {
            var importer = AssetImporter.GetAtPath(Sheet) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The NPC artwork is missing.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 400f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Compressed;
            var factory = new SpriteDataProviderFactories(); factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var labels = new[] { "PracticalKeeper", "NeighborWitness", "ShrineSentinel" };
            var rects = labels.Select((name, i) => new SpriteRect { name = name, spriteID = GUID.Generate(),
                rect = new Rect(i * 682, 0, 682, 769), alignment = SpriteAlignment.Custom, pivot = new Vector2(.5f, 0f) }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToArray());
            provider.Apply(); importer.SaveAndReimport();
            var imported = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
            return labels.Select(label => imported[label]).ToArray();
        }

        private static RuntimeAnimatorController Controller(string name, float scale, float y, float halfHeight)
        {
            var clip = new AnimationClip { name = name + " Idle", frameRate = 24 };
            var vertical = new AnimationCurve(new Keyframe(0f, scale), new Keyframe(1.3f, scale * 1.014f), new Keyframe(2.6f, scale));
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.y"), vertical);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale.x"),
                new AnimationCurve(new Keyframe(0f, scale), new Keyframe(1.3f, scale * .996f), new Keyframe(2.6f, scale)));
            if (halfHeight > 0f)
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition.y"),
                    new AnimationCurve(new Keyframe(0f, y), new Keyframe(1.3f, y + halfHeight * .014f), new Keyframe(2.6f, y)));
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, Folder + "/" + name + "Idle.anim");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + "/" + name + ".controller");
            controller.AddMotion(clip);
            return controller;
        }

        private static void AttachAnimator(GameObject go, RuntimeAnimatorController controller)
        {
            var animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
        }

        private static void AddLira(Transform course, Transform original, string name, string storyName)
        {
            var story = course.Find(storyName);
            if (story == null) throw new InvalidOperationException("Missing " + storyName);
            var copy = UnityEngine.Object.Instantiate(original.gameObject, course);
            copy.name = name;
            copy.transform.localPosition = new Vector3(story.localPosition.x + .4f, original.localPosition.y, 0f);
        }

        private static void AddNpc(Transform course, string name, string storyName, Sprite sprite, RuntimeAnimatorController controller)
        {
            var story = course.Find(storyName);
            if (story == null || story.GetComponent<PlatformerStoryPoint>() == null) throw new InvalidOperationException("Missing " + storyName);
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(course, false);
            go.transform.localPosition = new Vector3(story.localPosition.x + .4f, story.localPosition.y - 1f, 0f);
            var renderer = go.GetComponent<SpriteRenderer>(); renderer.sprite = sprite; renderer.sortingOrder = 4;
            AttachAnimator(go, controller);
        }
    }
}
