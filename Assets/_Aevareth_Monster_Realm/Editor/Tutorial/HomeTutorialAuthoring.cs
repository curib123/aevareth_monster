using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of the Home tutorial: art import settings, the reusable arrow prefab, the authored
    /// sequence, tutorial targets, the skip confirmation, the dialogue skip action and the Settings replay button.
    /// Never runs on import, startup or Play Mode entry. Every step is a no-op when its asset already owns the bindings.
    /// </summary>
    public static class HomeTutorialAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string ArrowSpritePath = Root + "/Art/Tutorial/tutorial-wayfarer-arrow.png";
        public const string GlowSpritePath = Root + "/Art/Tutorial/tutorial-arrow-glow.png";
        public const string ArrowPrefabPath = Root + "/Prefabs/Tutorial/TutorialWayfarerArrow.prefab";
        public const string SequencePath = Root + "/Data/Tutorial/HomeTutorialSequence.asset";
        public const string HomeScenePath = Root + "/Scenes/Home/Home.unity";
        public const string DialoguePrefabPath = Root + "/Resources/Aevareth/UI/StoryDialogue.prefab";
        private const string VerdantMapPath = Root + "/Data/Adventure/Maps/verdant-reach.asset";
        private const int ArrowSortingOrder = 31000;     // above Home panels, below the story dialogue (31500)
        private static readonly Vector2 ArrowSize = new Vector2(190f, 238f), GlowSize = new Vector2(440f, 440f);
        private const int SkipDialogSortingOrder = 31200;

        [MenuItem("Tools/Aevareth/Tutorial/Author Home Tutorial")]
        public static void AuthorAll()
        {
            Require();
            ImportArt();
            var arrow = AuthorArrowPrefab();
            var sequence = AuthorSequence();
            AuthorDialoguePrefab();
            AuthorCommerceShell();
            AuthorHomeScene(arrow, sequence);
            AssetDatabase.SaveAssets();
            Debug.Log("Home tutorial authored.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeTutorialAuthoring.AuthorAllBatch</summary>
        public static void AuthorAllBatch() => AuthorAll();

        [MenuItem("Tools/Aevareth/Tutorial/Upgrade Home Guidance")]
        public static void UpgradeGuidanceBatch()
        {
            Require();
            var sequence = AuthorSequence();
            if (!sequence.Steps.SelectMany(step => step.Beats).Any(beat => beat.Context == TutorialContext.Rewards))
            {
                sequence.Steps = BuildSteps();
                EditorUtility.SetDirty(sequence);
            }
            AuthorHomeScene(AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath), sequence);
            MonsterManagementTutorialAuthoring.UpgradeGuidance();
            AssetDatabase.SaveAssets();
        }

        private static void Require()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
        }

        internal static void AuthorCodexGuidance()
        {
            var sequence = AuthorSequence();
            var codex = sequence.Steps.Single(step => step.Id == "codex");
            var revised = BuildSteps().Single(step => step.Id == codex.Id);
            foreach (var context in new[] { TutorialContext.Codex, TutorialContext.CodexDetail })
                codex.Beats.Single(beat => beat.Kind == TutorialBeatKind.Say && beat.Context == context).Lines =
                    revised.Beats.Single(beat => beat.Kind == TutorialBeatKind.Say && beat.Context == context).Lines;
            EditorUtility.SetDirty(sequence);
        }

        // ---------------------------------------------------------------- art

        public static void ImportArt()
        {
            foreach (string path in new[] { ArrowSpritePath, GlowSpritePath })
            {
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing tutorial art: " + path);
                if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                    !importer.mipmapEnabled && importer.alphaIsTransparency) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.spritePixelsPerUnit = 100f;
                importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }

        // ---------------------------------------------------------------- arrow prefab

        public static GameObject AuthorArrowPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath);
            if (existing != null && existing.GetComponent<TutorialArrowPresenter>() != null) return existing;
            var arrowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
            var glowSprite = AssetDatabase.LoadAssetAtPath<Sprite>(GlowSpritePath);
            if (arrowSprite == null || glowSprite == null) throw new InvalidOperationException("Tutorial arrow sprites are missing.");
            EnsureFolder(Root + "/Prefabs/Tutorial");

            // A root canvas cannot override sorting, so author the arrow beneath a temporary parent canvas: the prefab
            // keeps its own nested sorting override and works under any Home/World canvas.
            var scaffold = new GameObject("Scaffold", typeof(RectTransform), typeof(Canvas));
            var root = new GameObject("Tutorial Wayfarer Arrow", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(TutorialArrowPresenter));
            try
            {
                root.transform.SetParent(scaffold.transform, false);
                root.layer = 5;
                var rootRect = (RectTransform)root.transform;
                rootRect.anchorMin = Vector2.zero; rootRect.anchorMax = Vector2.one; rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;
                var canvas = root.GetComponent<Canvas>();
                canvas.overrideSorting = true; canvas.sortingOrder = ArrowSortingOrder;
                var group = root.GetComponent<CanvasGroup>();
                group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

                var anchor = NewRect("Anchor", rootRect);
                anchor.anchorMin = anchor.anchorMax = new Vector2(.5f, .5f);
                anchor.pivot = new Vector2(.5f, 0f);
                anchor.sizeDelta = ArrowSize;

                var glow = NewImage("Soft Glow", anchor, glowSprite, Color.white);
                glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(.5f, .5f);
                glow.rectTransform.sizeDelta = GlowSize;
                glow.rectTransform.anchoredPosition = Vector2.zero;

                var arrow = NewImage("Arrow", anchor, arrowSprite, Color.white);
                arrow.rectTransform.anchorMin = Vector2.zero; arrow.rectTransform.anchorMax = Vector2.one;
                arrow.rectTransform.offsetMin = arrow.rectTransform.offsetMax = Vector2.zero;
                arrow.preserveAspect = true;

                var presenter = root.GetComponent<TutorialArrowPresenter>();
                var fields = new SerializedObject(presenter);
                fields.FindProperty("_root").objectReferenceValue = rootRect;
                fields.FindProperty("_anchor").objectReferenceValue = anchor;
                fields.FindProperty("_arrow").objectReferenceValue = arrow.rectTransform;
                fields.FindProperty("_glow").objectReferenceValue = glow;
                fields.FindProperty("_group").objectReferenceValue = group;
                ApplyArrowTuning(fields);
                fields.ApplyModifiedPropertiesWithoutUndo();
                var saved = PrefabUtility.SaveAsPrefabAsset(root, ArrowPrefabPath);
                if (saved == null) throw new InvalidOperationException("The tutorial arrow prefab could not be saved.");
                return saved;
            }
            finally { Object.DestroyImmediate(scaffold); }
        }

        private static void ApplyArrowTuning(SerializedObject fields)
        {
            fields.FindProperty("_gap").floatValue = 22f;
            fields.FindProperty("_bobAmplitude").floatValue = 18f;
            fields.FindProperty("_blinkLow").floatValue = .65f;
        }

        /// <summary>Explicit, opt-in reset of the arrow's size and motion tuning to the shipped defaults.</summary>
        [MenuItem("Tools/Aevareth/Tutorial/Reset Arrow Prefab Tuning")]
        public static void ResetArrowPrefabTuning()
        {
            Require();
            var root = PrefabUtility.LoadPrefabContents(ArrowPrefabPath);
            try
            {
                var presenter = root.GetComponent<TutorialArrowPresenter>();
                if (presenter == null) throw new InvalidOperationException("The tutorial arrow prefab has no presenter.");
                var fields = new SerializedObject(presenter);
                ApplyArrowTuning(fields);
                fields.ApplyModifiedPropertiesWithoutUndo();
                ((RectTransform)root.transform.Find("Anchor")).sizeDelta = ArrowSize;
                ((RectTransform)root.transform.Find("Anchor/Soft Glow")).sizeDelta = GlowSize;
                var glow = root.transform.Find("Anchor/Soft Glow").GetComponent<Image>();
                glow.color = Color.white;
                if (PrefabUtility.SaveAsPrefabAsset(root, ArrowPrefabPath) == null)
                    throw new InvalidOperationException("The tutorial arrow prefab could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeTutorialAuthoring.ResetArrowPrefabTuningBatch</summary>
        public static void ResetArrowPrefabTuningBatch() => ResetArrowPrefabTuning();

        // ---------------------------------------------------------------- sequence

        public static HomeTutorialSequence AuthorSequence()
        {
            var existing = AssetDatabase.LoadAssetAtPath<HomeTutorialSequence>(SequencePath);
            if (existing != null) return existing;
            EnsureFolder(Root + "/Data/Tutorial");
            var sequence = ScriptableObject.CreateInstance<HomeTutorialSequence>();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(VerdantMapPath);
            if (map != null)
                foreach (var node in map.Nodes)
                    if (node != null && node.Id == "keeper") { sequence.GuidePortrait = node.Portrait; break; }
            sequence.Steps = BuildSteps();
            AssetDatabase.CreateAsset(sequence, SequencePath);
            AssetDatabase.SaveAssets();
            return sequence;
        }

        private static TutorialBeat Say(TutorialContext context, params string[] lines) =>
            new TutorialBeat { Kind = TutorialBeatKind.Say, Context = context, Lines = lines };

        private static TutorialBeat Point(TutorialContext context, string[] targets, TutorialContext expectContext = TutorialContext.Any,
            TutorialExpectation expect = TutorialExpectation.None, bool optional = false, string fallback = null, bool preferArrowFromLeft = false) =>
            new TutorialBeat { Kind = TutorialBeatKind.Point, Context = context, TargetIds = targets, ExpectContext = expectContext,
                Expect = expect, Optional = optional, FallbackLine = fallback, PreferArrowFromLeft = preferArrowFromLeft };

        private static readonly string[] LeaveCommerce = { "commerce.dockHome", "commerce.close" };

        private static TutorialStepDefinition[] BuildSteps() => new[]
        {
            new TutorialStepDefinition { Id = "welcome", Beats = new[]
            {
                Say(TutorialContext.Home,
                    "Welcome home, Wayfarer! This is your sanctuary, where you can care for your companions and prepare for the adventures ahead.",
                    "{starter} waits here between journeys. Use the Home dock to switch between your sanctuary, the Codex, and the Adventure Atlas.")
            } },
            new TutorialStepDefinition { Id = "rest", Beats = new[]
            {
                Say(TutorialContext.Home,
                    "After a tough battle, tap Sleep to help an injured companion recover HP. A fainted companion falls asleep automatically."),
                Point(TutorialContext.Home, new[] { "home.sleep" }, expect: TutorialExpectation.MonsterSleepChanged,
                    fallback: "You can use Sleep at Home when your companion is injured."),
                Say(TutorialContext.Home,
                    "Sleeping recovers HP. Your companion wakes automatically at full HP and can join your next battle.",
                    "Check their health and condition on the nameplate. A fainted companion needs full HP before it can wake.")
            } },
            new TutorialStepDefinition { Id = "wake", Applies = TutorialStepCondition.OnlyWhileMonsterSleeping, Beats = new[]
            {
                Say(TutorialContext.Home, "If Wake is available, tap it to end {starter}'s rest early."),
                Point(TutorialContext.Home, new[] { "home.sleep" }, expect: TutorialExpectation.MonsterAwake,
                    fallback: "{starter} will wake automatically at full HP.")
            } },
            new TutorialStepDefinition { Id = "codex", Beats = new[]
            {
                Say(TutorialContext.Home,
                    "Every monster has a story! Open your Codex to discover their abilities, evolution stages, and the companions you've encountered."),
                Point(TutorialContext.Home, new[] { "home.codex" }, TutorialContext.Codex,
                    fallback: "The Codex is not available right now. You can open it from the bottom bar at any time."),
                Say(TutorialContext.Codex,
                    "This is your Codex. Browse Wild and Divine discoveries, or open My Monsters for your party and reserves."),
                Point(TutorialContext.Codex, new[] { "codex.entry" }, TutorialContext.CodexDetail, optional: true),
                Say(TutorialContext.CodexDetail,
                    "The overview introduces each companion. Open Evolution to preview its forms, or visit Skills and Stats to see how it fights."),
                Point(TutorialContext.CodexDetail, new[] { "codex.detailBack" }, TutorialContext.Codex, optional: true),
                Point(TutorialContext.Codex, new[] { "codex.home" }, TutorialContext.Home)
            } },
            new TutorialStepDefinition { Id = "inventory", Beats = new[]
            {
                Say(TutorialContext.Home,
                    "Your Inventory holds the items you've collected. You can find Prism Orbs, useful supplies, and adventure rewards here."),
                Point(TutorialContext.Home, new[] { "home.bag" }, TutorialContext.Inventory,
                    fallback: "The Inventory is not available right now. You can open it from the bag icon at the top at any time."),
                Say(TutorialContext.Inventory,
                    "Every item you carry is listed with its count, and its description is one tap away. Nothing here is used up by looking.",
                    "Prism Orbs are the ones to watch."),
                Point(TutorialContext.Inventory, new[] { "inventory.prism" }, TutorialContext.InventoryDetail, optional: true),
                Say(TutorialContext.Any,
                    "Prism Orbs let you capture eligible wild monsters during battle. Weaken a wild monster first and the capture chance improves. The chance is always shown before you throw."),
                Point(TutorialContext.InventoryDetail, new[] { "commerce.closeDetail" }, TutorialContext.Inventory, optional: true),
                Point(TutorialContext.Inventory, LeaveCommerce, TutorialContext.Home)
            } },
            new TutorialStepDefinition { Id = "shop", Beats = new[]
            {
                Say(TutorialContext.Home,
                    "Need supplies for your journey? Visit the Shop to find helpful items and special monsters waiting to join your adventure."),
                Point(TutorialContext.Home, new[] { "home.shop" }, TutorialContext.Shop,
                    fallback: "The Shop is not available right now. You can open it from the top bar at any time."),
                Say(TutorialContext.Shop,
                    "Pick an item to see its effect, price and currency. You spend only when you confirm a purchase."),
                Point(TutorialContext.Shop, new[] { "shop.product" }, TutorialContext.ShopDetail, optional: true),
                Say(TutorialContext.ShopDetail,
                    "The details show what you're buying and the total cost. You can close them and keep browsing."),
                Point(TutorialContext.ShopDetail, new[] { "commerce.closeDetail" }, TutorialContext.Shop, optional: true),
                Point(TutorialContext.Shop, LeaveCommerce, TutorialContext.Home)
            } },
            new TutorialStepDefinition { Id = "continue", Beats = new[]
            {
                Say(TutorialContext.Home, "Open Rewards to check your daily gifts and the weekly chest."),
                Point(TutorialContext.Home, new[] { "home.rewards" }, TutorialContext.Rewards, optional: true, preferArrowFromLeft: true),
                Say(TutorialContext.Rewards, "Daily claims advance your weekly chest. The calendar shows what you can claim and what you've collected."),
                Point(TutorialContext.Rewards, new[] { "rewards.close" }, TutorialContext.Home, optional: true),
                Say(TutorialContext.Home, "Visit Draw to browse the prizes and see the odds before you decide."),
                Point(TutorialContext.Home, new[] { "home.draw" }, TutorialContext.Draw, optional: true),
                Say(TutorialContext.Draw, "Browse Item, Monster and Mixed Draws, plus Daily Spin and Weekly Special. Paid draws show the ticket or Crystal cost before you draw."),
                Point(TutorialContext.Draw, new[] { "draw.details" }, TutorialContext.DrawDetails, optional: true),
                Say(TutorialContext.DrawDetails, "The odds list the possible prizes for this draw. A draw reveals your result after you choose to use it."),
                Point(TutorialContext.DrawDetails, new[] { "draw.detailsBack" }, TutorialContext.Draw, optional: true),
                Point(TutorialContext.Draw, new[] { "draw.close" }, TutorialContext.Home, optional: true),
                Say(TutorialContext.Home,
                    "You're ready, Wayfarer! Continue Adventure returns to your course. Open Adventure for the Atlas and your unlocked worlds."),
                Point(TutorialContext.Home, new[] { "home.continue", "home.atlas" }, expect: TutorialExpectation.NavigationStarted,
                    fallback: "Your adventure is ready when you are. Choose Continue Adventure on Home to begin.")
            } }
        };

        // ---------------------------------------------------------------- story dialogue skip action

        public static void AuthorDialoguePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(DialoguePrefabPath);
            try
            {
                var view = root.GetComponentInChildren<StoryDialogueView>(true);
                if (view == null) throw new InvalidOperationException("The story dialogue prefab has no StoryDialogueView.");
                var fields = new SerializedObject(view);
                if (fields.FindProperty("_skipButton").objectReferenceValue != null) return;
                var panel = fields.FindProperty("_panel").objectReferenceValue as RectTransform;
                var indicator = fields.FindProperty("_indicator").objectReferenceValue as Text;
                if (panel == null) throw new InvalidOperationException("The dialogue panel is not bound.");

                var go = new GameObject("Tutorial Skip", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                go.layer = panel.gameObject.layer;
                go.transform.SetParent(panel, false);
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.sizeDelta = new Vector2(250f, 58f);
                rect.anchoredPosition = new Vector2(-22f, -14f);
                var hit = go.GetComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f); hit.raycastTarget = true;

                var labelGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                labelGo.layer = go.layer;
                labelGo.transform.SetParent(rect, false);
                var labelRect = (RectTransform)labelGo.transform;
                labelRect.anchorMin = Vector2.zero; labelRect.anchorMax = Vector2.one; labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
                var label = labelGo.GetComponent<Text>();
                label.font = indicator != null ? indicator.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.text = "Skip tutorial"; label.fontSize = 23; label.fontStyle = FontStyle.Italic;
                label.alignment = TextAnchor.MiddleRight;
                label.color = new Color(.36f, .27f, .14f, .78f);
                label.raycastTarget = false;
                label.resizeTextForBestFit = true; label.resizeTextMinSize = 14; label.resizeTextMaxSize = 23;

                var button = go.GetComponent<Button>();
                button.targetGraphic = label;
                button.transition = Selectable.Transition.ColorTint;
                var colors = button.colors;
                colors.normalColor = Color.white; colors.highlightedColor = new Color(1f, .9f, .6f); colors.pressedColor = new Color(.7f, .55f, .3f);
                colors.selectedColor = Color.white; colors.fadeDuration = .08f;
                button.colors = colors;
                var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;   // dialogue keeps keyboard focus
                go.SetActive(false);

                fields.FindProperty("_skipButton").objectReferenceValue = button;
                fields.FindProperty("_skipLabel").objectReferenceValue = label;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, DialoguePrefabPath) == null)
                    throw new InvalidOperationException("The story dialogue prefab could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---------------------------------------------------------------- commerce shell: targets + replay

        public static void AuthorCommerceShell()
        {
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                bool changed = false;
                foreach (var button in root.GetComponentsInChildren<Button>(true))
                {
                    string id = null;
                    switch (button.name)
                    {
                        case "Commerce Dock Home": id = "commerce.dockHome"; break;
                        case "Close Commerce": id = "commerce.close"; break;
                        case "Close Selection":
                        case "Close Inventory Item":
                        case "Cancel Purchase": id = "commerce.closeDetail"; break;
                    }
                    if (id != null) changed |= AddTarget(button.gameObject, id);
                }

                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                if (settings == null) throw new InvalidOperationException("The shared settings view is missing.");
                var fields = new SerializedObject(settings);
                if (fields.FindProperty("_replayTutorialButton").objectReferenceValue == null)
                {
                    var back = fields.FindProperty("_backButton").objectReferenceValue as Button;
                    if (back == null) throw new InvalidOperationException("The Help page Back button is not bound.");
                    var clone = Object.Instantiate(back.gameObject, back.transform.parent);
                    clone.name = "Replay Home Tutorial";
                    var backRect = (RectTransform)back.transform;
                    var rect = (RectTransform)clone.transform;
                    float height = backRect.anchorMax.y - backRect.anchorMin.y, gap = .012f;
                    rect.anchorMin = new Vector2(backRect.anchorMin.x, backRect.anchorMax.y + gap);
                    rect.anchorMax = new Vector2(backRect.anchorMax.x, backRect.anchorMax.y + gap + height);
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var label = clone.GetComponentInChildren<Text>(true);
                    if (label != null) label.text = "Replay Home Tutorial";
                    var replay = clone.GetComponent<Button>();
                    replay.onClick = new Button.ButtonClickedEvent();
                    // The help copy keeps its box but yields the space the new action needs.
                    var help = root.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == "Actual Journey Help");
                    if (help != null)
                    {
                        var helpRect = help.rectTransform;
                        helpRect.anchorMin = new Vector2(helpRect.anchorMin.x, rect.anchorMax.y + gap);
                        help.resizeTextForBestFit = true; help.resizeTextMinSize = 18; help.resizeTextMaxSize = Mathf.Max(help.fontSize, 22);
                    }
                    fields.FindProperty("_replayTutorialButton").objectReferenceValue = replay;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (!changed) return;
                if (PrefabUtility.SaveAsPrefabAsset(root, CommerceShellBuilder.PrefabPath) == null)
                    throw new InvalidOperationException("The commerce shell could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // ---------------------------------------------------------------- home scene

        public static void AuthorHomeScene(GameObject arrowPrefab, HomeTutorialSequence sequence)
        {
            var scene = SceneManager.GetSceneByPath(HomeScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasObject = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Home Canvas");
                if (canvasObject == null) throw new InvalidOperationException("The Home scene has no Home Canvas.");
                var canvas = canvasObject.transform;
                bool changed = false;

                // Targets on existing authored controls (no replacement navigation is created).
                changed |= AddTargetAt(canvas, "Hub Safe Area/Home Hub/Home Quick Actions/Home Sleep Toggle", "home.sleep");
                changed |= AddTargetAt(canvas, "Hub Safe Area/Hub Navigation/MonsterCodexButton", "home.codex");
                changed |= AddTargetAt(canvas, "Hub Safe Area/Home Hub/Home Quick Actions/Celestial Inventory Bag", "home.bag");
                changed |= AddTargetAt(canvas, "Hub Safe Area/Hub Header/Celestial Shop Button", "home.shop");
                changed |= AddTargetAt(canvas, "Hub Safe Area/Home Hub/ExploreButton", "home.continue");
                var rewardsView = canvas.GetComponentInChildren<PeriodicRewardsView>(true);
                var hubView = canvasObject.GetComponent<HomeHubScreen>();
                var commerceView = canvasObject.GetComponent<CommerceHost>();
                var drawView = new SerializedObject(commerceView).FindProperty("_drawHub").objectReferenceValue as WayfarerDrawView;
                changed |= AddButtonTarget(hubView, "_adventureButton", "home.atlas");
                changed |= AddButtonTarget(rewardsView, "_launcher", "home.rewards");
                changed |= AddButtonTarget(rewardsView, "_close", "rewards.close");
                changed |= AddButtonTarget(commerceView, "_homeDrawButton", "home.draw");
                changed |= AddButtonTarget(drawView, "_details", "draw.details");
                changed |= AddButtonTarget(drawView, "_detailsBack", "draw.detailsBack");
                changed |= AddButtonTarget(drawView, "_back", "draw.close");
                // The Codex leaves through its own dock: the Home destination (the old close button is retired in the Gilded UI).
                changed |= AddTargetAt(canvas, "Monster Codex Screen/Codex Portrait/Codex Library/Celestial Codex Navigation/Codex HomeButton", "codex.home");
                changed |= AddTargetAt(canvas, "Monster Codex Screen/Codex Portrait/Codex Details/CodexDetailBack", "codex.detailBack");
                changed |= AddTargetAt(canvas, "Monster Codex Screen/Codex Portrait/Codex Details/CodexBackArtButton", "codex.detailBack");

                if (canvas.GetComponentInChildren<HomeTutorialController>(true) == null)
                {
                    var home = canvasObject.GetComponent<HomeScreen>();
                    var commerce = canvasObject.GetComponent<CommerceHost>();
                    var codex = canvas.Find("Monster Codex Screen")?.GetComponent<MonsterCodexView>();
                    var story = canvas.Find("StoryDialogue")?.GetComponent<StoryDialogueView>();
                    if (home == null || commerce == null || codex == null || story == null)
                        throw new InvalidOperationException("The Home scene is missing HomeScreen, CommerceHost, the Codex or the story dialogue.");

                    var arrow = (GameObject)PrefabUtility.InstantiatePrefab(arrowPrefab, canvas);
                    arrow.name = "Tutorial Wayfarer Arrow";
                    arrow.SetActive(false);

                    var skip = BuildSkipDialog(canvas);

                    var host = new GameObject("Home Tutorial", typeof(RectTransform), typeof(HomeTutorialController), typeof(TutorialDialogueAdapter));
                    host.layer = canvasObject.layer;
                    host.transform.SetParent(canvas, false);
                    var hostRect = (RectTransform)host.transform;
                    hostRect.anchorMin = Vector2.zero; hostRect.anchorMax = Vector2.one; hostRect.offsetMin = hostRect.offsetMax = Vector2.zero;
                    host.SetActive(true);

                    var adapter = host.GetComponent<TutorialDialogueAdapter>();
                    var adapterFields = new SerializedObject(adapter);
                    adapterFields.FindProperty("_dialogue").objectReferenceValue = story;
                    adapterFields.ApplyModifiedPropertiesWithoutUndo();

                    var controller = host.GetComponent<HomeTutorialController>();
                    var fields = new SerializedObject(controller);
                    fields.FindProperty("_sequence").objectReferenceValue = sequence;
                    fields.FindProperty("_dialogue").objectReferenceValue = adapter;
                    fields.FindProperty("_arrow").objectReferenceValue = arrow.GetComponent<TutorialArrowPresenter>();
                    fields.FindProperty("_home").objectReferenceValue = home;
                    fields.FindProperty("_commerce").objectReferenceValue = commerce;
                    fields.FindProperty("_codex").objectReferenceValue = codex;
                    fields.FindProperty("_skipDialog").objectReferenceValue = skip;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }

                if (!changed) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Home scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        internal static SaveDialog BuildSkipDialog(Transform canvas)
        {
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The commerce theme is missing.");
            var dialog = SaveDialog.Author(canvas, new SaveDialog.AuthorStyle
            {
                Panel = theme.Paper, PrimaryButton = theme.Primary, SecondaryButton = null, Heading = theme.Heading, Body = theme.Body,
                PanelColor = CommerceUi.Paper, Ink = CommerceUi.Ink, PrimaryFace = CommerceUi.Ink, PrimaryInk = new Color(.96f, .89f, .68f),
                SecondaryFace = new Color(.9f, .85f, .72f), Border = CommerceUi.Gold,
                // A warm parchment veil, never a black full-screen overlay.
                Dim = new Color(.36f, .27f, .14f, .45f),
                PanelMin = new Vector2(.08f, .34f), PanelMax = new Vector2(.92f, .66f)
            });
            dialog.name = "Tutorial Skip Dialog";
            foreach (var label in dialog.GetComponentsInChildren<Text>(true))
                if (label.name == "Label" && label.transform.parent.name != "Primary Action") label.color = CommerceUi.Ink;
            var nested = dialog.gameObject.AddComponent<Canvas>();
            nested.sortingOrder = SkipDialogSortingOrder;
            // The Canvas setter is ignored while the dialog is inactive and not yet nested, which left it under the Battle monsters.
            var nestedFields = new SerializedObject(nested);
            nestedFields.FindProperty("m_OverrideSorting").boolValue = true;
            nestedFields.ApplyModifiedPropertiesWithoutUndo();
            dialog.gameObject.AddComponent<GraphicRaycaster>();
            return dialog;
        }

        // ---------------------------------------------------------------- helpers

        private static bool AddTargetAt(Transform canvas, string path, string id)
        {
            var found = canvas.Find(path);
            if (found == null) throw new InvalidOperationException("The Home scene is missing '" + path + "'.");
            return AddTarget(found.gameObject, id);
        }

        private static bool AddTarget(GameObject go, string id)
        {
            foreach (var existing in go.GetComponents<TutorialTarget>())
                if (existing.Id == id) return false;
            var target = go.AddComponent<TutorialTarget>();
            var fields = new SerializedObject(target);
            fields.FindProperty("_id").stringValue = id;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static bool AddButtonTarget(Component owner, string field, string id)
        {
            var button = owner != null ? new SerializedObject(owner).FindProperty(field)?.objectReferenceValue as Button : null;
            if (button == null) throw new InvalidOperationException("Missing Home tutorial button " + id + ".");
            return AddTarget(button.gameObject, id);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var rect = NewRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return image;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
