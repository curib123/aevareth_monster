using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// An allowlist of presentation surfaces in the existing authored screens.
    /// Does not replace commands, selection ownership, layout, portraits, or world art.
    /// </summary>
    public static class AevarethUiSkin
    {
        private static readonly Dictionary<string, string> Surfaces = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Enemy Status Panel", "panel" }, { "Player Status Panel", "panel" },
            { "Battle Message Panel", "tooltip" }, { "Battle Intent Strip", "tooltip" },
            { "Battle Result Card", "modal" }, { "Battle Skill Panel", "panel" },
            { "Region Header", "title" }, { "Map Journey Caption", "tooltip" },
            { "Journey Profile HUD", "panel" }, { "Map Bottom Navigation", "panel" },
            { "Atlas Realm Guide", "panel" }, { "Map Modal Card", "dialogue" },
            { "Dialogue Speaker Plaque", "title" }, { "Farm Assignment Panel", "modal" },
            { "CompanionCollectionPanel", "modal" }, { "CompanionTrainingPanel", "modal" },
            { "Field Journal", "panel" }, { "Codex Reading Area", "panel" },
            { "Farm Header", "panel" }, { "Farm Navigation", "footer" },
            { "Selected Choice Detail Panel", "panel" }, { "Saved Party Panel", "panel" },
            { "Training Selected Move Banner", "title" }, { "Active Tab", "button_selected" },
            { "Collection Scrollbar", "progress_track" }, { "Training Scrollbar", "progress_track" },
            { "Enemy HP Track", "progress_track" }, { "Player HP Track", "progress_track" },
            { "Battle XP Track", "progress_track" }, { "Discovery Track", "progress_track" },
            { "Enemy HP Fill", "progress_fill" }, { "Player HP Fill", "progress_fill" },
            { "Battle XP Fill", "progress_fill" }, { "Discovery Fill", "progress_fill" }
        };

        private static readonly HashSet<string> InteriorNames = new HashSet<string>(StringComparer.Ordinal)
        { "Surface", "Navy Glass", "Panel Interior", "Interior", "Card Interior", "Row Interior", "Ivory Button Face", "Gold Inlay", "Engraved Frame", "Engraved Training Frame" };

        public static int Apply(Transform root, AevarethUiTheme theme, AevarethUiAudio audio = null)
        {
            if (root == null || theme == null) return 0;
            int applied = 0;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (!Surfaces.TryGetValue(image.name, out string id)) continue;
                Sprite sprite = theme.FindSprite(id);
                if (sprite == null) continue;
                bool fill = id == "progress_fill";
                SetSprite(image, sprite, !fill);
                if (!fill) image.color = Color.white; // Preserve HP/EXP state colors.
                if (id != "progress_track" && !fill) ClearInterior(image.transform);
                applied++;
            }

            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (IsWorldOrPortraitControl(button)) continue;
                Text[] labels = button.GetComponentsInChildren<Text>(true);
                bool backIcon = IsBackIcon(button.name);
                // An icon-only target may carry the entire action meaning. Only replace
                // known back glyphs; keep other unlabeled authored controls intact.
                if (button.GetComponent<BattleSkillCardView>() == null && button.targetGraphic is Image face &&
                    (labels.Length > 0 || backIcon))
                {
                    string id = backIcon ? "nav_back" : IsPrimary(button.name) ? "button_primary" : "button_secondary";
                    Sprite sprite = theme.FindSprite(id);
                    if (sprite != null)
                    {
                        SetSprite(face, sprite, !backIcon);
                        if (backIcon) face.preserveAspect = true;
                        face.color = Color.white;
                        if (!backIcon && face.transform == button.transform) ClearInterior(button.transform);
                        foreach (Text label in labels)
                            label.color = IsPrimary(button.name) ? theme.Charcoal : theme.Text;
                        ColorBlock colors = button.colors;
                        colors.normalColor = Color.white;
                        colors.highlightedColor = colors.selectedColor = new Color(1f, .94f, .78f);
                        colors.pressedColor = new Color(.72f, .78f, .86f);
                        colors.disabledColor = new Color(.53f, .57f, .64f, 1f);
                        colors.fadeDuration = theme.MotionDuration;
                        button.colors = colors;
                        applied++;
                    }
                }
                if (Application.isPlaying)
                {
                    var feedback = button.GetComponent<AevarethButtonFeedback>();
                    if (feedback == null) feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
                    feedback.Configure(theme, audio, IsCancel(button.name) ? "ui_cancel" : "ui_click");
                }
            }
            foreach (MonsterCodexCard card in root.GetComponentsInChildren<MonsterCodexCard>(true))
            {
                if (card.Button == null || !(card.Button.targetGraphic is Image face)) continue;
                Sprite sprite = theme.FindSprite("card");
                if (sprite == null) continue;
                SetSprite(face, sprite, true); face.color = Color.white;
                foreach (Text label in card.GetComponentsInChildren<Text>(true))
                    label.color = label.name == "Codex Number" ? theme.Gold : theme.Text;
                applied++;
            }
            ApplyNavigationIcons(root, theme);
            return applied;
        }

        private static void ApplyNavigationIcons(Transform root, AevarethUiTheme theme)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                string id;
                switch (button.name)
                {
                    case "MapHomeButton": id = "nav_home"; break;
                    case "MapTabButton": id = "nav_map"; break;
                    case "MapExploreButton": id = "state_arrow"; break;
                    case "MapMonstersButton": id = "nav_team"; break;
                    case "MapMoreButton": id = "nav_journal"; break;
                    default: continue;
                }
                Transform slot = button.transform.Find("Navigation Icon");
                Sprite sprite = theme.FindSprite(id);
                if (slot == null || sprite == null) continue;
                Transform existing = slot.Find("Aevareth Icon");
                Image icon;
                if (existing == null)
                {
                    foreach (Image legacy in slot.GetComponentsInChildren<Image>(true)) legacy.enabled = false;
                    var go = new GameObject("Aevareth Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = button.gameObject.layer;
                    go.transform.SetParent(slot, false);
                    icon = go.GetComponent<Image>();
                    icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = Vector2.one * .5f;
                    icon.rectTransform.sizeDelta = Vector2.one * 58f;
                    icon.raycastTarget = false;
                }
                else icon = existing.GetComponent<Image>();
                icon.sprite = sprite; icon.color = Color.white; icon.preserveAspect = true;
            }
        }

        private static bool IsWorldOrPortraitControl(Button button) =>
            button.GetComponentInParent<MapNodeView>(true) != null || button.GetComponentInParent<FieldNodeView>(true) != null ||
            button.GetComponentInParent<WorldSelectionNodeView>(true) != null || button.GetComponent<MonsterCodexCard>() != null ||
            button.name.StartsWith("CharacterChoice_", StringComparison.Ordinal) ||
            button.name.StartsWith("StarterChoice_", StringComparison.Ordinal) ||
            // FieldNodeView is added during Start; protect the authored template earlier.
            button.name.StartsWith("FieldStop_", StringComparison.Ordinal) ||
            button.name.StartsWith("WorldNode_", StringComparison.Ordinal) ||
            button.name.StartsWith("FarmPaddock_", StringComparison.Ordinal);

        private static bool IsPrimary(string name) => name == "BeginJourneyButton" || name == "ConfirmSelectionButton" ||
            name == "WorldSelectionExploreButton" || name == "BattleReturnButton" || name == "ProgressionAdvance";
        private static bool IsBackIcon(string name) => name == "FieldReturnToMapButton" ||
            name == "DialogueBackButton" || name == "CollectionGameBackButton";
        private static bool IsCancel(string name) => name.IndexOf("Close", StringComparison.Ordinal) >= 0 ||
            name.IndexOf("Back", StringComparison.Ordinal) >= 0 || name.IndexOf("Cancel", StringComparison.Ordinal) >= 0;

        private static void SetSprite(Image image, Sprite sprite, bool sliced)
        {
            image.sprite = sprite;
            image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            // Do not change raycastTarget, enabled, rect/anchors or authoritative fill geometry.
        }

        private static void ClearInterior(Transform surface)
        {
            // Only known decorative *direct* children of an explicitly admitted surface.
            foreach (Transform child in surface)
                if (InteriorNames.Contains(child.name) && child.TryGetComponent<Image>(out var image))
                    image.enabled = false;
        }

        public static string ElementFrameId(string element) => "skill_frame_" +
            (element == "Grass" ? "land" : (element ?? string.Empty).ToLowerInvariant());
    }
}
