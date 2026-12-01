using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Authors the swipe guide beside the Wayfarer arrow, from the same artwork and colours.</summary>
    public static class TutorialSwipeAuthoring
    {
        public const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/Tutorial/TutorialSwipeGesture.prefab";
        private const string CirclePath = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/States/state_node.png";
        private const int SortingOrder = 31000;   // the Wayfarer arrow's layer: above Home panels, below the story dialogue
        private static readonly Color Outline = new Color(.28f, .19f, .06f), Gold = new Color(.94f, .72f, .22f), Cream = new Color(.94f, .88f, .66f);

        /// <summary>The saved swipe guide, built once from the arrow's artwork. An existing prefab is left alone so Inspector tuning stays.</summary>
        public static GameObject AuthorPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null && existing.GetComponent<TutorialSwipePresenter>() != null) return existing;
            var glow = Load(HomeTutorialAuthoring.GlowSpritePath);
            var arrow = Load(HomeTutorialAuthoring.ArrowSpritePath);
            var circle = Load(CirclePath);

            // A root canvas cannot override sorting, so build under a temporary parent canvas; the prefab keeps its own nested override.
            var scaffold = new GameObject("Scaffold", typeof(RectTransform), typeof(Canvas));
            var root = new GameObject("Tutorial Swipe Gesture", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(TutorialSwipePresenter));
            try
            {
                root.transform.SetParent(scaffold.transform, false);
                root.layer = 5;
                var rootRect = (RectTransform)root.transform;
                CommerceUi.Region(rootRect, 0f, 0f, 1f, 1f);
                var canvas = root.GetComponent<Canvas>();
                canvas.overrideSorting = true; canvas.sortingOrder = SortingOrder;
                var group = root.GetComponent<CanvasGroup>();
                group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

                // Back to front: the comet trail, the fingertip, then the direction arrow. The trail is the glow stretched along the
                // swipe with only its far half drawn, so it is brightest at the fingertip and fades behind it; a thinner, paler
                // layer on top gives it a bright core.
                var trail = Part("Trail", rootRect, new Vector2(150f, 150f), out var trailGroup);
                HalfGlow(Paint(trail, glow, new Color(1f, .76f, .3f, 1f)));
                var core = CommerceUi.Rect("Core", trail);
                core.anchorMin = new Vector2(0f, .5f); core.anchorMax = new Vector2(1f, .5f);
                core.sizeDelta = new Vector2(0f, 60f); core.anchoredPosition = Vector2.zero;
                HalfGlow(Paint(core, glow, new Color(1f, .94f, .7f, 1f)));
                var touch = Part("Touch", rootRect, Vector2.zero, out var touchGroup);
                Disc("Halo", touch, glow, 210f, Color.white, Vector2.zero);
                Disc("Rim", touch, circle, 100f, Outline, Vector2.zero);
                Disc("Pad", touch, circle, 80f, Gold, Vector2.zero);
                Disc("Shine", touch, circle, 28f, new Color(Cream.r, Cream.g, Cream.b, .8f), new Vector2(-13f, 15f));
                var head = Part("Head", rootRect, new Vector2(150f, 188f), out var headGroup);
                head.pivot = new Vector2(.5f, 0f);   // the arrow's tip: it points down, and turns about this point
                var art = CommerceUi.Rect("Arrow", head);
                Paint(art, arrow, Color.white).preserveAspect = true;

                var fields = new SerializedObject(root.GetComponent<TutorialSwipePresenter>());
                fields.FindProperty("_root").objectReferenceValue = rootRect;
                fields.FindProperty("_group").objectReferenceValue = group;
                fields.FindProperty("_trail").objectReferenceValue = trailGroup;
                fields.FindProperty("_touch").objectReferenceValue = touchGroup;
                fields.FindProperty("_head").objectReferenceValue = headGroup;
                fields.ApplyModifiedPropertiesWithoutUndo();
                var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (saved == null) throw new InvalidOperationException("The tutorial swipe prefab could not be saved.");
                return saved;
            }
            finally { UnityEngine.Object.DestroyImmediate(scaffold); }
        }

        private static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path) ??
            throw new InvalidOperationException("Tutorial swipe artwork is missing: " + path);

        private static RectTransform Part(string name, Transform parent, Vector2 size, out CanvasGroup group)
        {
            var rect = CommerceUi.Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
            group = rect.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false; group.interactable = false;
            return rect;
        }

        private static void Disc(string name, RectTransform parent, Sprite sprite, float size, Color color, Vector2 offset)
        {
            var rect = CommerceUi.Rect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = offset;
            Paint(rect, sprite, color);
        }

        // Only the left half of the stretched glow is drawn; the presenter centres the rect on the fingertip and turns it along the swipe.
        private static void HalfGlow(Image image)
        {
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = .5f;
        }

        private static Image Paint(RectTransform rect, Sprite sprite, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return image;
        }
    }
}
