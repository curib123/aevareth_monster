using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>The reference battle skin, applied after shared UI styling without owning game state.</summary>
    public static class BattleHudStyle
    {
        private const string ResourceRoot = "Aevareth/BattleHud/";
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static Font _serif;
        private static readonly string[] Hidden =
        {
            "Enemy Status Panel", "Player Status Panel", "Battle Control Shade", "Battle Atmosphere",
            "BattleLocation", "EncounterType", "BattleSoundButton", "BattleMotionButton",
            "EnemyBattleStatus", "PlayerBattleStatus", "Battle Message Panel", "BattleMessage",
            "BattleSkillTitle", "BattleSkillEnergy", "BattleSkillHint"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Sprites.Clear(); _serif = null; }

        public static Sprite Sprite(string id)
        {
            if (!Sprites.TryGetValue(id, out Sprite value))
            {
                value = Resources.Load<Sprite>(ResourceRoot + id);
                Sprites[id] = value;
            }
            return value;
        }

        public static Sprite SkillArtwork(string skillId) => Sprite("Skills/" + skillId);

        public static void Apply(Transform root)
        {
            if (root == null) return;
            BattleScreen screen = root.GetComponentInChildren<BattleScreen>(true);
            if (screen == null) return;
            Transform content = screen.transform.Find("Portrait Content");
            if (content == null) return;
            foreach (string name in Hidden)
            {
                Transform node = content.Find(name) ?? content.Find("Battle Arena/" + name) ??
                    content.Find("Battle Skill Panel/" + name);
                if (node != null) node.gameObject.SetActive(false);
            }
            Image panel = content.Find("Battle Skill Panel")?.GetComponent<Image>();
            if (panel != null) { panel.sprite = null; panel.color = Color.clear; panel.raycastTarget = false; panel.enabled = false; }
            // Both paintings retain their source colors. The outer fill also covers cutouts and wide hosts.
            foreach (Image image in screen.GetComponentsInChildren<Image>(true))
                if (image.name == "Battle Environment" || image.name == "Battle Stage Environment")
                { image.color = Color.white; image.raycastTarget = false; }
            foreach (string prefix in new[] { "Enemy", "Player" })
            {
                HpTrack(content.Find(prefix + " HP Track"));
                Label(content.Find(prefix + "Name")?.GetComponent<Text>(), 36, true);
                Label(content.Find(prefix + "Hp")?.GetComponent<Text>(), 31);
            }
            ApplyAction(content.Find("BattleCaptureButton")?.GetComponent<Button>(), "capture");
            ApplyAction(content.Find("BattleRetreatButton")?.GetComponent<Button>(), "retreat");
            foreach (BattleSkillCardView card in content.GetComponentsInChildren<BattleSkillCardView>(true))
            {
                foreach (string hidden in new[] { "SkillMetadata", "SkillEffect", "SkillAffinity", "Element Accent" })
                {
                    Transform node = card.transform.Find(hidden);
                    if (node != null) node.gameObject.SetActive(false);
                }
                foreach (Text text in card.GetComponentsInChildren<Text>(true))
                    if (text.name.StartsWith("BattleMoveLabel")) Label(text, 28);
                    else if (text.name == "SkillCost") Label(text, 26);
                    else if (text.name == "SkillAvailability") Label(text, 23, true);
                Button button = card.GetComponent<Button>();
                if (button != null) ApplyCard(button, null);
            }
            screen.GetComponent<GildedBattleView>()?.Apply();
        }

        public static void ApplyCard(Button button, BattleSkill skill)
        {
            if (button == null) return;
            string frame = skill == null ? null : skill.Behavior == SkillBehavior.Cleanse ? "cleanse" :
                skill.Kind == SkillKind.Buff ? "focus" : skill.Element == MapElement.Grass ? "land" : skill.Element.ToString().ToLowerInvariant();
            // A repeated shared-theme pass preserves the presenter's current element/role frame.
            Image face = button.GetComponent<Image>();
            Sprite sprite = frame != null ? Sprite("card_" + frame) : face != null ? face.sprite : null;
            if (sprite == null || !sprite.name.StartsWith("card_")) sprite = Sprite("card_land");
            ButtonFace(button, sprite);
            foreach (Image image in button.GetComponentsInChildren<Image>(true))
                if (image != face && image.name != "Skill Rune") image.enabled = false;
        }

        private static void ApplyAction(Button button, string action)
        {
            if (button == null) return;
            ButtonFace(button, Sprite("button_" + action));
            foreach (Image image in button.GetComponentsInChildren<Image>(true))
                if (image.transform != button.transform && image.name != "Reference Action Icon") image.enabled = false;
            Transform existing = button.transform.Find("Reference Action Icon");
            Image icon;
            if (existing != null) icon = existing.GetComponent<Image>();
            else
            {
                var go = new GameObject("Reference Action Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(button.transform, false);
                icon = go.GetComponent<Image>();
            }
            if (icon != null)
            {
                icon.sprite = Sprite("icon_" + action); icon.color = Color.white; icon.preserveAspect = true; icon.raycastTarget = false;
                RectTransform rect = icon.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.145f, .5f); rect.pivot = Vector2.one * .5f;
                rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(58, 58);
            }
            Text label = button.GetComponentInChildren<Text>(true);
            Label(label, 38, true);
            if (label != null)
            {
                label.rectTransform.anchorMin = new Vector2(.24f, .12f);
                label.rectTransform.anchorMax = new Vector2(.96f, .88f);
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            }
        }

        private static void ButtonFace(Button button, Sprite sprite)
        {
            Image face = button.GetComponent<Image>();
            if (face == null || sprite == null) return;
            face.enabled = true; face.sprite = sprite; face.overrideSprite = null;
            face.type = Image.Type.Sliced; face.pixelsPerUnitMultiplier = 1f;
            face.color = Color.white; face.raycastTarget = true;
            button.targetGraphic = face;
            button.transition = Selectable.Transition.ColorTint;
            button.spriteState = default;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.75f, .75f, .75f);
            colors.disabledColor = new Color(.52f, .52f, .52f, .95f); colors.colorMultiplier = 1f;
            button.colors = colors;
        }

        private static void HpTrack(Transform node)
        {
            if (node == null) return;
            Image track = node.GetComponent<Image>();
            if (track == null) return;
            track.sprite = Sprite("hp_track"); track.type = Image.Type.Sliced; track.pixelsPerUnitMultiplier = 1f;
            track.color = Color.white; track.raycastTarget = false;
            string fillName = node.name.StartsWith("Enemy") ? "Enemy HP Fill" : "Player HP Fill";
            Transform existing = node.Find("HP Interior");
            RectTransform interior;
            if (existing != null) interior = (RectTransform)existing;
            else
            {
                var go = new GameObject("HP Interior", typeof(RectTransform));
                go.transform.SetParent(node, false); interior = go.GetComponent<RectTransform>();
            }
            PortraitResponsiveLayout.Stretch(interior);
            interior.offsetMin = new Vector2(26f, 10f); interior.offsetMax = new Vector2(-26f, -10f);
            Transform fillNode = interior.Find(fillName) ?? node.Find(fillName);
            if (fillNode == null) return;
            var fill = (RectTransform)fillNode;
            float ratio = fill.anchorMax.x;
            if (fill.parent != interior) fill.SetParent(interior, false);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(ratio, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero; fill.localScale = Vector3.one;
            Image image = fill.GetComponent<Image>();
            if (image == null) return;
            image.sprite = Sprite("hp_fill"); image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f; image.color = Color.white; image.raycastTarget = false;
        }

        private static void Label(Text text, int size, bool bold = false)
        {
            if (text == null) return;
            if (_serif == null) _serif = Resources.Load<Font>(ResourceRoot + "BattleSerif");
            if (_serif != null) text.font = _serif;
            text.fontSize = text.resizeTextMaxSize = size;
            text.resizeTextMinSize = Mathf.Max(20, size - 5); text.resizeTextForBestFit = true;
            text.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            text.raycastTarget = false; text.supportRichText = false;
            var shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .95f); shadow.effectDistance = new Vector2(2, -2);
            foreach (Image decoration in text.GetComponentsInChildren<Image>(true)) decoration.enabled = false;
        }
    }
}
