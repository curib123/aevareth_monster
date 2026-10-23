using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests
{
    /// <summary>Native acceptance tests. These require Unity import; static inspection is not a test run.</summary>
    public sealed class AevarethUiBindingTests
    {
        [Test]
        public void BrandingUsesGeneratedArtWithoutStretchingOrMovingTheAuthoredImage()
        {
            AevarethUiTheme theme = Theme();
            var root = new GameObject("Crystal Emblem", typeof(RectTransform), typeof(Image));
            Image emblem = root.GetComponent<Image>();
            emblem.rectTransform.sizeDelta = new Vector2(600f, 420f);
            emblem.rectTransform.anchoredPosition = new Vector2(71f, 83f);
            emblem.raycastTarget = false;
            try
            {
                AevarethUiSkin.Apply(root.transform, theme);
                AevarethUiSkin.Apply(root.transform, theme);
                Assert.That(emblem.sprite, Is.SameAs(theme.FindSprite("brand_emblem")));
                Assert.That(emblem.preserveAspect, Is.True);
                Assert.That(emblem.type, Is.EqualTo(Image.Type.Simple));
                Assert.That(emblem.rectTransform.sizeDelta, Is.EqualTo(new Vector2(600f, 420f)));
                Assert.That(emblem.rectTransform.anchoredPosition, Is.EqualTo(new Vector2(71f, 83f)));
                Assert.That(emblem.raycastTarget, Is.False);
                Assert.That(root.transform.childCount, Is.EqualTo(1), "Repeated skinning must not duplicate wordmarks.");
                Image wordmark = root.transform.Find("Aevareth Wordmark").GetComponent<Image>();
                Assert.That(wordmark.sprite, Is.SameAs(theme.FindSprite("brand_logo")));
                Assert.That(wordmark.preserveAspect, Is.True);
                Assert.That(wordmark.raycastTarget, Is.False);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void StylingAnInputPreservesItsVisibleTargetAndInputOwnership()
        {
            var root = new GameObject("TrainingSearchInput", typeof(RectTransform), typeof(Image), typeof(InputField));
            Image face = Child<Image>(root.transform, "Search Interior");
            InputField input = root.GetComponent<InputField>();
            Text label = Child<Text>(root.transform, "Value");
            input.targetGraphic = face; input.textComponent = label;
            input.interactable = false;
            input.navigation = new Navigation { mode = Navigation.Mode.None };
            int edits = 0;
            input.onValueChanged.AddListener(_ => edits++);
            try
            {
                AevarethUiSkin.Apply(root.transform, Theme());
                Assert.That(input.targetGraphic, Is.SameAs(face));
                Assert.That(face.enabled, Is.True, "Do not hide the InputField's real target as an old interior.");
                Assert.That(face.sprite, Is.SameAs(Theme().FindSprite("card_inset")));
                Assert.That(input.interactable, Is.False);
                Assert.That(input.navigation.mode, Is.EqualTo(Navigation.Mode.None));
                Assert.That(edits, Is.Zero);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void CollectionStateUsesRealFlagsWithoutTouchingCommandsOrPortraitArt()
        {
            AevarethUiTheme theme = Theme();
            Button button = Card("Companion_test");
            Text element = Child<Text>(button.transform, "Element"); element.text = "LAND · STAGE 1";
            Text state = Child<Text>(button.transform, "ActiveIndicator"); state.text = "NEEDS RECOVERY";
            Image portrait = Child<Image>(button.transform, "Portrait");
            Sprite protectedSprite = theme.FindSprite("brand_emblem");
            portrait.sprite = protectedSprite; portrait.color = Color.magenta;
            button.interactable = false;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            int commands = 0;
            button.onClick.AddListener(() => commands++);
            try
            {
                AevarethUiSkin.ApplyCollectionState(button, "Grass", false, false, true, theme);
                Assert.That(Icon(state).sprite, Is.SameAs(theme.FindSprite("state_alert")));
                Assert.That(Icon(element).sprite, Is.SameAs(theme.FindSprite("element_land")));
                Vector2 inset = element.rectTransform.offsetMin;
                AevarethUiSkin.ApplyCollectionState(button, "Grass", true, false, false, theme);
                AevarethUiSkin.ApplyCollectionState(button, "Grass", true, false, false, theme);
                Assert.That(button.transform.Find("Aevareth State Frame").GetComponent<Image>().sprite,
                    Is.SameAs(theme.FindSprite("frame_selected")));
                Assert.That(Icon(state).sprite, Is.SameAs(theme.FindSprite("state_check")));
                Assert.That(element.rectTransform.offsetMin, Is.EqualTo(inset), "Repeated updates cannot erode text width.");
                Assert.That(element.text, Is.EqualTo("LAND · STAGE 1"));
                Assert.That(state.text, Is.EqualTo("NEEDS RECOVERY"), "Only the presenter owns accessible state text.");
                Assert.That(portrait.sprite, Is.SameAs(protectedSprite));
                Assert.That(portrait.color, Is.EqualTo(Color.magenta));
                Assert.That(button.interactable, Is.False);
                Assert.That(button.navigation.mode, Is.EqualTo(Navigation.Mode.None));
                Assert.That(commands, Is.Zero);
                button.onClick.Invoke(); Assert.That(commands, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(button.gameObject); }
        }

        [Test]
        public void TrainingSelectionAndLockedReferenceDoNotClaimEquipment()
        {
            AevarethUiTheme theme = Theme();
            Button button = Card("TrainSkill_example");
            Child<Text>(button.transform, "Meta").text = "Water · Ranged";
            Text state = Child<Text>(button.transform, "State"); state.text = "READABLE MOVE REFERENCE";
            Child<Image>(button.transform, "Action");
            try
            {
                AevarethUiSkin.ApplyTrainingState(button, "Water", true, false, true, true, theme);
                Assert.That(Frame(button).sprite, Is.SameAs(theme.FindSprite("frame_selected")));
                Assert.That(Icon(state).sprite, Is.SameAs(theme.FindSprite("state_target")));
                AevarethUiSkin.ApplyTrainingState(button, "Water", false, true, true, true, theme);
                Assert.That(Frame(button).sprite, Is.SameAs(theme.FindSprite("frame_equipped")));
                Assert.That(Icon(state).sprite, Is.SameAs(theme.FindSprite("state_check")));
                AevarethUiSkin.ApplyTrainingState(button, "Water", false, false, false, false, theme);
                Assert.That(Frame(button).sprite, Is.SameAs(theme.FindSprite("frame_locked")));
                Assert.That(Icon(state).sprite, Is.SameAs(theme.FindSprite("state_lock")));
                Assert.That(button.interactable, Is.True, "Locked reference rows stay readable and focusable.");
                Assert.That(state.text, Is.EqualTo("READABLE MOVE REFERENCE"));
            }
            finally { Object.DestroyImmediate(button.gameObject); }
        }

        [Test]
        public void PendingBattleResultHasNoSuccessOrnamentUntilItsCommitSucceeds()
        {
            Theme();
            var root = new GameObject("Battle", typeof(RectTransform), typeof(BattleScreen));
            var result = new GameObject("Battle Result Overlay", typeof(RectTransform));
            result.transform.SetParent(root.transform, false);
            MonsterDefinition player = ScriptableObject.CreateInstance<MonsterDefinition>();
            MonsterDefinition enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            player.Id = "ui-test-player"; player.DisplayName = "Player"; player.MaxHp = 1000; player.Attack = 1000;
            enemy.Id = "ui-test-enemy"; enemy.DisplayName = "Enemy"; enemy.MaxHp = 1; enemy.Attack = 1;
            player.Defence = enemy.Defence = 0; player.CritPercent = enemy.CritPercent = 0;
            var battle = new BattleState(player, enemy, false, 0);
            battle.Attack(false);
            BattleScreen screen = root.GetComponent<BattleScreen>();
            Set(screen, "_battle", battle); Set(screen, "_resultPanel", result);
            try
            {
                Assert.That(battle.Victory, Is.True, "Exercise a real completed battle, not invented outcome flags.");
                Invoke(screen, "ApplyCommittedResultFeedback");
                Assert.That(result.transform.Find("Aevareth Outcome Ornament"), Is.Null);
                Assert.That(Get<bool>(screen, "_resultFeedbackPlayed"), Is.False);
                Set(screen, "_resolved", true);
                Invoke(screen, "ApplyCommittedResultFeedback");
                Invoke(screen, "ApplyCommittedResultFeedback");
                Assert.That(result.transform.childCount, Is.EqualTo(1));
                Image ornament = result.transform.GetChild(0).GetComponent<Image>();
                Assert.That(ornament.sprite, Is.SameAs(Theme().FindSprite("ornament_victory")));
                Assert.That(ornament.raycastTarget, Is.False);
                Assert.That(Get<bool>(screen, "_resultFeedbackPlayed"), Is.True);
                Set(screen, "_resolved", false);
                Invoke(screen, "ApplyCommittedResultFeedback");
                Assert.That(ornament.gameObject.activeSelf, Is.False, "A pending retry cannot retain a success visual.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }

        [TestCase(540f, 1200f)]
        [TestCase(768f, 1024f)]
        public void SettingsFillsPortraitSafeBoundsInsteadOfShrinkingToA1920Frame(float width, float height)
        {
            var owner = new GameObject("Settings", typeof(RectTransform), typeof(AevarethSettingsPanel));
            RectTransform safe = Child<RectTransform>(owner.transform, "Safe");
            safe.sizeDelta = new Vector2(width, height);
            RectTransform frame = Child<RectTransform>(safe, "Frame");
            var settings = owner.GetComponent<AevarethSettingsPanel>();
            Set(settings, "_safeRoot", safe); Set(settings, "_frame", frame);
            try
            {
                Invoke(settings, "ApplyLayout");
                Vector2 occupied = Vector2.Scale(frame.rect.size, frame.localScale);
                Assert.That(occupied.x, Is.EqualTo(width).Within(.01f));
                Assert.That(occupied.y, Is.EqualTo(height).Within(.01f));
                Assert.That(frame.localScale.x, Is.EqualTo(frame.localScale.y));
                Assert.That(frame.anchoredPosition, Is.EqualTo(new Vector2(width * .5f, height * .5f)));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void UnknownIconOnlyActionsKeepTheirOriginalGlyph()
        {
            AevarethUiTheme theme = Theme();
            Button button = Card("UnknownAuthoredAction");
            Image face = button.GetComponent<Image>();
            face.sprite = theme.FindSprite("state_target"); face.preserveAspect = true;
            try
            {
                AevarethUiSkin.Apply(button.transform, theme);
                Assert.That(face.sprite, Is.SameAs(theme.FindSprite("state_target")));
                Assert.That(button.transform.childCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(button.gameObject); }
        }

        [Test]
        public void PrimaryInteractionKeepsTheGoldFaceBehindItsDarkText()
        {
            AevarethUiTheme theme = Theme();
            Button button = Card("BeginJourneyButton");
            Text label = Child<Text>(button.transform, "Label"); label.text = "Continue";
            try
            {
                AevarethUiSkin.Apply(button.transform, theme);
                Assert.That(button.transition, Is.EqualTo(Selectable.Transition.ColorTint),
                    "Dark primary text must never be swapped onto the navy hover/disabled face set.");
                Assert.That(((Image)button.targetGraphic).sprite, Is.SameAs(theme.FindSprite("button_primary")));
                Assert.That(label.color, Is.EqualTo(theme.Charcoal));
                button.interactable = false;
                Assert.That(((Image)button.targetGraphic).overrideSprite, Is.SameAs(theme.FindSprite("button_primary")));
            }
            finally { Object.DestroyImmediate(button.gameObject); }
        }

        private static AevarethUiTheme Theme()
        {
            AevarethUiTheme theme = Resources.Load<AevarethUiTheme>(AevarethUiRuntime.ThemeResource);
            Assert.That(theme, Is.Not.Null, "Import the generated kit before running binding acceptance tests.");
            Assert.That(theme.FindSprite("brand_logo"), Is.Not.Null);
            return theme;
        }
        private static Button Card(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            Button button = go.GetComponent<Button>(); button.targetGraphic = go.GetComponent<Image>(); return button;
        }
        private static T Child<T>(Transform parent, string name) where T : Component
        {
            var go = typeof(T) == typeof(RectTransform) ? new GameObject(name, typeof(RectTransform)) :
                new GameObject(name, typeof(RectTransform), typeof(T));
            go.transform.SetParent(parent, false); return go.GetComponent<T>();
        }
        private static Image Icon(Text label) => label.transform.Find("Aevareth Label Icon").GetComponent<Image>();
        private static Image Frame(Button button) => button.transform.Find("Aevareth State Frame").GetComponent<Image>();
        private static void Set(object owner, string name, object value) =>
            owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, value);
        private static T Get<T>(object owner, string name) =>
            (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner);
        private static void Invoke(object owner, string name) =>
            owner.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(owner, null);
    }
}
