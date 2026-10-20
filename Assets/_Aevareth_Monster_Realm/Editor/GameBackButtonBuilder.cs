using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    internal static class GameBackButtonBuilder
    {
        internal static Button Build(RectTransform parent, string name, Vector2 position)
        {
            Sprite art = ImportSprite(AdventureUiBuilder.Root + "/Art/UI/Adventure/V2/back-medallion.png");
            Image face = CreateImage(name, parent, art);
            AdventureUiBuilder.Place(face.rectTransform, position.x, position.y, 112f, 112f);
            face.preserveAspect = true;
            face.raycastTarget = true;
            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.95f, 0.76f);
            colors.pressedColor = new Color(0.66f, 0.91f, 1f);
            button.colors = colors;
            return button;
        }
    }
}
