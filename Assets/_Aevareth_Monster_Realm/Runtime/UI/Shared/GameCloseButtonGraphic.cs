using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>A font-independent close medallion shared by the game's modal controls.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class GameCloseButtonGraphic : MaskableGraphic
    {
        public static void Apply(Button button)
        {
            if (button.GetComponentInChildren<GameCloseButtonGraphic>(true) != null) return;
#if UNITY_EDITOR
            if(!Application.isPlaying){Author(button);return;}
#endif
            throw new System.InvalidOperationException("Close button requires its authored medallion: "+button.name);
        }
#if UNITY_EDITOR
        public static void Author(Button button)
        {
            if (button.GetComponentInChildren<GameCloseButtonGraphic>(true) != null) return;
            // Retain the original button, listeners and navigation when upgrading authored controls.
            foreach (Transform child in button.transform) child.gameObject.SetActive(false);
            var hit = button.GetComponent<Image>() ?? button.gameObject.AddComponent<Image>();
            hit.sprite = hit.overrideSprite = null; hit.color = Color.clear; hit.raycastTarget = true;
            var mark = CommerceUi.Rect("Game Close Medallion", button.transform).gameObject.AddComponent<GameCloseButtonGraphic>();
            mark.raycastTarget = false; button.targetGraphic = mark;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .92f, .72f);
            colors.pressedColor = new Color(.72f, .65f, .48f);
            colors.disabledColor = new Color(.65f, .65f, .65f, .45f);
            button.colors = colors;
        }

#endif
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            float radius = Mathf.Min(rect.width, rect.height) * .39f;
            Disc(mesh, rect.center + Vector2.down * 2f, radius + 1f, new Color(.02f, .06f, .06f, .3f));
            Disc(mesh, rect.center, radius, CommerceUi.Gold);
            Disc(mesh, rect.center, radius - 3f, CommerceUi.Ink);
            Ring(mesh, rect.center, radius - 8f, 1f, CommerceUi.Gold);
            float extent = radius * .36f;
            Stroke(mesh, rect.center + new Vector2(-extent, -extent), rect.center + new Vector2(extent, extent), 5f);
            Stroke(mesh, rect.center + new Vector2(-extent, extent), rect.center + new Vector2(extent, -extent), 5f);
        }
        private Color Tint(Color value) => value * color;
        private void Disc(VertexHelper mesh, Vector2 center, float radius, Color tint)
        {
            if (radius <= 0) return;
            int first = mesh.currentVertCount; mesh.AddVert(center, Tint(tint), Vector2.zero);
            const int segments = 64;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                mesh.AddVert(center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius, Tint(tint), Vector2.zero);
                if (i > 0) mesh.AddTriangle(first, first + i, first + i + 1);
            }
        }
        private void Ring(VertexHelper mesh, Vector2 center, float radius, float thickness, Color tint)
        {
            if (radius <= thickness) return;
            const int segments = 64; int first = mesh.currentVertCount;
            for (int i = 0; i <= segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                mesh.AddVert(center + direction * radius, Tint(tint), Vector2.zero);
                mesh.AddVert(center + direction * (radius - thickness), Tint(tint), Vector2.zero);
                if (i == 0) continue;
                int index = first + (i - 1) * 2;
                mesh.AddTriangle(index, index + 1, index + 2); mesh.AddTriangle(index + 1, index + 3, index + 2);
            }
        }
        private void Stroke(VertexHelper mesh, Vector2 start, Vector2 end, float width)
        {
            var delta = (end - start).normalized; var side = new Vector2(-delta.y, delta.x) * width * .5f;
            int index = mesh.currentVertCount; Color tint = Tint(new Color(.98f, .91f, .70f));
            mesh.AddVert(start - side, tint, Vector2.zero); mesh.AddVert(start + side, tint, Vector2.zero);
            mesh.AddVert(end + side, tint, Vector2.zero); mesh.AddVert(end - side, tint, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2); mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
