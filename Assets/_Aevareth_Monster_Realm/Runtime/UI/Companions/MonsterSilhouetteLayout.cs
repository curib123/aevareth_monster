using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits the visible artwork; the padded texture never determines its feet.</summary>
    public static class MonsterSilhouetteLayout
    {
        public static void Fit(Image image, Sprite sprite, Rect visible, Vector2 ground, Vector2 maximum) =>
            FitTinted(image,sprite,visible,ground,maximum,Color.white);

        public static void FitTinted(Image image, Sprite sprite, Rect visible, Vector2 ground, Vector2 maximum, Color tint)
        {
            image.sprite = sprite; image.enabled = sprite != null;
            if (image.GetComponent<Button>() == null) image.raycastTarget = false;
            if (sprite == null) return;
            if (visible.width <= 0 || visible.height <= 0) visible = new Rect(0,0,1,1);
            Vector2 pixels = sprite.rect.size;
            float scale = Mathf.Min(maximum.x / (pixels.x * visible.width), maximum.y / (pixels.y * visible.height));
            RectTransform rect = image.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(visible.center.x, visible.yMin);
            rect.anchoredPosition = ground; rect.sizeDelta = pixels * scale; rect.localScale = Vector3.one;
            image.type = Image.Type.Simple; image.preserveAspect = true; image.color = tint;
        }
    }
}
