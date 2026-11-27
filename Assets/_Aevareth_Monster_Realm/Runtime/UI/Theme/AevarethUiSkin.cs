using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Admitted presentation surfaces and state-driven generated artwork. This class never
    /// owns commands, progression, selection, input navigation, portraits, or world art.
    /// </summary>
    public static class AevarethUiSkin
    {
        private static readonly Dictionary<string, string> Surfaces = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Enemy Status Panel", "panel" }, { "Player Status Panel", "panel" },
            { "Battle Message Panel", "tooltip" }, { "Battle Intent Strip", "tooltip" },
            { "Battle Skill Panel", "panel" },
            { "Region Header", "title" }, { "Map Journey Caption", "tooltip" },
            { "Journey Profile HUD", "panel" }, { "Map Bottom Navigation", "footer" },
            { "Atlas Realm Guide", "panel" }, { "Map Modal Card", "dialogue" },
            { "Dialogue Speaker Plaque", "title" }, { "Farm Assignment Panel", "modal" },
            { "CompanionCollectionPanel", "modal" }, { "CompanionTrainingPanel", "modal" },
            { "CompanionCollectionScroll", "card_inset" }, { "CompanionTrainingScroll", "card_inset" },
            { "Companion Row Template", "card" }, { "CompanionTrainingSkillTemplate", "card" },
            { "Training Evolution Card", "card" }, { "Training Passive Card", "card" },
            { "Training Empty Results", "card_inset" }, { "TrainingSearchInput", "card_inset" },
            { "Field Journal", "panel" }, { "Codex Reading Area", "card_inset" },
            { "CodexSearch", "card_inset" }, { "CodexElementFilter", "button_secondary" },
            { "CodexDiscoveryFilter", "button_secondary" },
            { "Farm Header", "panel" }, { "Farm Navigation", "footer" },
            { "Farm Owned Companions", "card_inset" }, { "Paddock Plaque", "tooltip" },
            { "Selected Choice Detail Panel", "panel" }, { "Saved Party Panel", "panel" },
            { "Training Selected Move Banner", "title" }, { "Active Tab", "button_selected" },
            { "Collection Scrollbar", "progress_track" }, { "Training Scrollbar", "progress_track" },
            { "Enemy HP Track", "progress_track" }, { "Player HP Track", "progress_track" },
            { "Battle XP Track", "progress_track" }, { "Discovery Track", "progress_track" },
            { "Enemy HP Fill", "progress_fill" }, { "Player HP Fill", "progress_fill" },
            { "Battle XP Fill", "progress_fill" }, { "Discovery Fill", "progress_fill" }
        };

        private static readonly HashSet<string> InteriorNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Surface", "Navy Glass", "Panel Interior", "Interior", "Card Interior", "Row Interior",
            "Ivory Button Face", "Gold Inlay", "Engraved Frame", "Engraved Training Frame",
            "Search Interior", "Sanctuary Button Surface", "Gold Diamond Detail", "Face"
        };

        public static int Apply(Transform root, AevarethUiTheme theme, AevarethUiAudio audio = null)
        {
            if (Application.isPlaying || root == null || theme == null) return 0;
            int applied = 0;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (IsCelestialSurface(image.transform)) continue;
                string id;
                if (!Surfaces.TryGetValue(image.name, out id))
                {
                    if (IsTrainingStat(image.name) || image.name.StartsWith("Companion_", StringComparison.Ordinal) ||
                        image.name.StartsWith("TrainSkill_", StringComparison.Ordinal)) id = "card";
                    else continue;
                }
                Sprite sprite = theme.FindSprite(id);
                if (sprite == null) continue;
                bool fill = id == "progress_fill";
                SetSprite(image, sprite, !fill);
                if (!fill) image.color = Color.white; // HP/EXP state colors remain authoritative.
                if (image.TryGetComponent<Selectable>(out var selectable) && selectable.targetGraphic is Image target && target != image)
                { SetSprite(target, sprite, !fill); target.color = Color.white; target.enabled = true; }
                if (id != "progress_track" && !fill) ClearInterior(image.transform);
                applied++;
            }

            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (IsCelestialSurface(button.transform)) continue;
                if (IsWorldOrPortraitControl(button)) continue;
                var homeHub = button.GetComponentInParent<HomeHubScreen>();
                bool hubChrome = homeHub != null && homeHub.OwnsControl(button);
                Text[] labels = button.GetComponentsInChildren<Text>(true);
                bool backIcon = IsBackIcon(button.name);
                bool battleAction = button.GetComponentInParent<BattleScreen>() != null &&
                    (button.name == "BattleCaptureButton" || button.name == "BattleItemsButton" ||
                        button.name == "BattleRetreatButton" || button.name == "BattleSwitchButton");
                // Unknown icon-only controls keep their action glyph. Rich cards retain their
                // contents; a selected/equipped frame is supplied by the owning presenter.
                if (!hubChrome && !battleAction && button.GetComponent<BattleSkillCardView>() == null && button.targetGraphic is Image face &&
                    (labels.Length > 0 || backIcon))
                {
                    bool card = IsRichCard(button.name);
                    string id = backIcon ? "nav_back" : card ? "card" :
                        button.name == "BattleRetreatButton" ? "button_danger" :
                        IsPrimary(button.name) ? "button_primary" : "button_secondary";
                    Sprite sprite = theme.FindSprite(id);
                    if (sprite != null)
                    {
                        SetSprite(face, sprite, !backIcon);
                        face.enabled = true;
                        face.preserveAspect = backIcon;
                        face.color = Color.white;
                        if (face.transform != button.transform && button.TryGetComponent<Image>(out var border))
                        { SetSprite(border, sprite, !backIcon); border.color = Color.white; }
                        ClearInterior(button.transform, face);
                        if (!card)
                            foreach (Text label in labels)
                                label.color = IsPrimary(button.name) ? theme.Charcoal : theme.Text;
                        SetButtonColors(button, theme);
                        // Primary faces carry dark text on gold; retain that contrast
                        // through hover/press instead of swapping to the dark state set.
                        if (!card && !backIcon && !IsPrimary(button.name)) SetButtonStates(button, theme);
                        else if (!card)
                        {
                            button.transition = Selectable.Transition.ColorTint;
                            face.overrideSprite = null;
                        }
                        applied++;
                    }
                }
                if (!Application.isPlaying)
                {
                    var feedback = button.GetComponent<AevarethButtonFeedback>();
                    if (feedback == null) feedback = button.gameObject.AddComponent<AevarethButtonFeedback>();
                    feedback.Configure(theme, audio, OwnsSemanticCue(button.name) ? null :
                        IsCancel(button.name) ? "ui_cancel" : "ui_click");
                }
            }
            foreach (MonsterCodexCard card in root.GetComponentsInChildren<MonsterCodexCard>(true))
            {
                if (IsCelestialSurface(card.transform)) continue;
                if (card.Button == null || !(card.Button.targetGraphic is Image face)) continue;
                Sprite sprite = theme.FindSprite("card");
                if (sprite == null) continue;
                SetSprite(face, sprite, true); face.color = Color.white; face.enabled = true;
                ClearInterior(card.transform, face);
                foreach (Text label in card.GetComponentsInChildren<Text>(true))
                    label.color = label.name == "Codex Number" ? theme.Gold : theme.Text;
                applied++;
            }
            ApplyBranding(root, theme);
            ApplyNavigationIcons(root, theme);
            ApplyStaticIcons(root, theme);
            BattleHudStyle.Apply(root);
            return applied;
        }

        private static void ApplyBranding(Transform root, AevarethUiTheme theme)
        {
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (IsCelestialSurface(image.transform)) continue;
                if (image.name != "Crystal Emblem" && image.name != "Crystal Emblem and Aevareth Wordmark") continue;
                bool onboarding = image.name == "Crystal Emblem";
                Sprite sprite = theme.FindSprite(onboarding ? "brand_emblem" : "brand_logo");
                if (sprite == null) continue;
                SetSprite(image, sprite, false); image.preserveAspect = true; image.color = Color.white;
                if (!onboarding) continue;
                Image wordmark = Decoration(image.transform, "Aevareth Wordmark", theme.FindSprite("brand_logo"));
                if (wordmark == null) continue;
                Place(wordmark.rectTransform, new Vector2(0f, -.24f), new Vector2(1f, 0f));
            }
        }

        private static void ApplyNavigationIcons(Transform root, AevarethUiTheme theme)
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (IsCelestialSurface(button.transform)) continue;
                var hub = button.GetComponentInParent<HomeHubScreen>();
                if (hub != null && hub.OwnsControl(button)) continue;
                string id;
                switch (button.name)
                {
                    case "MapHomeButton": id = "nav_home"; break;
                    case "MapTabButton": id = "nav_map"; break;
                    case "MapExploreButton": id = "state_arrow"; break;
                    case "MapMonstersButton": id = "nav_team"; break;
                    case "MapMoreButton": id = "nav_journal"; break;
                    case "OpenCompanionsButton": case "CompanionsButton": id = "nav_team"; break;
                    case "MonsterCodexButton": id = "nav_codex"; break;
                    case "TrainButton": id = "nav_train"; break;
                    case "FarmRestButton": case "FarmSpringButton": id = "nav_heal"; break;
                    case "ExploreButton": id = "nav_map"; break;
                    case "PresentationSettingsButton": id = "nav_settings"; break;
                    default: continue; // No bag/shop/system actions are invented.
                }
                Transform slot = button.transform.Find("Navigation Icon");
                Sprite sprite = theme.FindSprite(id);
                if (sprite == null) continue;
                if (slot == null)
                {
                    Text label = button.GetComponentInChildren<Text>(true);
                    if (label != null) DecorateLabel(label, id, Mathf.Min(36f, label.fontSize * 1.3f), theme);
                    continue;
                }
                foreach (Graphic legacy in slot.GetComponentsInChildren<Graphic>(true))
                    if (legacy.name != "Aevareth Icon") legacy.enabled = false;
                Image icon = Decoration(slot, "Aevareth Icon", sprite);
                if (icon == null) continue;
                Place(icon.rectTransform, Vector2.one * .5f, Vector2.one * .5f);
                icon.rectTransform.sizeDelta = Vector2.one * 58f;
            }
        }

        private static void ApplyStaticIcons(Transform root, AevarethUiTheme theme)
        {
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (IsCelestialSurface(image.transform)) continue;
                if (image.name != "Journey Coin") continue;
                Sprite sprite = theme.FindSprite("item_currency");
                if (sprite == null) continue;
                SetSprite(image, sprite, false); image.preserveAspect = true; image.color = Color.white;
                Transform inlay = image.transform.Find("Coin Inlay");
                if (inlay != null && inlay.TryGetComponent<Image>(out var oldInlay)) oldInlay.enabled = false;
            }
            foreach (Text label in root.GetComponentsInChildren<Text>(true))
            {
                if (IsCelestialSurface(label.transform)) continue;
                if (label.name == "Paddock Name") label.color = theme.Text;
                string id;
                switch (label.name)
                {
                    case "TrainingStatName0": id = "stat_attack"; break;
                    case "TrainingStatName1": id = "stat_defense"; break;
                    case "TrainingStatName2": id = "stat_hp"; break;
                    case "TrainingStatName3": id = "state_target"; break; // The game has critical chance, not speed.
                    default: continue;
                }
                DecorateLabel(label, id, 28f, theme);
            }
        }

        public static void ApplyElementLabel(Text label, string element, AevarethUiTheme theme = null) =>
            DecorateLabel(label, ElementIconId(element), 28f, ResolveTheme(theme));

        public static void ApplyStatusLabel(Text label, string id, AevarethUiTheme theme = null) =>
            DecorateLabel(label, id, 28f, ResolveTheme(theme));

        public static void ApplyCollectionState(Button button, string element, bool selected, bool resting,
            bool needsRecovery, AevarethUiTheme theme = null)
        {
            theme = ResolveTheme(theme);
            if (button == null || theme == null) return;
            ApplyCardFrame(button, selected ? "frame_selected" : "frame_common", theme);
            ApplyElementLabel(FindText(button.transform, "Element"), element, theme);
            ApplyStatusLabel(FindText(button.transform, "ActiveIndicator"), needsRecovery ? "state_alert" :
                resting ? "nav_home" : selected ? "state_check" : "state_arrow", theme);
        }

        public static void ApplyTrainingState(Button button, string element, bool selected, bool equipped,
            bool learned, bool unlocked, AevarethUiTheme theme = null)
        {
            theme = ResolveTheme(theme);
            if (button == null || theme == null) return;
            ApplyCardFrame(button, equipped ? "frame_equipped" : selected ? "frame_selected" :
                !unlocked && !learned ? "frame_locked" : "frame_common", theme);
            ApplyElementLabel(FindText(button.transform, "Meta"), element, theme);
            ApplyStatusLabel(FindText(button.transform, "State"), equipped ? "state_check" : selected ? "state_target" :
                learned ? "state_save" : unlocked ? "state_arrow" : "state_lock", theme);
            Transform action = button.transform.Find("Action");
            if (action != null && action.TryGetComponent<Image>(out var face))
                ApplySurface(face, theme, equipped || selected ? "button_selected" : !unlocked && !learned ? "button_disabled" : "button_secondary");
        }

        public static void ApplyCodexState(Button button, string element, bool owned, bool discovered,
            AevarethUiTheme theme = null)
        {
            theme = ResolveTheme(theme);
            if (button == null || theme == null) return;
            ApplyCardFrame(button, owned ? "frame_equipped" : discovered ? "frame_common" : "frame_locked", theme);
            ApplyElementLabel(FindText(button.transform, "Codex Number"), element, theme);
            ApplyStatusLabel(FindText(button.transform, "Codex State"), owned ? "state_check" : discovered ? "nav_codex" : "state_lock", theme);
        }

        /// <summary>Called by the real marker presenter after deriving its travel state.</summary>
        public static void ApplyMarkerStatus(Transform owner, string element, bool locked, bool completed,
            bool current, AevarethUiTheme theme = null)
        {
            theme = ResolveTheme(theme);
            if (owner == null || theme == null) return;
            string id = locked ? "state_lock" : current ? "state_target" : completed ? "state_check" : ElementIconId(element);
            Image icon = Decoration(owner, "Aevareth Marker Status", theme.FindSprite(id));
            if (icon == null) return;
            Place(icon.rectTransform, new Vector2(.5f, 1f), new Vector2(.5f, 1f));
            icon.rectTransform.sizeDelta = Vector2.one * 32f;
            icon.rectTransform.anchoredPosition = Vector2.down * 16f;
        }

        public static void ApplyTab(Button button, bool selected, AevarethUiTheme theme = null)
        {
            theme = ResolveTheme(theme);
            if (button == null || theme == null) return;
            if (button.targetGraphic is Image face) ApplySurface(face, theme, selected ? "button_selected" : "button_secondary");
            if (button.TryGetComponent<Image>(out var border)) border.color = Color.white;
        }

        /// <summary>Only callers with a committed result may show outcome ornaments.</summary>
        public static void SetOutcomeOrnament(Transform owner, string ornamentId, AevarethUiTheme theme = null)
        {
            if (owner == null) return;
            Transform existing = owner.Find("Aevareth Outcome Ornament");
            theme = ResolveTheme(theme);
            Sprite sprite = theme != null ? theme.FindSprite(ornamentId) : null;
            if (sprite == null) { if (existing != null) existing.gameObject.SetActive(false); return; }
            Image ornament = Decoration(owner, "Aevareth Outcome Ornament", sprite);
            if (ornament == null) return;
            // A quiet header flourish never covers the monster, action buttons or receipt text.
            if (owner.GetComponent<Text>() != null)
                Place(ornament.rectTransform, new Vector2(.28f, 1.08f), new Vector2(.72f, 1.72f));
            else Place(ornament.rectTransform, new Vector2(.28f, .955f), new Vector2(.72f, .99f));
            ornament.transform.SetAsLastSibling();
        }

        private static void ApplyCardFrame(Button button, string frameId, AevarethUiTheme theme)
        {
            // Base surfaces and interiors belong to the authored row. State refreshes
            // update only the state frame, so Inspector styling survives in Play Mode.
            if (!Application.isPlaying)
            {
                if (button.TryGetComponent<Image>(out var border)) ApplySurface(border, theme, "card");
                if (button.targetGraphic is Image face) { ApplySurface(face, theme, "card"); face.enabled = true; }
                ClearInterior(button.transform, button.targetGraphic);
            }
            Image frame = Decoration(button.transform, "Aevareth State Frame", theme.FindSprite(frameId));
            if (frame == null) return;
            Place(frame.rectTransform, Vector2.zero, Vector2.one);
            frame.type = Image.Type.Sliced; frame.fillCenter = false;
            frame.transform.SetAsLastSibling();
        }

        private static void DecorateLabel(Text label, string spriteId, float size, AevarethUiTheme theme)
        {
            if (label == null || theme == null) return;
            Sprite sprite = theme.FindSprite(spriteId);
            if (sprite == null) return;
            bool first = label.transform.Find("Aevareth Label Icon") == null;
            Image icon = Decoration(label.transform, "Aevareth Label Icon", sprite);
            if (icon == null) return;
            // Keep every authored text glyph and make room once. Icons are decorative and
            // cannot take pointer, keyboard or controller focus from their existing action.
            if (first) label.rectTransform.offsetMin += new Vector2(size + 8f, 0f);
            Place(icon.rectTransform, new Vector2(0f, .5f), new Vector2(0f, .5f));
            icon.rectTransform.sizeDelta = Vector2.one * size;
            icon.rectTransform.anchoredPosition = new Vector2(-size * .5f - 8f, 0f);
        }

        private static Image Decoration(Transform parent, string name, Sprite sprite)
        {
            if (sprite == null) return null;
            Transform existing = parent.Find(name);
            Image image;
            if (existing == null)
            {
                if (Application.isPlaying)
                {
                    var prefab = Resources.Load<Image>("Aevareth/UI/DecorativeImage");
                    if (prefab == null) return null;
                    image = UnityEngine.Object.Instantiate(prefab, parent, false); image.name = name;
                    image.gameObject.layer = parent.gameObject.layer;
                }
                else
                {
#if UNITY_EDITOR
                    var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
                    image = go.GetComponent<Image>();
#else
                    return null;
#endif
                }
            }
            else image = existing.GetComponent<Image>();
            if (image == null) return null;
            image.gameObject.SetActive(true); image.enabled = true;
            SetSprite(image, sprite, false); image.color = Color.white;
            image.preserveAspect = true; image.raycastTarget = false;
            return image;
        }

        private static bool IsWorldOrPortraitControl(Button button) =>
            button.GetComponentInParent<WorldSelectionNodeView>(true) != null || button.GetComponent<MonsterCodexCard>() != null ||
            button.name.StartsWith("CharacterChoice_", StringComparison.Ordinal) ||
            button.name.StartsWith("StarterChoice_", StringComparison.Ordinal) ||
            button.name.StartsWith("WorldNode_", StringComparison.Ordinal) ||
            button.name.StartsWith("FarmPaddock_", StringComparison.Ordinal);

        private static bool IsRichCard(string name) => name == "Companion Row Template" ||
            name == "CompanionTrainingSkillTemplate" || name == "Training Evolution Card" || name == "Training Passive Card" ||
            name.StartsWith("Companion_", StringComparison.Ordinal) || name.StartsWith("TrainSkill_", StringComparison.Ordinal) || IsTrainingStat(name);
        private static bool IsTrainingStat(string name) => name.Length == 13 && name.StartsWith("TrainingStat", StringComparison.Ordinal) && char.IsDigit(name[12]);
        private static bool IsPrimary(string name) => name == "BeginJourneyButton" || name == "ConfirmSelectionButton" ||
            name == "WorldSelectionExploreButton" || name == "BattleReturnButton" || name == "ProgressionAdvance";
        private static bool IsBackIcon(string name) => name == "DialogueBackButton" || name == "CollectionGameBackButton";
        private static bool IsCancel(string name) => name.IndexOf("Close", StringComparison.Ordinal) >= 0 ||
            name.IndexOf("Back", StringComparison.Ordinal) >= 0 || name.IndexOf("Cancel", StringComparison.Ordinal) >= 0;
        private static bool OwnsSemanticCue(string name) => name == "BattleReturnButton" ||
            name == "CompanionTrainingSkillTemplate" || name.StartsWith("TrainSkill_", StringComparison.Ordinal) ||
            name.StartsWith("TrainingStatAdd", StringComparison.Ordinal) || name.StartsWith("TrainingSlot", StringComparison.Ordinal);
        private static Text FindText(Transform root, string name) => root.Find(name)?.GetComponent<Text>();
        private static AevarethUiTheme ResolveTheme(AevarethUiTheme theme) => theme != null ? theme : AevarethUiRuntime.ResolveTheme();

        private static void SetButtonColors(Button button, AevarethUiTheme theme)
        {
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .94f, .78f);
            colors.pressedColor = new Color(.72f, .78f, .86f);
            colors.disabledColor = new Color(.53f, .57f, .64f, 1f);
            colors.fadeDuration = theme.MotionDuration; button.colors = colors;
        }

        private static void SetButtonStates(Button button, AevarethUiTheme theme)
        {
            button.spriteState = new SpriteState
            {
                highlightedSprite = theme.FindSprite("button_hover"),
                pressedSprite = theme.FindSprite("button_pressed"),
                selectedSprite = theme.FindSprite("button_selected"),
                disabledSprite = theme.FindSprite("button_disabled")
            };
            button.transition = Selectable.Transition.SpriteSwap;
        }

        private static void ApplySurface(Image image, AevarethUiTheme theme, string id)
        {
            Sprite sprite = theme.FindSprite(id);
            if (sprite == null) return;
            SetSprite(image, sprite, true); image.color = Color.white;
        }
        private static void SetSprite(Image image, Sprite sprite, bool sliced)
        {
            image.sprite = sprite; image.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            // Preserve enabled/raycast and authoritative fill geometry; explicit callers
            // re-enable only the surface that is already the Selectable's target graphic.
        }
        private static void Place(RectTransform rect, Vector2 min, Vector2 max)
        {
            rect.anchorMin = min; rect.anchorMax = max; rect.pivot = Vector2.one * .5f;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
        private static void ClearInterior(Transform surface, Graphic target = null)
        {
            if (target == null && surface.TryGetComponent<Selectable>(out var selectable)) target = selectable.targetGraphic;
            foreach (Transform child in surface)
                if (InteriorNames.Contains(child.name) && child.TryGetComponent<Image>(out var image) && image != target)
                    image.enabled = false;
        }
        public static string ElementFrameId(Aevareth.Adventure.MapElement element) => "skill_frame_" + Aevareth.Adventure.Elements.AssetKey(element);
        public static string ElementIconId(Aevareth.Adventure.MapElement element) => "element_" + Aevareth.Adventure.Elements.AssetKey(element);
        public static string ElementFrameId(string element) => "skill_frame_" + ElementKey(element);
        private static bool IsCelestialSurface(Transform item) =>
            item.GetComponentInParent<GildedLayout>(true) != null ||
            item.GetComponentInParent<CommerceHost>(true) != null ||
            item.GetComponentInParent<MonsterCodexView>(true) != null ||
            item.GetComponentInParent<MonsterCardPanel>(true) != null ||
            item.GetComponentInParent<SkillCardPanel>(true) != null ||
            item.GetComponentInParent<CelestialHeader>(true) != null ||
            item.GetComponentInParent<CelestialNavigation>(true) != null;
        public static string ElementIconId(string element) => "element_" + ElementKey(element);
        private static string ElementKey(string element) => string.Equals(element, "Grass", StringComparison.OrdinalIgnoreCase)
            ? "land" : (element ?? string.Empty).ToLowerInvariant();
    }
}
