using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits the visible artwork; the padded texture never determines its feet.</summary>
    public static class MonsterSilhouetteLayout
    {
        public static void Fit(Image image, Sprite sprite, Rect visible, Vector2 ground, Vector2 maximum,
            MonsterSizeContext context = MonsterSizeContext.Interface) =>
            FitTinted(image,sprite,visible,ground,maximum,Color.white,context);

        public static void FitTinted(Image image, Sprite sprite, Rect visible, Vector2 ground, Vector2 maximum, Color tint,
            MonsterSizeContext context = MonsterSizeContext.Interface)
        {
            if (image == null) return;
            image.sprite = sprite; image.enabled = sprite != null;
            if (image.GetComponent<Button>() == null) image.raycastTarget = false;
            if (sprite == null) return;
            if (visible.width <= 0 || visible.height <= 0) visible = new Rect(0,0,1,1);
            var sizing = MonsterStageSizing.Load();
            if (sizing != null) visible = sizing.VisibleBounds(sprite, visible);
            Vector2 pixels = sprite.rect.size;
            Vector2 size = sizing != null ? sizing.FitSpriteSize(sprite, visible, maximum, context) :
                pixels * Mathf.Min(maximum.x / (pixels.x * visible.width), maximum.y / (pixels.y * visible.height));
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = sizing != null ? sizing.GroundContact(sprite, visible) : new Vector2(visible.center.x, visible.yMin);
            rect.anchoredPosition = ground; rect.sizeDelta = size; rect.localScale = Vector3.one;
            image.type = Image.Type.Simple; image.preserveAspect = true; image.color = tint;
        }

        /// <summary>
        /// Full Home and Monster View portraits get extra visible size for smaller
        /// evolution stages. They still use the same authored family bounds and
        /// ground pivot as Battle World. Compact cards keep the standard fit.
        /// </summary>
        public static void FitHero(Image image, Sprite sprite, Rect visible, Vector2 ground, Vector2 maximum,
            MonsterSizeContext context) =>
            FitHeroTinted(image, sprite, visible, ground, maximum, Color.white, context);

        /// <summary>
        /// Readable, stage-aware art fitting for World Selection and Codex portraits.
        /// Preserves black undiscovered silhouettes and authored feet/pivots.
        /// The maximum remains the containing card's reserved art region.
        /// </summary>
        public static void FitHeroTinted(Image image, Sprite sprite, Rect visible, Vector2 ground,
            Vector2 maximum, Color tint, MonsterSizeContext context)
        {
            FitTinted(image, sprite, visible, ground, maximum, tint, context);
            if (image == null || sprite == null) return;
            var sizing = MonsterStageSizing.Load();
            if (sizing == null) return;
            image.rectTransform.sizeDelta = sizing.FitHeroSpriteSize(sprite, visible, maximum, context);
        }

        /// <summary>
        /// Large readable early evolution forms inside an editor-authored card well.
        /// This preserves its original anchoring, visible feet and input hitboxes.
        /// Unlike scaling the card root, the monster never overlaps its HP or badges.
        /// </summary>
        public static void FitHeroInRect(Image image, Sprite sprite, Rect visible, Rect slot,
            MonsterSizeContext context = MonsterSizeContext.Card)
        {
            if (image == null || sprite == null || slot.width <= 0f || slot.height <= 0f) return;
            var sizing = MonsterStageSizing.Load();
            if (sizing == null || !sizing.TryGetForm(sprite, out _))
            {
                FitInRect(image, sprite, visible, slot, context);
                return;
            }
            visible = sizing.VisibleBounds(sprite, visible);
            Vector2 size = sizing.FitHeroSpriteSize(sprite, visible, slot.size, context);
            Vector2 contact = sizing.GroundContact(sprite, visible);
            var parent = image.rectTransform.parent as RectTransform;
            Vector2 ground = new Vector2(
                slot.center.x + size.x * (contact.x - visible.center.x),
                slot.yMin + size.y * (contact.y - visible.yMin));
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = contact;
            rect.anchoredPosition = ground - (parent != null ? parent.rect.min : Vector2.zero);
            rect.sizeDelta = size;
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
        }

        /// <summary>Fits within a saved parent-local slot without changing tint, input or animation scale.</summary>
        public static void FitInRect(Image image, Sprite sprite, Rect visible, Rect slot,
            MonsterSizeContext context = MonsterSizeContext.Interface)
        {
            if (image == null || sprite == null || slot.width <= 0 || slot.height <= 0) return;
            var sizing = MonsterStageSizing.Load();
            if (sizing == null || !sizing.TryGetForm(sprite, out _)) return;
            visible = sizing.VisibleBounds(sprite, visible);
            Vector2 size = sizing.FitSpriteSize(sprite, visible, slot.size, context);
            Vector2 contact = sizing.GroundContact(sprite, visible);
            var parent = image.rectTransform.parent as RectTransform;
            Vector2 ground = new Vector2(slot.center.x + size.x * (contact.x - visible.center.x),
                slot.yMin + size.y * (contact.y - visible.yMin));
            var rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = contact; rect.sizeDelta = size;
            rect.anchoredPosition = ground - (parent != null ? parent.rect.min : Vector2.zero);
            image.sprite = sprite; image.type = Image.Type.Simple; image.preserveAspect = true;
        }
    }
}
