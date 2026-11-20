using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.BattleHudArtworkAuthoring;

namespace Aevareth.Editor
{
    /// <summary>
    /// Narrow, additive authoring for the Victory-integrated progression: the Skill Unlock modal in the Victory card's
    /// clean paper style with the shared elemental skill panels and a fixed Continue, and the Victory card's fighter
    /// strip and in-card Skip. Existing bindings, names and GUIDs are kept; already-authored parts are refused.
    /// </summary>
    internal static partial class PostBattleProgressionBuilder
    {
        private const string ElementalSkillCardPath = AdventureUiBuilder.Root + "/Prefabs/UI/Skills/AevarethElementalSkillCard.prefab";
        private static readonly Color VictoryBrown = new Color(.55f, .36f, .07f);
        private static readonly Color NoticeRed = new Color(.65f, .27f, .17f);

        [MenuItem("Tools/Aevareth/Project/Author Victory Progression Presentation")]
        public static void AuthorPresentationRedesignBatch()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            const string scenePath = AdventureUiBuilder.Root + "/Scenes/Battle/Battle.unity";
            var previous = EditorSceneManager.GetSceneManagerSetup();
            bool changed = false;
            try
            {
                var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var controller = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ProgressionSequenceController>(true)).Single();
                bool battle = RedesignSkillUnlock(controller, false);
                battle |= AuthorVictoryProgression(screen, controller);
                if (battle)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Battle scene could not be saved.");
                    changed = true;
                }
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            var contents = PrefabUtility.LoadPrefabContents(StandalonePath);
            try
            {
                if (RedesignSkillUnlock(contents.GetComponent<ProgressionSequenceController>(), true))
                {
                    if (PrefabUtility.SaveAsPrefabAsset(contents, StandalonePath) == null)
                        throw new InvalidOperationException("The Journey Progression prefab could not be saved.");
                    changed = true;
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            if (!changed)
                throw new InvalidOperationException("The progression presentation is already authored; edit it in the Inspector.");
            AssetDatabase.SaveAssets();
            Debug.Log("PROGRESSION_PRESENTATION authored the Battle Victory card and both Skill Unlock modals.");
        }

        /// <summary>Restyles the existing overlay card and replaces its skill reveal and slots with elemental panels.</summary>
        internal static bool RedesignSkillUnlock(ProgressionSequenceController controller, bool standalone)
        {
            if (controller == null) throw new InvalidOperationException("The progression controller is missing.");
            var fields = new SerializedObject(controller);
            if (fields.FindProperty("_skillContinue").objectReferenceValue != null) return false;
            var theme = CommerceUiTheme.Load();
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(ElementalSkillCardPath);
            var modal = fields.FindProperty("_modalRoot").objectReferenceValue as GameObject;
            var loadout = (fields.FindProperty("_skillLoadout").objectReferenceValue as GameObject)?.transform as RectTransform;
            var card = modal != null ? modal.transform.Find("Progression Safe Area/Progression Card Envelope/Progression Cinematic Card") as RectTransform : null;
            if (theme == null || theme.Paper == null || theme.Heading == null || theme.Body == null || template == null ||
                template.GetComponent<SkillCardPanel>() == null || modal == null || loadout == null || card == null)
                throw new InvalidOperationException("The progression overlay, theme or elemental skill card prefab is incomplete.");
            var gold = CommerceUi.Gold;

            // Card: the Victory card's paper face, gold hairline and centered title rule.
            var dimmer = modal.GetComponent<Image>();
            dimmer.color = new Color(.01f, .025f, .035f, standalone ? .9f : .74f);
            CommerceUi.Region((RectTransform)card.parent, .06f, .03f, .94f, .97f);
            var face = card.GetComponent<Image>();
            face.sprite = theme.Paper; face.type = Image.Type.Simple; face.color = Color.white;
            card.GetComponent<AspectRatioFitter>().aspectRatio = .66f;
            card.Find("Progression Gilded Frame")?.gameObject.SetActive(false);
            ResultOutline(card, gold);
            var phase = Field<Text>(fields, "_phaseLabel");
            CommerceUi.Region(phase.rectTransform, .06f, .875f, .94f, .965f);
            ResultText(phase, theme.Heading, 58, TextAnchor.MiddleCenter); phase.color = VictoryBrown;
            ResultRule("Progression Title Rule Left", card, .20f, .866f, .478f, gold, 2f);
            ResultRule("Progression Title Rule Right", card, .522f, .866f, .80f, gold, 2f);
            var diamond = ResultRule("Progression Title Diamond", card, .5f, .866f, .5f, gold, 14f);
            diamond.sizeDelta = new Vector2(14f, 14f); diamond.localEulerAngles = new Vector3(0f, 0f, 45f);
            var name = Field<Text>(fields, "_monsterName");
            CommerceUi.Region(name.rectTransform, .07f, .80f, .93f, .855f); ResultText(name, theme.Heading, 46, TextAnchor.MiddleCenter);
            var stage = Field<Text>(fields, "_stageLabel");
            CommerceUi.Region(stage.rectTransform, .08f, .765f, .92f, .80f); ResultText(stage, theme.Body, 30, TextAnchor.MiddleCenter);
            stage.fontStyle = FontStyle.Normal;
            var viewport = Field<GameObject>(fields, "_portraitViewport").transform as RectTransform;
            CommerceUi.Region(viewport, .07f, .20f, .93f, .75f);
            var caption = Field<Text>(fields, "_skills");
            ResultText(caption, theme.Body, 30, TextAnchor.MiddleCenter); caption.fontStyle = FontStyle.Normal;
            var notice = Field<Text>(fields, "_saveNotice");
            notice.transform.SetParent(card, false);
            CommerceUi.Region(notice.rectTransform, .07f, .098f, .93f, .128f); ResultText(notice, theme.Body, 26, TextAnchor.MiddleCenter);
            notice.color = NoticeRed;
            var prompt = Field<Text>(fields, "_loadoutPrompt");
            CommerceUi.Region(prompt.rectTransform, .07f, .50f, .93f, .55f); ResultText(prompt, theme.Body, 32, TextAnchor.MiddleCenter);
            prompt.fontStyle = FontStyle.Normal;

            // The unlocked skill: the shared Battle World elemental panel, with its own icon, element, type and effect.
            var sparkles = Field<ProgressionCelebrationGraphic>(fields, "_skillEffects");
            CommerceUi.Region(sparkles.rectTransform, .06f, .54f, .94f, .77f);
            var oldReveal = fields.FindProperty("_skillRevealRoot").objectReferenceValue as GameObject;
            var skillCard = Panel(template, loadout, "Progression Skill Card", .07f, .555f, .93f, .755f, false);
            skillCard.transform.SetSiblingIndex(sparkles.transform.GetSiblingIndex() + 1);
            if (oldReveal != null) UnityEngine.Object.DestroyImmediate(oldReveal);
            skillCard.gameObject.SetActive(false);
            Set(fields, "_skillRevealRoot", skillCard.gameObject);
            Set(fields, "_skillCard", skillCard);
            Set(fields, "_skillArt", skillCard.GetComponentInChildren<SkillArtworkView>(true));
            Set(fields, "_skillElementType", null); Set(fields, "_skillRoleIcon", null); Set(fields, "_incomingSkillName", null);

            // The four equipment slots, as compact elemental panels in slot order.
            var slots = fields.FindProperty("_loadoutSlots");
            var labels = fields.FindProperty("_loadoutSlotLabels");
            var cards = fields.FindProperty("_loadoutSlotCards");
            cards.arraySize = slots.arraySize = labels.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var old = slots.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                float left = i % 2 == 0 ? .07f : .505f, top = i < 2 ? .49f : .35f;
                var slot = Panel(template, loadout, "Progression Skill Slot " + (i + 1), left, top - .13f, left + .425f, top, true);
                if (old != null) { slot.transform.SetSiblingIndex(old.transform.GetSiblingIndex()); UnityEngine.Object.DestroyImmediate(old.gameObject); }
                var button = slot.GetComponent<Button>();
                slots.GetArrayElementAtIndex(i).objectReferenceValue = button;
                labels.GetArrayElementAtIndex(i).objectReferenceValue = new SerializedObject(slot).FindProperty("_title").objectReferenceValue;
                cards.GetArrayElementAtIndex(i).objectReferenceValue = slot;
            }
            var skip = Field<Button>(fields, "_skipSkill");
            CommerceUi.Region((RectTransform)skip.transform, .28f, .13f, .72f, .195f);
            StyleAction(skip, theme, gold, 32);
            Field<SkillArtworkView>(fields, "_travelingSkill").transform.SetAsLastSibling();

            // Continue: fixed at the bottom, styled exactly like the Victory card's action.
            var proceed = CommerceUi.Button("Progression Skill Continue", card, "CONTINUE", theme, .10f, .025f, .90f, .095f, null, false, 48);
            StyleAction(proceed, theme, gold, 48);
            proceed.gameObject.SetActive(false);
            Set(fields, "_skillContinue", proceed);
            if (standalone)
            {
                var advance = Field<Button>(fields, "_advance");
                CommerceUi.Region((RectTransform)advance.transform, .10f, .025f, .90f, .095f);
                StyleAction(advance, theme, gold, 44);
                advance.transform.SetAsLastSibling();
            }
            proceed.transform.SetAsLastSibling();
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        /// <summary>Adds the fighter strip and moves Skip onto the Victory card so evolution plays in the card itself.</summary>
        internal static bool AuthorVictoryProgression(BattleScreen screen, ProgressionSequenceController controller)
        {
            var data = new SerializedObject(screen);
            if (data.FindProperty("_resultFighterStrip").objectReferenceValue != null) return false;
            var theme = CommerceUiTheme.Load();
            var card = (data.FindProperty("_resultCard").objectReferenceValue as GameObject)?.transform as RectTransform;
            var viewport = data.FindProperty("_resultArtViewport").objectReferenceValue as RectTransform;
            var name = data.FindProperty("_resultMonsterName").objectReferenceValue as Text;
            var cue = data.FindProperty("_resultProgressionCue").objectReferenceValue as Text;
            var experience = card != null ? card.Find("Result Experience") as RectTransform : null;
            var stats = card != null ? card.Find("Result Stat Panel") as RectTransform : null;
            var advance = new SerializedObject(controller).FindProperty("_advance").objectReferenceValue as Button;
            if (theme == null || card == null || viewport == null || name == null || cue == null || experience == null ||
                stats == null || advance == null)
                throw new InvalidOperationException("The saved Victory card bindings are incomplete.");
            var gold = CommerceUi.Gold;
            CommerceUi.Region(viewport, .06f, .655f, .94f, .865f);
            CommerceUi.Region(name.rectTransform, .07f, .605f, .93f, .655f);
            CommerceUi.Region(experience, .10f, .555f, .90f, .605f);
            CommerceUi.Region(stats, .08f, .205f, .92f, .475f);
            CommerceUi.Region(cue.rectTransform, .04f, .80f, .96f, .99f);

            // In-card Skip (the receipt controller's existing advance control), beside the title so the cue keeps its row.
            advance.transform.SetParent(card, false);
            advance.transform.localScale = Vector3.one;
            CommerceUi.Region((RectTransform)advance.transform, .785f, .908f, .955f, .952f);
            StyleAction(advance, theme, gold, 28);
            advance.gameObject.SetActive(false);

            var strip = CommerceUi.Rect("Result Fighter Strip", card, .05f, .482f, .95f, .55f);
            var row = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter; row.spacing = 12f;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            var chips = data.FindProperty("_resultFighterChips");
            chips.arraySize = Adventure.WorldSession.PartyCapacity;
            for (int i = 0; i < chips.arraySize; i++)
            {
                var chip = Chip(strip, theme, gold, i + 1);
                chips.GetArrayElementAtIndex(i).objectReferenceValue = chip;
                chip.gameObject.SetActive(false);
            }
            strip.gameObject.SetActive(false);
            data.FindProperty("_resultFighterStrip").objectReferenceValue = strip.gameObject;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static ProgressionFighterChip Chip(Transform strip, CommerceUiTheme theme, Color gold, int number)
        {
            var root = CommerceUi.Rect("Result Fighter " + number, strip);
            var layout = root.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 196f; layout.preferredHeight = 98f;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false; group.blocksRaycasts = false;
            var face = root.gameObject.AddComponent<Image>();
            face.sprite = theme.Paper; face.type = Image.Type.Simple; face.color = new Color(.93f, .89f, .79f); face.raycastTarget = false;
            var highlight = CommerceUi.Rect("Fighter Highlight", root);
            ResultOutline(highlight, gold);
            var highlightGraphic = highlight.gameObject.AddComponent<Image>();
            highlightGraphic.color = new Color(gold.r, gold.g, gold.b, .16f); highlightGraphic.raycastTarget = false;
            highlight.gameObject.SetActive(false);
            var portrait = CommerceUi.Art("Fighter Portrait", root, null, .03f, .08f, .40f, .92f);
            var level = CommerceUi.Text("Fighter Level", root, "Lv. 1", theme, .42f, .50f, .97f, .92f, 28, true);
            ResultText(level, theme.Heading, 28, TextAnchor.MiddleLeft);
            var share = CommerceUi.Text("Fighter Experience", root, "+0 EXP", theme, .42f, .20f, .97f, .52f, 22);
            ResultText(share, theme.Body, 22, TextAnchor.MiddleLeft); share.color = VictoryBrown;
            var track = CommerceUi.Rect("Fighter Experience Track", root, .42f, .09f, .95f, .17f).gameObject.AddComponent<Image>();
            track.color = new Color(.82f, .78f, .65f, .65f); track.raycastTarget = false;
            var fill = CommerceUi.Rect("Fighter Experience Fill", track.transform).gameObject.AddComponent<Image>();
            fill.color = new Color(.15f, .65f, .62f); fill.raycastTarget = false;
            var chip = root.gameObject.AddComponent<ProgressionFighterChip>();
            var fields = new SerializedObject(chip);
            Set(fields, "_portrait", portrait); Set(fields, "_experience", share); Set(fields, "_level", level);
            Set(fields, "_fill", fill.rectTransform); Set(fields, "_highlight", highlightGraphic); Set(fields, "_group", group);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return chip;
        }

        private static SkillCardPanel Panel(GameObject template, Transform parent, string name, float left, float bottom, float right, float top, bool slot)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(template, parent);
            if (instance == null) throw new InvalidOperationException("Could not instantiate the elemental skill card prefab.");
            instance.name = name;
            CommerceUi.Region((RectTransform)instance.transform, left, bottom, right, top);
            // Same full-artwork treatment as the Monster View and Battle World cards: the rune fills its socket.
            var artwork = new SerializedObject(instance.GetComponentInChildren<SkillArtworkView>(true));
            var icon = (Image)artwork.FindProperty("_icon").objectReferenceValue;
            ((Image)artwork.FindProperty("_ring").objectReferenceValue).gameObject.SetActive(false);
            ((Image)artwork.FindProperty("_disc").objectReferenceValue).gameObject.SetActive(false);
            CommerceUi.Region(icon.rectTransform, 0f, 0f, 1f, 1f); icon.preserveAspect = true;
            var button = instance.GetComponent<Button>();
            if (!slot) { button.enabled = false; button.navigation = new Navigation { mode = Navigation.Mode.None }; }
            else
            {
                // Slots are only interactable during a choice; they must not look disabled while a skill lands.
                var colors = button.colors;
                colors.normalColor = colors.disabledColor = Color.white;
                colors.highlightedColor = colors.selectedColor = new Color(.90f, .95f, .88f);
                colors.pressedColor = new Color(.80f, .87f, .80f);
                button.colors = colors;
            }
            return instance.GetComponent<SkillCardPanel>();
        }

        private static void StyleAction(Button action, CommerceUiTheme theme, Color gold, int size)
        {
            action.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            action.image.sprite = theme.Paper; action.image.type = Image.Type.Simple; action.image.color = Color.white;
            action.targetGraphic = action.image; action.transition = Selectable.Transition.ColorTint; action.spriteState = default;
            var colors = ColorBlock.defaultColorBlock;
            colors.highlightedColor = colors.selectedColor = new Color(.96f, .92f, .83f);
            colors.disabledColor = new Color(.78f, .78f, .76f, .6f);
            action.colors = colors;
            ResultOutline(action.transform, gold);
            var label = action.GetComponentInChildren<Text>(true);
            CommerceUi.Region(label.rectTransform, .04f, .06f, .96f, .94f);
            ResultText(label, theme.Heading, size, TextAnchor.MiddleCenter);
        }

        private static T Field<T>(SerializedObject fields, string name) where T : UnityEngine.Object
        {
            var value = fields.FindProperty(name).objectReferenceValue as T;
            if (value == null) throw new InvalidOperationException("The progression controller's " + name + " is not bound.");
            return value;
        }
    }
}
