using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    internal static class GildedChromeBuilder
    {
        internal static void Header(CelestialHeader header)
        {
            var prior=header.transform.Find("Gilded Header Border");if(prior!=null)UnityEngine.Object.DestroyImmediate(prior.gameObject);
            var avatar=(Button)new SerializedObject(header).FindProperty("_avatarButton").objectReferenceValue;
            if(avatar!=null){var face=avatar.GetComponent<Image>();face.sprite=AdventureUiBuilder.Circle;face.color=GildedArtBuilder.Gold;face.preserveAspect=true;}
            var images = header.GetComponentsInChildren<Image>(true);
            foreach (var image in images)
            {
                if(image==null)continue;
                if (image.name.EndsWith("Header Surface")) { image.sprite = GildedArtBuilder.Sprite("Paper"); image.color = Color.white; }
                else if (image.name.EndsWith("Header Rule")) image.color = GildedArtBuilder.Gold;
                else if (image.name.EndsWith("Component"))
                {
                    GildedArtBuilder.StyleSurface(image);
                    foreach (var outline in image.GetComponents<Outline>()) UnityEngine.Object.DestroyImmediate(outline);
                }
            }
            foreach (var text in header.GetComponentsInChildren<Text>(true)) GildedArtBuilder.Format(text, 40, true);
            var balance = (Text)new SerializedObject(header).FindProperty("_coinBalance").objectReferenceValue;
            if (balance != null)
            {
                balance.fontSize = balance.resizeTextMaxSize = 36;
                balance.resizeTextMinSize = 30;
            }
            var coin = images.FirstOrDefault(i => i!=null&&i.name.EndsWith("Coin Icon"));
            if (coin != null) { coin.sprite = GildedArtBuilder.Sprite("CoinIcon"); coin.color = Color.white; }
            foreach (var button in header.GetComponentsInChildren<Button>(true))
            {
                if (button==avatar) continue;
                var image = button.GetComponent<Image>();
                if (image != null) { image.sprite = GildedArtBuilder.Sprite("Paper"); image.color = Color.white; }
                foreach (var glyph in button.GetComponentsInChildren<Image>(true).Where(i => i != image))
                {
                    if (glyph.name.Contains("Action Icon"))
                    {
                        if (button.name.Contains("Journal")) glyph.color = GildedArtBuilder.Ink;
                        else { glyph.sprite = GildedArtBuilder.Sprite(button.name.Contains("Inventory") ? "BagIcon" : "SettingsIcon"); glyph.color = Color.white; }
                    }
                }
            }
            var frame = CreateImage("Gilded Header Border", header.transform, GildedArtBuilder.Sprite("HeaderBorder"));
            Stretch(frame.rectTransform); frame.type = Image.Type.Sliced; frame.fillCenter = false; frame.raycastTarget = false;frame.pixelsPerUnitMultiplier=3;
        }

        internal static void Dock(CelestialNavigation navigation, int active, WorldMapScreen world = null)
        {
            var fields = new SerializedObject(navigation);
            var source = fields.FindProperty("_buttons");
            Button[] old = Enumerable.Range(0, source.arraySize).Select(i => source.GetArrayElementAtIndex(i).objectReferenceValue as Button).ToArray();
            Button[] buttons = old.Length == 4 ? new[] { old[0], old[1], old[3] } : old;
            if (old.Length == 4 && old[2] != null) old[2].gameObject.SetActive(false);
            if (buttons.Length != 3) throw new InvalidOperationException("Gilded navigation requires Home, Adventure and Codex.");
            var dock = (RectTransform)navigation.transform;
            foreach(var retired in dock.GetComponentsInChildren<Button>(true).Where(b=>!buttons.Contains(b)).ToArray())
            {
                var canvas=navigation.GetComponentInParent<Canvas>();var retained=canvas.transform.Find("Retained Companion Bindings") as RectTransform;
                if(retained==null)retained=CreateRect("Retained Companion Bindings",canvas.transform);retained.gameObject.SetActive(false);
                retired.transform.SetParent(retained,false);retired.gameObject.SetActive(false);
            }
            var priorBorder=dock.Find("Gilded Dock Border");if(priorBorder!=null)UnityEngine.Object.DestroyImmediate(priorBorder.gameObject);
            var surface = dock.GetComponent<Image>() ?? dock.gameObject.AddComponent<Image>();
            surface.sprite = GildedArtBuilder.Sprite("Paper"); surface.type = Image.Type.Simple; surface.color = Color.white;
            var icons = new Image[3]; var labels = new Text[3]; var markers = new Image[3];
            string[] captions = { "Home", "Adventure", "Codex" }, sprites = { "HomeIcon", "AdventureIcon", "CodexIcon" };
            for (int i = 0; i < 3; i++)
            {
                Button button = buttons[i]; button.transform.SetParent(dock, false); button.gameObject.SetActive(true);
                foreach (Transform child in button.transform.Cast<Transform>().ToArray()) UnityEngine.Object.DestroyImmediate(child.gameObject);
                SanctuaryUi.Region((RectTransform)button.transform, i / 3f, .02f, (i + 1f) / 3f, .98f);
                var hit = button.GetComponent<Image>(); hit.sprite = null; hit.color = Color.clear; hit.raycastTarget = true;
                var circle=CreateImage("Gilded Destination Medallion",button.transform,AdventureUiBuilder.Circle);circle.color=GildedArtBuilder.Ink;
                SanctuaryUi.Region(circle.rectTransform,.33f,.32f,.67f,.86f);circle.preserveAspect=true;circle.raycastTarget=false;
                var rim=circle.gameObject.AddComponent<Outline>();rim.effectColor=GildedArtBuilder.Gold;rim.effectDistance=Vector2.one*2;
                var theme=AssetDatabase.LoadAssetAtPath<AevarethUiTheme>("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset");
                icons[i]=CreateImage("Gilded Destination Icon",circle.transform,theme.FindSprite(new[]{"nav_home","nav_map","nav_codex"}[i]));
                SanctuaryUi.Region(icons[i].rectTransform,.20f,.20f,.80f,.80f);icons[i].preserveAspect=true;icons[i].raycastTarget=false;
                labels[i] = CreateText("Gilded Destination Label", button.transform, captions[i], 30, FontStyle.Normal);
                GildedArtBuilder.Format(labels[i], 30, true); SanctuaryUi.Region(labels[i].rectTransform, .03f, .02f, .97f, .32f);
                markers[i] = CreateImage("Active Destination", button.transform, null); markers[i].color = GildedArtBuilder.Gold;
                markers[i].rectTransform.anchorMin = markers[i].rectTransform.anchorMax = new Vector2(.5f, .32f);
                markers[i].rectTransform.sizeDelta = new Vector2(12, 12); markers[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45); markers[i].raycastTarget = false;
                Image focus = CreateImage("Gilded Destination Focus", button.transform, null); Stretch(focus.rectTransform); focus.color = Color.white;
                button.targetGraphic = focus; button.transition = Selectable.Transition.ColorTint;
                var colors = ColorBlock.defaultColorBlock; colors.normalColor = Color.clear; colors.highlightedColor = new Color(.11f,.35f,.36f,.08f);
                colors.selectedColor = new Color(.11f,.35f,.36f,.14f); colors.pressedColor = new Color(.11f,.35f,.36f,.22f); button.colors = colors;
                var nav = button.navigation; nav.mode = Navigation.Mode.Explicit; nav.selectOnLeft = buttons[(i+2)%3]; nav.selectOnRight = buttons[(i+1)%3]; button.navigation = nav;
            }
            SanctuaryUi.Array(fields, "_buttons", buttons); SanctuaryUi.Array(fields, "_markers", markers);
            SanctuaryUi.Array(fields, "_labels", labels); SanctuaryUi.Array(fields, "_icons", icons);
            fields.FindProperty("_gilded").boolValue = true; fields.FindProperty("_activeDestination").intValue = active;
            fields.FindProperty("_worldMap").objectReferenceValue = world;
            if (world != null) fields.FindProperty("_ownsActions").boolValue = true;
            fields.ApplyModifiedPropertiesWithoutUndo(); navigation.SetActiveDestination(active);
            IconOnly(navigation);
            var edge = CreateImage("Gilded Dock Border", dock, GildedArtBuilder.Sprite("DockBorder"));
            Stretch(edge.rectTransform); edge.type = Image.Type.Sliced; edge.fillCenter = false; edge.raycastTarget = false;edge.pixelsPerUnitMultiplier=3;
        }

        internal static void IconOnly(CelestialNavigation navigation)
        {
            var fields = new SerializedObject(navigation);
            var labels = fields.FindProperty("_labels");
            var icons = fields.FindProperty("_icons");
            for (int i = 0; i < labels.arraySize; i++)
                if (labels.GetArrayElementAtIndex(i).objectReferenceValue is Graphic label) label.enabled = false;
            for (int i = 0; i < icons.arraySize; i++)
            {
                var icon = icons.GetArrayElementAtIndex(i).objectReferenceValue as Graphic;
                if (icon == null || !(icon.transform.parent is RectTransform medallion))
                    throw new InvalidOperationException("A gilded navigation icon or medallion is missing.");
                SanctuaryUi.Region(medallion, .14f, .10f, .86f, .90f);
            }
        }
    }
}
