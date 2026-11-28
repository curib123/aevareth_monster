using Aevareth.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// The Victory card's authoring primitives, shared by the Shop, Inventory, Rewards and Draw screens: title rule, text
    /// roles, icon-and-number rows, ink commit actions, secondary outlines and press feedback. Runtime colors live in
    /// <see cref="CommerceUi"/>; everything authored here stays editable in the Inspector afterwards.
    /// </summary>
    public static partial class CommerceShellBuilder
    {
        internal static Color Fade(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        /// <summary>Two gold hairlines meeting at a small diamond, centered under a title.</summary>
        internal static void TitleRule(Transform parent, string name, float y, Color gold)
        {
            BattleHudArtworkAuthoring.ResultRule(name + " Left", parent, .20f, y, .478f, gold, 2f);
            BattleHudArtworkAuthoring.ResultRule(name + " Right", parent, .522f, y, .80f, gold, 2f);
            var diamond = BattleHudArtworkAuthoring.ResultRule(name + " Diamond", parent, .5f, y, .5f, gold, 14f);
            diamond.sizeDelta = new Vector2(14f, 14f);
            diamond.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        /// <summary>Body copy: the body face at a regular weight.</summary>
        internal static void Body(Text text, CommerceUiTheme theme, int size, Color color)
        {
            BattleHudArtworkAuthoring.ResultText(text, theme.Body, size, TextAnchor.MiddleCenter);
            text.fontStyle = FontStyle.Normal;
            text.color = color;
        }

        /// <summary>A heading-face number inside a layout row: natural width, no best-fit shrinking.</summary>
        internal static void Number(Text text, CommerceUiTheme theme, int size)
        {
            BattleHudArtworkAuthoring.ResultText(text, theme.Heading, size, TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }

        /// <summary>An icon-and-number row that keeps its children at their natural sizes.</summary>
        internal static RectTransform Row(string name, Transform parent, float left, float bottom, float right, float top, TextAnchor alignment)
        {
            var row = CommerceUi.Rect(name, parent, left, bottom, right, top);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = alignment; layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            return row;
        }

        internal static Image SizedArt(string name, Transform row, Sprite sprite, float size)
        {
            var art = CommerceUi.Art(name, row, sprite, 0f, 0f, 1f, 1f);
            var element = art.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = element.preferredHeight = size;
            return art;
        }

        /// <summary>The ink commit face (Buy, Claim, Open, Draw) with the Victory gold hairline and press feedback.</summary>
        internal static void CommitSurface(Button button)
        {
            button.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            var face = button.image;
            face.sprite = null; face.type = Image.Type.Simple; face.color = Color.white; face.preserveAspect = false;
            button.targetGraphic = face; button.transition = Selectable.Transition.ColorTint; button.spriteState = default;
            button.colors = CommerceUi.CommitColors();
            BattleHudArtworkAuthoring.ResultOutline(button.transform, CommerceUi.Gold);
            Feedback(button);
        }

        /// <summary>A commit action whose single label fills the button.</summary>
        internal static void Commit(Button button, CommerceUiTheme theme, int size)
        {
            CommitSurface(button);
            var label = button.GetComponentInChildren<Text>(true);
            CommerceUi.Region(label.rectTransform, .04f, .06f, .96f, .94f);
            BattleHudArtworkAuthoring.ResultText(label, theme.Heading, size, TextAnchor.MiddleCenter);
            label.color = CommerceUi.Paper;
        }

        /// <summary>Press scale feedback. A null cue leaves the sound to the owning presenter's semantic cue.</summary>
        internal static void Feedback(Button button, string cue = null)
        {
            var feedback = button.GetComponent<AevarethButtonFeedback>();
            if (feedback == null) feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
            feedback.Configure(AevarethUiRuntime.ResolveTheme(), null, cue);
        }

        /// <summary>A card that fades and settles each time it is shown; returns false when it already had one.</summary>
        internal static bool Entrance(GameObject card, float startScale = .96f)
        {
            if (card.GetComponent<AevarethCardEntrance>() != null) return false;
            var entrance = card.AddComponent<AevarethCardEntrance>();
            var fields = new UnityEditor.SerializedObject(entrance);
            fields.FindProperty("_startScale").floatValue = startScale;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
