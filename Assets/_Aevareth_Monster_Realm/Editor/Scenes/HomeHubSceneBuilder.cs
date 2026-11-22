using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Replaces the old Home composition; author only in a disposable project.</summary>
    public static class HomeHubSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly Color Ink = new Color(.025f, .075f, .11f);
        private static readonly Color Paper = new Color(.97f, .95f, .89f);
        private static readonly Color Gold = new Color(.91f, .77f, .47f);
        private static AevarethUiTheme Theme => AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "/Resources/Aevareth/UI/AevarethUiTheme.asset");

        public static void BuildAndRender()
        {
            string output = System.Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new System.InvalidOperationException("Set a preview directory outside Assets.");
            output = System.IO.Path.GetFullPath(output);
            string assets = System.IO.Path.GetFullPath(Application.dataPath) + System.IO.Path.DirectorySeparatorChar;
            if ((output + System.IO.Path.DirectorySeparatorChar).StartsWith(assets, System.StringComparison.OrdinalIgnoreCase))
                throw new System.InvalidOperationException("Previews must be outside Assets.");
            System.IO.Directory.CreateDirectory(output);
            HomeSceneBuilder.Build();
            var previous = UnityEditor.SceneManagement.EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(Root + "/Scenes/Home/Home.unity");
                Canvas canvas = scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<Canvas>()).Single();
                var hub = canvas.GetComponent<HomeHubScreen>();
                foreach (var size in new[] { (1080,1920,"portrait"), (1080,2400,"tall"), (1536,2048,"tablet"), (1920,1080,"editor-wide") })
                    RenderPreview(canvas, canvas.worldCamera, size.Item1, size.Item2, System.IO.Path.Combine(output, "home-" + size.Item3 + ".png"), hub.ApplyLayout);
                hub.ShowSanctuary();
                RenderPreview(canvas, canvas.worldCamera, 1080, 1920, System.IO.Path.Combine(output, "sanctuary-portrait.png"), hub.ApplyLayout);
                RenderPreview(canvas, canvas.worldCamera, 1920, 1080, System.IO.Path.Combine(output, "sanctuary-wide.png"), hub.ApplyLayout);
            }
            finally { RestoreScenes(previous); }
        }

        internal static void Upgrade(Canvas canvas, MonsterDefinition[] catalog, Font heading)
        {
            var root = (RectTransform)canvas.transform;
            var home = canvas.GetComponent<HomeScreen>();
            var farm = canvas.GetComponent<SanctuaryScreen>();
            var fields = new SerializedObject(home);
            var farmFields = new SerializedObject(farm);
            T Read<T>(string name) where T : Object => fields.FindProperty(name).objectReferenceValue as T;
            var portrait = Read<Image>("_starterPortrait");
            var character = Read<Image>("_characterPortrait");
            var playerName = Read<Text>("_characterName");
            var monsterName = Read<Text>("_starterName");
            var edit = Read<Button>("_editPartyButton");
            var companions = Read<Button>("_companionsButton");
            var explore = Read<Button>("_exploreButton");
            var title = Read<Button>("_returnToTitleButton");
            var codex = Read<Button>("_codexButton");
            var error = Read<Text>("_errorLabel");
            RectTransform farmRoot = root.Find("Lanternroot Farm") as RectTransform;

            RectTransform safe = CreateRect("Hub Safe Area", root);
            safe.SetSiblingIndex(farmRoot.GetSiblingIndex() + 1);
            RectTransform hubRoot = CreateRect("Home Hub", safe); Stretch(hubRoot);
            EnsureFolder(Root + "/Art/UI/Home");
            Image backdrop = CreateImage("Realm Terrace", hubRoot, ImportSprite(Root + "/Art/UI/Home/realm-terrace.png"));
            backdrop.raycastTarget = false;
            Image lowerShade = CreateImage("Hub Lower Shade", hubRoot, Theme.FindSprite("readability_gradient"));
            Stretch(lowerShade.rectTransform); lowerShade.raycastTarget = false; lowerShade.color = new Color(.03f, .08f, .12f, .34f);
            Image shadow = CreateImage("Companion Ground Shadow", hubRoot, AdventureUiBuilder.Circle);
            shadow.color = new Color(.015f, .035f, .07f, .23f); shadow.raycastTarget = false;
            portrait.transform.SetParent(hubRoot, false);
            var active = catalog.FirstOrDefault(monster => monster.Id == "leafkit");
            portrait.sprite = active != null ? active.Front : portrait.sprite;
            Text eyebrow = Label("Hub Eyebrow", hubRoot, "YOUR COMPANION", 26);
            eyebrow.color = Paper; eyebrow.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -2);
            Image nameplate = Surface("Companion Nameplate", hubRoot, "tooltip");
            monsterName.transform.SetParent(nameplate.transform, false);
            Format(monsterName, 43, heading); Region(monsterName.rectTransform, .06f, .51f, .94f, .94f);
            Text meta = Label("Companion Condition", nameplate.transform, "Lv. 1  ·  Grass", 25);
            Region(meta.rectTransform, .05f, .23f, .95f, .51f);
            Image track = CreateImage("Hub Health Track", nameplate.transform, null);
            Region(track.rectTransform, .09f, .10f, .91f, .15f); track.color = new Color(.03f, .08f, .10f); track.raycastTarget = false;
            Image fill = CreateImage("Hub Health Fill", track.transform, null); Stretch(fill.rectTransform);
            fill.color = new Color(.37f, .84f, .68f); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 1f; fill.raycastTarget = false;

            RectTransform header = CreateRect("Hub Header", safe);
            ResetButton(edit, header, string.Empty, "card_inset"); Region((RectTransform)edit.transform, 0f, .04f, .50f, .96f);
            character.transform.SetParent(edit.transform, false); Region(character.rectTransform, .025f, .10f, .25f, .90f); character.preserveAspect = true; character.raycastTarget = false;
            playerName.transform.SetParent(edit.transform, false); Format(playerName, 32); playerName.alignment = TextAnchor.MiddleLeft;
            Region(playerName.rectTransform, .28f, .39f, .96f, .88f);
            Text account = Label("Player Caption", edit.transform, "ADVENTURER", 20); account.color = Gold; account.alignment = TextAnchor.MiddleLeft;
            Region(account.rectTransform, .28f, .12f, .96f, .39f);
            Image coinsPanel = Surface("Coins", header, "card_inset"); Region(coinsPanel.rectTransform, .52f, .14f, .84f, .86f);
            Image coinIcon = CreateImage("Coin Icon", coinsPanel.transform, Theme.FindSprite("item_currency"));
            Region(coinIcon.rectTransform, .04f, .18f, .25f, .82f); coinIcon.preserveAspect = true; coinIcon.raycastTarget = false;
            Text coins = Label("Coin Balance", coinsPanel.transform, "0", 30); Region(coins.rectTransform, .28f, .28f, .94f, .80f);
            Text coinsCaption = Label("Coin Caption", coinsPanel.transform, "COINS", 17); coinsCaption.color = Gold; Region(coinsCaption.rectTransform, .28f, .06f, .94f, .34f);
            RectTransform settings = CreateRect("Settings Launch Slot", header); Region(settings, .86f, .04f, 1f, .96f);
            Button gear = NewButton("PresentationSettingsButton", settings);
            ResetButton(gear, settings, "Settings", "button_secondary"); Stretch((RectTransform)gear.transform);
            Text gearCaption = gear.GetComponentInChildren<Text>(); Format(gearCaption, 20); Region(gearCaption.rectTransform, .02f, .05f, .98f, .32f);
            Image gearIcon = CreateImage("Settings Icon", gear.transform, Theme.FindSprite("nav_settings"));
            Region(gearIcon.rectTransform, .25f, .40f, .75f, .85f); gearIcon.color = Gold; gearIcon.preserveAspect = true; gearIcon.raycastTarget = false;

            Image quest = Surface("Hub Journal", hubRoot, "card");
            Text questHeading = Label("Journal Heading", quest.transform, "YOUR NEXT CHAPTER", 22); questHeading.color = Gold; questHeading.alignment = TextAnchor.MiddleLeft;
            Region(questHeading.rectTransform, .08f, .72f, .92f, .94f);
            Text objective = Label("Hub Objective", quest.transform, CampaignJournal.Objective(null), 31);
            objective.alignment = TextAnchor.MiddleLeft; Region(objective.rectTransform, .08f, .10f, .92f, .70f);
            ResetButton(explore, hubRoot, "CONTINUE ADVENTURE", "button_primary");
            AddIcon(explore, "nav_map", .09f, .50f, 64f, Ink);
            Text action = explore.GetComponentInChildren<Text>(); Format(action, 32); action.color = Ink; Region(action.rectTransform, .17f, .08f, .92f, .92f);
            error.transform.SetParent(hubRoot, false); Format(error, 22); error.color = new Color(1f, .85f, .66f);
            ResetButton(title, hubRoot, "TITLE", "button_secondary"); Format(title.GetComponentInChildren<Text>(), 21);

            Image dock = Surface("Hub Navigation", safe, "footer");
            Button homeButton = NewButton("HomeButton", dock.transform);
            Button adventure = NewButton("AdventureDockButton", dock.transform);
            Button sanctuary = NewButton("SanctuaryButton", dock.transform);
            Button[] destinations = { homeButton, companions, adventure, sanctuary, codex };
            string[] captions = { "Home", "Companions", "Adventure", "Sanctuary", "Codex" };
            string[] icons = { "nav_home", "nav_team", "nav_map", "nav_heal", "nav_codex" };
            for (int i = 0; i < destinations.Length; i++)
            {
                var button = destinations[i];
                ResetButton(button, dock.transform, captions[i], i == 2 ? "button_primary" : null);
                Region((RectTransform)button.transform, i / 5f, .07f, (i + 1f) / 5f, .95f);
                ((RectTransform)button.transform).offsetMin += new Vector2(8f, 0);
                ((RectTransform)button.transform).offsetMax -= new Vector2(8f, 0);
                Text label = button.GetComponentInChildren<Text>(); Format(label, 23); label.color = i == 2 ? Ink : Paper;
                Region(label.rectTransform, .02f, .07f, .98f, .34f);
                AddIcon(button, icons[i], .5f, .65f, 64f, i == 2 ? Ink : Gold);
                Image marker = CreateImage("Active Destination", button.transform, null);
                Region(marker.rectTransform, .15f, .01f, .85f, .035f); marker.color = Gold; marker.raycastTarget = false; marker.gameObject.SetActive(false);
            }

            fields.FindProperty("_identityLabel").objectReferenceValue = null;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var presenter = canvas.gameObject.AddComponent<HomeHubScreen>();
            var so = new SerializedObject(presenter);
            Set(so, "_home", home); Set(so, "_farm", farm); Set(so, "_safeRoot", safe); Set(so, "_hub", hubRoot); Set(so, "_farmRoot", farmRoot);
            Set(so, "_header", header); Set(so, "_dock", dock.rectTransform); Set(so, "_background", backdrop.rectTransform); Set(so, "_settingsSlot", settings);
            Set(so, "_eyebrow", eyebrow.rectTransform); Set(so, "_nameplate", nameplate.rectTransform); Set(so, "_quest", quest.rectTransform); Set(so, "_error", error.rectTransform);
            Set(so, "_titleButton", title.transform); Set(so, "_homeButton", homeButton); Set(so, "_sanctuaryButton", sanctuary); Set(so, "_adventureButton", adventure); Set(so, "_continueButton", explore);
            Set(so, "_hero", portrait); Set(so, "_hpFill", fill); Set(so, "_shadow", shadow); Set(so, "_coins", coins); Set(so, "_heroMeta", meta); Set(so, "_objective", objective);
            SanctuaryUi.Array(so, "_chrome", destinations.Concat(new[] { edit, explore, title, gear }).ToArray());
            CopyArray(farmFields.FindProperty("_sprites"), so.FindProperty("_sprites"));
            CopyArray(farmFields.FindProperty("_visibleRects"), so.FindProperty("_visibleRects"));
            so.ApplyModifiedPropertiesWithoutUndo();
            foreach (string obsolete in new[] { "Safe Area", "Home Realm", "Atmosphere", "Readability", "Sanctuary Canvas Tone" })
            {
                Transform child = root.Find(obsolete);
                if (child != null) Object.DestroyImmediate(child.gameObject);
            }
            presenter.ShowHome();
            Canvas.ForceUpdateCanvases(); presenter.ApplyLayout(); farm.ApplyLayout();
            presenter.RefreshParty(new WorldSession(), active);
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.firstSelectedGameObject = explore.gameObject;
        }
        private static void CopyArray(SerializedProperty source, SerializedProperty target)
        {
            target.arraySize = source.arraySize;
            for (int i = 0; i < source.arraySize; i++)
            {
                var from = source.GetArrayElementAtIndex(i); var to = target.GetArrayElementAtIndex(i);
                if (from.propertyType == SerializedPropertyType.Rect) to.rectValue = from.rectValue;
                else to.objectReferenceValue = from.objectReferenceValue;
            }
        }
        private static void Set(SerializedObject so, string name, Object value) => so.FindProperty(name).objectReferenceValue = value;
        private static void Region(RectTransform rect, float l, float b, float r, float t) => SanctuaryUi.Region(rect, l, b, r, t);
        private static Image Surface(string name, Transform parent, string sprite)
        {
            Image image = CreateImage(name, parent, Theme.FindSprite(sprite)); image.type = Image.Type.Sliced; image.raycastTarget = false; return image;
        }
        private static Text Label(string name, Transform parent, string caption, int size)
        {
            Text label = CreateText(name, parent, caption, size, FontStyle.Normal); Format(label, size); return label;
        }
        private static void Format(Text label, int size, Font heading = null)
        {
            label.font = heading != null ? heading : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size; label.color = Paper; label.raycastTarget = false; label.alignment = TextAnchor.MiddleCenter;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = Mathf.Max(17, size - 5); label.resizeTextMaxSize = size;
        }
        private static Button NewButton(string name, Transform parent) => CreateImage(name, parent, null).gameObject.AddComponent<Button>();
        private static void ResetButton(Button button, Transform parent, string caption, string surface)
        {
            button.transform.SetParent(parent, false);
            foreach (Transform child in button.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            Image face = button.GetComponent<Image>(); face.enabled = true; face.sprite = surface == null ? null : Theme.FindSprite(surface);
            face.type = Image.Type.Sliced; face.color = surface == null ? new Color(.08f, .14f, .18f, .12f) : Color.white;
            face.raycastTarget = true; face.preserveAspect = false; button.targetGraphic = face; button.transition = Selectable.Transition.ColorTint;
            var colors = ColorBlock.defaultColorBlock; colors.highlightedColor = colors.selectedColor = new Color(1f, .94f, .78f); colors.pressedColor = new Color(.72f, .83f, .85f); button.colors = colors;
            var label = Label("Label", button.transform, caption, 27); Stretch(label.rectTransform);
        }
        private static void AddIcon(Button button, string sprite, float x, float y, float size, Color color)
        {
            RectTransform slot = CreateRect("Navigation Icon", button.transform); slot.anchorMin = slot.anchorMax = new Vector2(x, y); slot.anchoredPosition = Vector2.zero; slot.sizeDelta = Vector2.one * size;
            Image icon = CreateImage("Aevareth Icon", slot, Theme.FindSprite(sprite)); Stretch(icon.rectTransform); icon.preserveAspect = true; icon.color = color; icon.raycastTarget = false;
        }
    }
}
