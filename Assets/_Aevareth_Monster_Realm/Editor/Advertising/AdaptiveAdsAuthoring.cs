using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive authoring of optional actions and the reserved banner footer in existing screen owners.</summary>
    public static partial class AdaptiveAdsAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm";
        [MenuItem("Tools/Aevareth/Ads/Author Adaptive Monetization")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            if (Application.isBatchMode && !JourneySavePaths.IsTestSession) throw new InvalidOperationException("Use scoped batch validation.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in new[] { AdsDevelopmentAuthoring.HomePath, Root + "/Scenes/World Map/World Map.unity", Root + "/Scenes/Battle/Battle.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    var roots = scene.GetRootGameObjects();
                    var home = roots.SelectMany(root => root.GetComponentsInChildren<HomeScreen>(true)).FirstOrDefault();
                    var commerce = roots.SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).FirstOrDefault();
                    if (home != null)
                    {
                        var hub = home.GetComponent<HomeHubScreen>();
                        var parent = Read<RectTransform>(hub, "_hub");
                        var offer = Add(parent, "Home Optional Ad Reward", AdRewardSurface.Home, .32f, .80f, .68f, .86f);
                        Ref(offer, "_home", home);
                        var periodic = roots.SelectMany(root => root.GetComponentsInChildren<PeriodicRewardsView>(true)).Single();
                        var claim = Read<Button>(periodic, "_claimDaily");
                        CommerceUi.Region((RectTransform)claim.transform, .06f, .30f, .55f, .374f);
                        var gift = Add(claim.transform.parent, "Periodic Optional Ad Reward", AdRewardSurface.Periodic, .59f, .30f, .94f, .374f);
                        Ref(gift, "_periodic", periodic); Ref(gift, "_home", home);
                        NormalLayout(gift, (RectTransform)claim.transform, new Vector4(.26f, .30f, .74f, .374f));
                        UpdateDebug(home.GetComponentInChildren<AdsTestPanel>(true));
                    }
                    if (commerce != null) AuthorCommerce(commerce, home);
                    var battle = roots.SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).FirstOrDefault();
                    if (battle != null)
                    {
                        var normal = Read<Button>(battle, "_returnButton");
                        CommerceUi.Region((RectTransform)normal.transform, .06f, .045f, .53f, .12f);
                        var offer = Add(normal.transform.parent, "Victory Optional Ad Reward", AdRewardSurface.Victory, .55f, .045f, .94f, .12f);
                        Ref(offer, "_battle", battle);
                        NormalLayout(offer, (RectTransform)normal.transform, new Vector4(.06f, .045f, .94f, .12f));
                    }
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("ADAPTIVE_ADS_AUTHORED: existing actions retained; optional buttons and safe banner footers saved.");
            }
            finally
            {
                if (setup.Any(scene => scene.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
        private static void AuthorCommerce(CommerceHost commerce, HomeScreen home)
        {
            var inventory = Read<InventoryShopView>(commerce, "_inventory");
            foreach (var view in new[] { inventory, inventory.DedicatedShop })
            {
                if (view == null) continue;
                var title = Read<Text>(view, "_title");
                CommerceUi.Region(title.rectTransform, .06f, .842f, .61f, .902f);
                var offer = Add(Read<RectTransform>(view, "_page"), "Menu Optional Ad Reward",
                    view == inventory ? AdRewardSurface.Inventory : AdRewardSurface.Shop, .65f, .842f, .94f, .905f);
                Ref(offer, "_commerce", commerce); Ref(offer, "_home", home);
                NormalLayout(offer, title.rectTransform, new Vector4(.10f, .842f, .90f, .902f));
            }
            var draw = Read<WayfarerDrawView>(commerce, "_drawHub");
            if (draw != null && draw.UsesHomeModal)
            {
                var normal = Read<Button>(draw, "_draw");
                CommerceUi.Region((RectTransform)normal.transform, .06f, .015f, .55f, .125f);
                var offer = Add(normal.transform.parent, "Draw Optional Ad Ticket", AdRewardSurface.Draw, .59f, .015f, .94f, .125f);
                Ref(offer, "_commerce", commerce); Ref(offer, "_draw", draw); Ref(offer, "_home", home);
                NormalLayout(offer, (RectTransform)normal.transform, new Vector4(.20f, .015f, .80f, .125f));
            }
            var banner = commerce.GetComponent<AdBannerSlot>();
            if (banner == null)
            {
                banner = commerce.gameObject.AddComponent<AdBannerSlot>();
                var overlay = Read<RectTransform>(commerce, "_overlay");
                var container = CommerceUi.Rect("Reserved Ad Banner Footer", overlay, 0, 0, 1, 0);
                container.pivot = new Vector2(.5f, 0);
                var background = container.gameObject.AddComponent<Image>(); background.color = CommerceUi.Paper; background.raycastTarget = false;
                var label = CommerceUi.Text("Mock Banner Label", container, "TEST BANNER", CommerceUiTheme.Load(), .05f, .05f, .95f, .95f, 26);
                Ref(banner, "_host", commerce); Ref(banner, "_container", container); Ref(banner, "_mockLabel", label);
                container.gameObject.SetActive(false);
            }
            Ref(commerce, "_adBanner", banner);
        }
        private static AdRewardButton Add(Transform parent, string name, AdRewardSurface surface, float left, float bottom, float right, float top)
        {
            var existing = parent.Find(name)?.GetComponent<AdRewardButton>();
            if (existing != null) return existing;
            var theme = CommerceUiTheme.Load();
            var host = CommerceUi.Rect(name, parent, left, bottom, right, top);
            var view = host.gameObject.AddComponent<AdRewardButton>();
            var button = CommerceUi.Button("Watch Ad Bonus", host, "AD", theme, 0, 0, 1, 1, null, false, 28);
            var label = button.GetComponentInChildren<Text>(true);
            CommerceUi.Region(label.rectTransform, .30f, .05f, .96f, .95f);
            var icon = CommerceUi.Art("Ad Reward Icon", button.transform, theme.Coin, .04f, .12f, .29f, .88f);
            Ref(view, "_content", button.gameObject); Ref(view, "_button", button); Ref(view, "_label", label); Ref(view, "_icon", icon);
            Ref(view, "_coin", theme.Coin); Ref(view, "_recovery", CommerceCatalog.Load().FindItem(ItemIds.VitalDraught).Icon);
            var data = new SerializedObject(view); data.FindProperty("_surface").enumValueIndex = (int)surface; data.ApplyModifiedPropertiesWithoutUndo();
            button.gameObject.SetActive(false);
            return view;
        }
        private static void UpdateDebug(AdsTestPanel panel)
        {
            if (panel == null) return;
            Read<Button>(panel, "_initializeSuite").GetComponentInChildren<Text>(true).text = "Banner in Shop";
            Read<Button>(panel, "_suite").GetComponentInChildren<Text>(true).text = "Inspect / hide banner";
            var status = Read<Text>(panel, "_status");
            status.fontSize = 22; status.resizeTextMinSize = 18; status.resizeTextMaxSize = 22;
            CommerceUi.Region(status.rectTransform, .06f, .72f, .94f, .92f);
        }
        private static void NormalLayout(AdRewardButton owner, RectTransform normal, Vector4 alone)
        {
            var data = new SerializedObject(owner);
            data.FindProperty("_normalAction").objectReferenceValue = normal;
            data.FindProperty("_normalWithAdMin").vector2Value = normal.anchorMin;
            data.FindProperty("_normalWithAdMax").vector2Value = normal.anchorMax;
            data.FindProperty("_normalAloneMin").vector2Value = new Vector2(alone.x, alone.y);
            data.FindProperty("_normalAloneMax").vector2Value = new Vector2(alone.z, alone.w);
            data.ApplyModifiedPropertiesWithoutUndo();
            CommerceUi.Region(normal, alone.x, alone.y, alone.z, alone.w);
            if (PrefabUtility.IsPartOfPrefabInstance(normal)) PrefabUtility.RecordPrefabInstancePropertyModifications(normal);
        }
        private static T Read<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object =>
            new SerializedObject(owner).FindProperty(field).objectReferenceValue as T;
        private static void Ref(UnityEngine.Object owner, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(owner); data.FindProperty(field).objectReferenceValue = value; data.ApplyModifiedPropertiesWithoutUndo();
            if (PrefabUtility.IsPartOfPrefabInstance(owner)) PrefabUtility.RecordPrefabInstancePropertyModifications(owner);
        }
    }
}
