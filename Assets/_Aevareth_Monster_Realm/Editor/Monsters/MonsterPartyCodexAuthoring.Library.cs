using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class MonsterPartyCodexAuthoring
    {
        internal static bool AuthorLibraryPresentation(SerializedObject data)
        {
            if (data.FindProperty("_gridFade").objectReferenceValue != null) return false;
            var view = (MonsterCodexView)data.targetObject;
            var library = view.LibraryRoot;
            var theme = CommerceUiTheme.Load();
            var layout = new SerializedObject(library.GetComponent<GildedLayout>());
            T Bound<T>(string field) where T : UnityEngine.Object =>
                (T)data.FindProperty(field).objectReferenceValue ?? throw new InvalidOperationException("Missing Codex binding " + field);

            void Place(RectTransform target, Rect reference)
            {
                var targets = layout.FindProperty("_targets");
                var placements = layout.FindProperty("_placements");
                int slot = 0;
                while (slot < targets.arraySize && targets.GetArrayElementAtIndex(slot).objectReferenceValue != target) slot++;
                if (slot == targets.arraySize) { targets.arraySize++; placements.arraySize++; }
                targets.GetArrayElementAtIndex(slot).objectReferenceValue = target;
                placements.GetArrayElementAtIndex(slot).rectValue = reference;
            }

            var title = library.Find("CodexTitle").GetComponent<Text>();
            BattleHudArtworkAuthoring.ResultText(title, theme.Heading, 52, TextAnchor.MiddleLeft);
            title.color = CommerceUi.Title;
            Place(title.rectTransform, new Rect(164, 158, 348, 77));
            library.Find("Gilded Codex Divider").gameObject.SetActive(false);
            var back = Bound<Button>("_close");
            back.gameObject.SetActive(true);
            Place((RectTransform)back.transform, new Rect(48, 155, 100, 85));
            var progress = Bound<Text>("_progress");
            CommerceShellBuilder.Body(progress, theme, 27, CommerceUi.Ink);
            progress.alignment = TextAnchor.MiddleRight;
            Place(progress.rectTransform, new Rect(489, 162, 393, 54));
            var track = (RectTransform)Bound<RectTransform>("_progressFill").parent;
            track.gameObject.SetActive(true);
            track.GetComponent<Image>().color = CommerceUi.Track;
            Bound<RectTransform>("_progressFill").GetComponent<Image>().color = CommerceUi.Progress;
            Place(track, new Rect(682, 218, 200, 4));

            var tabs = Bound<RectTransform>("_partyLibraryTabs");
            Place(tabs, new Rect(47, 246, 847, 85));
            var markers = data.FindProperty("_libraryTabIndicators");
            markers.arraySize = 3;
            var buttons = new[] { Bound<Button>("_allMonstersTab"), Bound<Button>("_ownedMonstersTab"), Bound<Button>("_divineMonstersTab") };
            for (int i = 0; i < buttons.Length; i++)
            {
                var tab = buttons[i];
                CommerceUi.Region((RectTransform)tab.transform, i / 3f, 0f, (i + 1) / 3f, 1f);
                tab.GetComponent<Image>().color = Color.clear;
                tab.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
                var label = tab.GetComponentInChildren<Text>(true);
                label.text = i == 0 ? "Wild" : i == 1 ? "My Monsters" : "Divine";
                BattleHudArtworkAuthoring.ResultText(label, theme.Heading, 32, TextAnchor.MiddleCenter);
                tab.targetGraphic = label;
                var colors = ColorBlock.defaultColorBlock;
                colors.selectedColor = colors.highlightedColor = CommerceUi.Gold;
                colors.disabledColor = Color.white;
                tab.colors = colors;
                var marker = BattleHudArtworkAuthoring.ResultRule("Selected Library Tab", tab.transform, .13f, .055f, .87f, CommerceUi.Gold, 5f);
                marker.gameObject.SetActive(i == 0);
                markers.GetArrayElementAtIndex(i).objectReferenceValue = marker;
                CommerceShellBuilder.Feedback(tab);
            }

            var search = Bound<InputField>("_search");
            search.gameObject.SetActive(true);
            var searchFace = search.GetComponent<Image>();
            searchFace.sprite = theme.Paper;
            searchFace.color = Color.white;
            searchFace.type = Image.Type.Simple;
            search.transform.Find("Gilded Ornament")?.gameObject.SetActive(false);
            search.customCaretColor = true;
            search.caretColor = CommerceUi.Ink;
            foreach (var text in search.GetComponentsInChildren<Text>(true))
                CommerceUi.Region(text.rectTransform, .035f, .07f, .86f, .93f);
            Place((RectTransform)search.transform, new Rect(47, 340, 736, 89));
            Place((RectTransform)Bound<Button>("_clear").transform, new Rect(693, 340, 90, 89));
            var filterButton = Bound<Button>("_filterToggle");
            filterButton.gameObject.SetActive(true);
            filterButton.transform.Find("Gilded Ornament")?.gameObject.SetActive(false);
            filterButton.GetComponent<Image>().sprite = theme.Paper;
            filterButton.GetComponent<Image>().type = Image.Type.Simple;
            filterButton.GetComponent<Image>().color = Color.white;
            Place((RectTransform)filterButton.transform, new Rect(799, 340, 95, 89));
            var filterPanel = (RectTransform)Bound<GameObject>("_filterPanel").transform;
            Place(filterPanel, new Rect(47, 440, 847, 88));
            foreach (var drop in new[] { Bound<Dropdown>("_element"), Bound<Dropdown>("_discovery") })
            {
                drop.gameObject.SetActive(true);
                foreach (var surface in new[] { drop.GetComponent<Image>(), drop.template.GetComponent<Image>() })
                {
                    surface.sprite = theme.Paper;
                    surface.color = Color.white;
                    surface.type = Image.Type.Simple;
                    surface.transform.Find("Surface")?.gameObject.SetActive(false);
                }
                drop.template.GetComponentInChildren<Toggle>(true).GetComponent<Image>().color = CommerceUi.Paper;
                drop.captionText.color = drop.itemText.color = CommerceUi.Ink;
            }
            Bound<Text>("_empty").text = "No matches";
            layout.ApplyModifiedPropertiesWithoutUndo();

            var backdrop = library.Find("Gilded Codex Watercolor").GetComponent<Image>();
            data.FindProperty("_libraryBackdrop").objectReferenceValue = backdrop;
            data.FindProperty("_wildBackdrop").objectReferenceValue = backdrop.sprite;
            var divine = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Home/ElementTerraces/terrace-light.png");
            if (divine == null) throw new InvalidOperationException("The Light terrace artwork is missing.");
            data.FindProperty("_divineBackdrop").objectReferenceValue = divine;
            backdrop.color = new Color(1f, 1f, 1f, .35f);
            CommerceShellBuilder.Entrance(view.gameObject, .99f);
            CommerceShellBuilder.Entrance(view.DetailRoot.gameObject, .985f);
            var cards = data.FindProperty("_cards");
            for (int i = 0; i < cards.arraySize; i++)
            {
                var card = (MonsterCodexCard)cards.GetArrayElementAtIndex(i).objectReferenceValue;
                card.transform.Find("Gilded Card Border").gameObject.SetActive(false);
                var paint = card.transform.Find("Gilded Card Watercolor").GetComponent<Image>();
                paint.color = new Color(1f, 1f, 1f, .12f);
                var panel = new SerializedObject(card.GetComponent<MonsterCardPanel>());
                var name = (Text)panel.FindProperty("_name").objectReferenceValue;
                BattleHudArtworkAuthoring.ResultText(name, theme.Heading, 32, TextAnchor.MiddleCenter);
                CommerceUi.Region(name.rectTransform, .04f, .035f, .96f, .18f);
                var element = (Image)panel.FindProperty("_elementGlyph").objectReferenceValue;
                CommerceUi.Region(element.rectTransform, .43f, .205f, .57f, .309f);
                panel.FindProperty("_gridPortraitBottom").floatValue = .325f;
                panel.FindProperty("_authoredGridIcons").boolValue = true;
                var status = (Text)panel.FindProperty("_condition").objectReferenceValue;
                CommerceShellBuilder.Body(status, theme, 22, CommerceUi.Ink);
                status.alignment = TextAnchor.MiddleRight;
                CommerceUi.Region(status.rectTransform, .55f, .88f, .95f, .99f);
                panel.ApplyModifiedPropertiesWithoutUndo();
            }
            var scroll = Bound<ScrollRect>("_monsterScroll");
            var flourish = CommerceUi.Rect("New Codex Sighting", scroll.content, .5f, .5f, .5f, .5f)
                .gameObject.AddComponent<ProgressionCelebrationGraphic>();
            flourish.raycastTarget = false;
            flourish.gameObject.SetActive(false);
            data.FindProperty("_discoveryFlourish").objectReferenceValue = flourish;
            if (!scroll.TryGetComponent<CanvasGroup>(out var fade)) fade = scroll.gameObject.AddComponent<CanvasGroup>();
            data.FindProperty("_gridFade").objectReferenceValue = fade;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
