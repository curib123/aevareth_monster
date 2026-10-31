using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicitly adds the existing Foxfire treasure to the saved Verdant course.</summary>
    public static class VerdantTreasureAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Course = Root + "Prefabs/VerdantCourse.prefab";
        private const string Sheet = Root + "Art/UI/Adventure/V2/verdant-platformer-chest.png";
        private const string Folder = Root + "Animations/PlatformerTreasure";

        [MenuItem("Tools/Aevareth/Story/Author Treasure Reward Slots")]
        public static void AuthorRewardSlots()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog = CommerceCatalog.Load();
            var coin = Required<Sprite>("Art/UI/Generated/Icons/Items/item_currency.png");
            var vital = catalog != null ? catalog.FindItem(ItemIds.VitalDraught)?.Icon : null;
            var greater = catalog != null ? catalog.FindItem(ItemIds.GreaterVitalDraught)?.Icon : null;
            if (vital == null || greater == null)
                throw new InvalidOperationException("The existing inventory sprites and coin art are required.");
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var panel = course.GetComponentInChildren<PlatformerRewardPanel>(true);
                var card = panel != null ? panel.transform.Find("Reward Card") : null;
                if (card == null || card.Find("Reward Slots") != null)
                    throw new InvalidOperationException("The existing unmodified reward card is required.");
                var title = card.Find("Title") as RectTransform;
                var chest = card.Find("Opened Chest") as RectTransform;
                var legacy = card.Find("Rewards") as RectTransform;
                var button = card.Find("Continue") as RectTransform;
                if (title == null || chest == null || legacy == null || button == null)
                    throw new InvalidOperationException("The existing reward card references are incomplete.");
                Stretch(title, new Vector2(.08f, .85f), new Vector2(.92f, .97f));
                Stretch(chest, new Vector2(.34f, .59f), new Vector2(.66f, .84f));
                Stretch(legacy, new Vector2(.08f, .23f), new Vector2(.92f, .56f));
                Stretch(button, new Vector2(.22f, .06f), new Vector2(.78f, .19f));
                var slots = new GameObject("Reward Slots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                slots.layer = 5; slots.transform.SetParent(card, false);
                Stretch((RectTransform)slots.transform, new Vector2(.06f, .22f), new Vector2(.94f, .58f));
                var layout = slots.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = 14f; layout.childControlWidth = true; layout.childControlHeight = true;
                layout.childForceExpandWidth = true; layout.childForceExpandHeight = true;
                var fields = new SerializedObject(panel);
                AuthorRewardSlot(slots.transform, fields.FindProperty("_coins"), "Coins", coin, "Coins");
                AuthorRewardSlot(slots.transform, fields.FindProperty("_vitalDraught"), "Vital Draught", vital, "Vital Draught");
                AuthorRewardSlot(slots.transform, fields.FindProperty("_greaterVitalDraught"), "Greater Vital Draught", greater, "Greater Vital\nDraught");
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null)
                    throw new InvalidOperationException("Could not save the existing course reward card.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static void AuthorRewardSlot(Transform parent, SerializedProperty property, string name, Sprite icon, string label)
        {
            var slot = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            slot.layer = 5; slot.transform.SetParent(parent, false);
            var background = slot.GetComponent<Image>();
            background.sprite = Required<Sprite>("Art/UI/Generated/Panels/modal.png");
            background.type = Image.Type.Sliced; background.raycastTarget = false;
            var artwork = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            artwork.layer = 5; artwork.transform.SetParent(slot.transform, false);
            Stretch((RectTransform)artwork.transform, new Vector2(.14f, .43f), new Vector2(.86f, .92f));
            var image = artwork.GetComponent<Image>(); image.sprite = icon; image.preserveAspect = true; image.raycastTarget = false;
            var amount = TextElement("Amount", slot.transform, new Vector2(.04f, .23f), new Vector2(.96f, .44f), 38, new Color(.98f, .88f, .66f));
            var nameText = TextElement("Label", slot.transform, new Vector2(.03f, .02f), new Vector2(.97f, .24f), 27, new Color(.96f, .94f, .86f));
            nameText.text = label;
            property.FindPropertyRelative("Root").objectReferenceValue = slot;
            property.FindPropertyRelative("Amount").objectReferenceValue = amount;
        }

        public static void ImproveRewardContrast()
        {
            var course = PrefabUtility.LoadPrefabContents(Course);
            try
            {
                var card = course.transform.Find("Platformer HUD/Treasure Rewards/Reward Card");
                if (card == null) throw new InvalidOperationException("The reward card is missing.");
                card.Find("Title").GetComponent<Text>().color = new Color(.98f, .88f, .66f);
                card.Find("Rewards").GetComponent<Text>().color = new Color(.96f, .94f, .86f);
                if (PrefabUtility.SaveAsPrefabAsset(course, Course) == null) throw new InvalidOperationException("Could not save the course.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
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
                var panel = CreateRewardPanel(hud, sprites[2]);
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
                chestFields.FindProperty("_rewardPanel").objectReferenceValue = panel;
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
                viewFields.FindProperty("_rewardPanel").objectReferenceValue = panel;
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

        private static PlatformerRewardPanel CreateRewardPanel(Transform parent, Sprite chest)
        {
            var overlay = new GameObject("Treasure Rewards", typeof(RectTransform), typeof(Image), typeof(AevarethSafeArea), typeof(PlatformerRewardPanel));
            overlay.layer = 5; overlay.transform.SetParent(parent, false);
            Stretch((RectTransform)overlay.transform, Vector2.zero, Vector2.one);
            overlay.GetComponent<Image>().color = new Color(.05f, .12f, .10f, .72f);
            var card = new GameObject("Reward Card", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Animator));
            card.layer = 5; card.transform.SetParent(overlay.transform, false);
            var rect = (RectTransform)card.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = new Vector2(850f, 850f);
            var background = card.GetComponent<Image>();
            background.sprite = Required<Sprite>("Art/UI/Generated/Panels/modal.png"); background.type = Image.Type.Sliced;
            var title = TextElement("Title", card.transform, new Vector2(.08f, .80f), new Vector2(.92f, .94f), 48, new Color(.98f, .88f, .66f));
            var art = new GameObject("Opened Chest", typeof(RectTransform), typeof(Image)); art.layer = 5; art.transform.SetParent(card.transform, false);
            Stretch((RectTransform)art.transform, new Vector2(.34f, .54f), new Vector2(.66f, .80f));
            var artImage = art.GetComponent<Image>(); artImage.sprite = chest; artImage.preserveAspect = true; artImage.raycastTarget = false;
            var rewards = TextElement("Rewards", card.transform, new Vector2(.08f, .25f), new Vector2(.92f, .55f), 38, new Color(.96f, .94f, .86f));
            var buttonObject = new GameObject("Continue", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.layer = 5; buttonObject.transform.SetParent(card.transform, false);
            Stretch((RectTransform)buttonObject.transform, new Vector2(.22f, .07f), new Vector2(.78f, .21f));
            var buttonImage = buttonObject.GetComponent<Image>(); buttonImage.sprite = Required<Sprite>("Art/UI/Generated/Buttons/button_primary.png"); buttonImage.type = Image.Type.Sliced;
            var button = buttonObject.GetComponent<Button>(); button.targetGraphic = buttonImage;
            var buttonText = TextElement("Label", buttonObject.transform, Vector2.zero, Vector2.one, 37, Color.white); buttonText.text = "Continue";
            var animation = new AnimationClip { name = "Appear", frameRate = 24f };
            AnimationUtility.SetEditorCurve(animation, EditorCurveBinding.FloatCurve("", typeof(CanvasGroup), "m_Alpha"),
                new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(.28f, 0f), new Keyframe(.48f, 1f), new Keyframe(.62f, 1f)));
            foreach (string axis in new[] { "x", "y" })
                AnimationUtility.SetEditorCurve(animation, EditorCurveBinding.FloatCurve("", typeof(RectTransform), "m_LocalScale." + axis),
                    new AnimationCurve(new Keyframe(0f, .75f), new Keyframe(.28f, .75f), new Keyframe(.48f, 1.06f), new Keyframe(.62f, 1f)));
            AssetDatabase.CreateAsset(animation, Folder + "/RewardAppear.anim");
            var controller = AnimatorController.CreateAnimatorControllerAtPath(Folder + "/RewardPanel.controller"); controller.AddMotion(animation).name = "RewardAppear";
            var animator = card.GetComponent<Animator>(); animator.runtimeAnimatorController = controller; animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            var panel = overlay.GetComponent<PlatformerRewardPanel>(); var fields = new SerializedObject(panel);
            fields.FindProperty("_title").objectReferenceValue = title; fields.FindProperty("_rewards").objectReferenceValue = rewards;
            fields.FindProperty("_continue").objectReferenceValue = button; fields.FindProperty("_cardAnimator").objectReferenceValue = animator;
            fields.ApplyModifiedPropertiesWithoutUndo(); overlay.SetActive(false);
            return panel;
        }

        private static Text TextElement(string name, Transform parent, Vector2 min, Vector2 max, int size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.layer = 5; go.transform.SetParent(parent, false);
            Stretch((RectTransform)go.transform, min, max);
            var text = go.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.resizeTextForBestFit = true; text.resizeTextMinSize = size - 10; text.resizeTextMaxSize = size;
            text.alignment = TextAnchor.MiddleCenter; text.color = color; text.raycastTarget = false;
            return text;
        }

        private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
        { rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static T Required<T>(string path) where T : UnityEngine.Object =>
            AssetDatabase.LoadAssetAtPath<T>(Root + path) ?? throw new InvalidOperationException("Missing " + path);
    }
}
