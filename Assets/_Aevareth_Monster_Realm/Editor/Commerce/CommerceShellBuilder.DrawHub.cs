using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class CommerceShellBuilder
    {
        /// <summary>Adds the reward glow behind the saved draw reveal once; reruns leave a bound glow untouched.</summary>
        [MenuItem("Tools/Aevareth/Commerce/Author Draw Reward Reveal")]
        public static void AuthorDrawRewardReveal()
        {
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a clean batch Editor with AEVARETH_TEST_SESSION.");
            var theme = CommerceUiTheme.Load();
            if (theme == null || theme.Circle == null) throw new InvalidOperationException("The existing Commerce theme circle is required.");
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = prefab.GetComponentInChildren<WayfarerDrawView>(true);
                if (view == null) throw new InvalidOperationException("Author the Draw Hub before its reward reveal.");
                var settings = new SerializedObject(view);
                if (settings.FindProperty("_revealGlow").objectReferenceValue != null) return;
                var sealedReward = ((GameObject)settings.FindProperty("_sealedReward").objectReferenceValue).transform;
                var card = sealedReward.parent;
                // Behind both the sealed medallion and the revealed artwork, never blocking either control.
                var glow = CommerceUi.Art("Draw Reveal Glow", card, theme.Circle, .14f, .32f, .86f, .86f);
                glow.preserveAspect = true;
                glow.raycastTarget = false;
                glow.color = Color.clear;
                glow.enabled = false;
                glow.transform.SetSiblingIndex(sealedReward.GetSiblingIndex());
                Set(settings, "_revealGlow", glow);
                settings.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) == null)
                    throw new InvalidOperationException("The shared Commerce shell could not be saved.");
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }

        [MenuItem("Tools/Aevareth/Commerce/Author Draw Hub")]
        public static void AuthorDrawHub()
        {
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a clean batch Editor with AEVARETH_TEST_SESSION.");
            var theme = CommerceUiTheme.Load();
            if (theme == null) throw new InvalidOperationException("The existing Commerce theme is required.");
            var prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                if (prefab.GetComponentInChildren<WayfarerDrawView>(true) == null)
                {
                    var frame = prefab.transform.Find("Commerce Portrait");
                    var shop = prefab.GetComponentsInChildren<InventoryShopView>(true)
                        .Single(view => view.DedicatedShop != null).DedicatedShop;
                    var page = (RectTransform)new SerializedObject(shop).FindProperty("_page").objectReferenceValue;
                    if (frame == null || page == null || !shop.UsesUnifiedShop)
                        throw new InvalidOperationException("The Draw Hub needs the saved dedicated Shop and Commerce portrait frame.");
                    BuildDrawHub(frame, page, theme);
                    if (PrefabUtility.SaveAsPrefabAsset(prefab, PrefabPath) == null)
                        throw new InvalidOperationException("The shared Commerce shell could not be saved.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }

            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string name in new[] { "Home/Home", "World Map/World Map" })
                {
                    var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + name + ".unity");
                    var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
                    var drawHub = host.GetComponentsInChildren<WayfarerDrawView>(true).Single();
                    var fields = new SerializedObject(host);
                    if (fields.FindProperty("_drawHub").objectReferenceValue == drawHub) continue;
                    Set(fields, "_drawHub", drawHub);
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("The saved Draw Hub binding could not be written to " + name);
                }
            }
            finally
            {
                if (previous.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static void BuildDrawHub(Transform frame, Transform shopPage, CommerceUiTheme theme)
        {
            var entry = CommerceUi.Button("Open Draw Hub", shopPage, "Draw Hub", theme,
                .68f, .846f, .94f, .908f, null);
            var panel = CommerceUi.Surface("Draw Hub", frame, theme, .035f, .112f, .965f, .902f).transform;
            var view = panel.gameObject.AddComponent<WayfarerDrawView>();
            var settings = new SerializedObject(view);
            Set(settings, "_shopEntry", entry);
            Set(settings, "_back", CommerceUi.Button("Draw Hub Back to Shop", panel, "Shop", theme,
                .055f, .919f, .223f, .975f, null, false, 31));
            CommerceUi.Text("Draw Hub Title", panel, "DRAW HUB", theme, .235f, .913f, .86f, .982f, 53, true);

            string[] tabs = { "Item Draws", "Monster Draws", "Mixed Draws", "Free Daily Spin", "Weekly Special Draw" };
            var modes = settings.FindProperty("_modes");
            var indicators = settings.FindProperty("_modeIndicators");
            modes.arraySize = indicators.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool paid = i < 3;
                float span = paid ? .299f : .45f;
                float left = .051f + (paid ? i : i - 3) * span;
                float bottom = paid ? .823f : .741f;
                var button = CommerceUi.Button("Draw Mode " + tabs[i], panel, tabs[i], theme,
                    left, bottom, left + span - .014f, bottom + .069f, null, false, 32);
                var indicator = CommerceUi.Rect("Selected Draw Mode", button.transform, .08f, .035f, .92f, .085f)
                    .gameObject.AddComponent<Image>();
                indicator.color = CommerceUi.Gold;
                indicator.raycastTarget = false;
                indicator.gameObject.SetActive(i == 0);
                modes.GetArrayElementAtIndex(i).objectReferenceValue = button;
                indicators.GetArrayElementAtIndex(i).objectReferenceValue = indicator.gameObject;
            }

            var oddsPanel = CommerceUi.Surface("Draw Odds Panel", panel, theme, .053f, .327f, .947f, .714f).transform;
            CommerceUi.Text("Draw Odds Heading", oddsPanel, "REWARD ODDS", theme, .07f, .808f, .93f, .971f, 36, true);
            var odds = CommerceUi.Text("Draw Odds", oddsPanel, string.Empty, theme, .09f, .201f, .91f, .812f, 35);
            odds.alignment = TextAnchor.MiddleLeft;
            Set(settings, "_odds", odds);
            Set(settings, "_minimumReward", CommerceUi.Text("Draw Minimum Reward", oddsPanel, string.Empty, theme,
                .065f, .034f, .935f, .205f, 27));

            var payment = CommerceUi.Rect("Draw Payment Choices", panel, .055f, .241f, .945f, .315f);
            var tickets = CommerceUi.Button("Use Draw Tickets", payment, "Tickets", theme, 0f, 0f, .49f, 1f, null, false, 33);
            var crystals = CommerceUi.Button("Use Draw Crystals", payment, "Crystals", theme, .51f, 0f, 1f, 1f, null, false, 33);
            Set(settings, "_paymentControls", payment.gameObject);
            Set(settings, "_useTicket", tickets);
            Set(settings, "_useCrystals", crystals);
            Set(settings, "_tickets", tickets.GetComponentInChildren<Text>(true));
            Set(settings, "_crystals", crystals.GetComponentInChildren<Text>(true));
            Set(settings, "_status", CommerceUi.Text("Draw Status", panel, string.Empty, theme,
                .08f, .139f, .92f, .229f, 30));
            var draw = CommerceUi.Button("Confirm Draw", panel, "Draw", theme, .16f, .045f, .84f, .13f, null, true, 41);
            Set(settings, "_draw", draw);
            Set(settings, "_drawLabel", draw.GetComponentInChildren<Text>(true));
            BuildDrawResult(frame, settings, theme);
            settings.ApplyModifiedPropertiesWithoutUndo();
            panel.gameObject.SetActive(false);
        }

        private static void BuildDrawResult(Transform frame, SerializedObject settings, CommerceUiTheme theme)
        {
            var dim = CommerceUi.Rect("Draw Result Overlay", frame).gameObject.AddComponent<Image>();
            dim.color = new Color(.025f, .04f, .06f, .88f);
            var card = CommerceUi.Surface("Draw Result Card", dim.transform, theme, .062f, .198f, .938f, .817f).transform;
            CommerceUi.Text("Draw Result Title", card, "DRAW RESULT", theme, .07f, .846f, .93f, .973f, 48, true);
            var waiting = CommerceUi.Rect("Sealed Draw Reward", card, .067f, .205f, .933f, .855f);
            var seal = CommerceUi.Rect("Draw Reward Seal", waiting, .237f, .16f, .763f, .86f);
            var medallion = CommerceUi.Art("Draw Seal Medallion", seal, theme.Circle, 0f, 0f, 1f, 1f);
            medallion.color = CommerceUi.Ink;
            CommerceUi.Art("Draw Seal Crest", seal, theme.Crystal ?? theme.Bag, .217f, .217f, .783f, .783f);
            Set(settings, "_sealedReward", waiting.gameObject);
            Set(settings, "_sealMotion", seal);
            var revealed = CommerceUi.Rect("Revealed Draw Reward", card, .06f, .209f, .94f, .856f);
            var group = revealed.gameObject.AddComponent<CanvasGroup>();
            Set(settings, "_revealedReward", revealed.gameObject);
            Set(settings, "_rewardFade", group);
            Set(settings, "_rewardArt", CommerceUi.Art("Draw Reward Artwork", revealed, null, .165f, .295f, .835f, .985f));
            Set(settings, "_rewardText", CommerceUi.Text("Draw Reward Text", revealed, string.Empty, theme,
                .05f, .007f, .95f, .324f, 35, true));
            Set(settings, "_skip", CommerceUi.Button("Skip Draw Reveal", card, "Skip Reveal", theme,
                .204f, .062f, .796f, .178f, null, false, 36));
            Set(settings, "_done", CommerceUi.Button("Close Draw Result", card, "Continue", theme,
                .204f, .062f, .796f, .178f, null, true, 36));
            Set(settings, "_result", dim.gameObject);
            dim.gameObject.SetActive(false);
        }
    }
}
