using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Authors the world selector from existing terrain and character artwork.</summary>
    internal static class WorldSelectionBuilder
    {
        private static readonly Color Ink = new Color(0.018f, 0.055f, 0.105f, 0.98f);
        private static readonly Color Gold = new Color(1f, 0.82f, 0.43f);

        internal static WorldSelectionView Build(RectTransform parent, MapDefinition[] maps, Sprite wanderer)
        {
            RectTransform root = CreateRect("World Selection", parent);
            AdventureUiBuilder.Place(root, 540f, 960f, 1080f, 1920f);
            WorldSelectionView view = root.gameObject.AddComponent<WorldSelectionView>();
            RectTransform backdrop = CreateRect("World Selection Backdrop", root);
            Stretch(backdrop);
            backdrop.gameObject.AddComponent<RectMask2D>();
            Image background = CreateImage("World Selection Background", backdrop, maps[0].MapArt);
            float backdropAspect = maps[0].MapArt != null && maps[0].MapArt.rect.height > 0f
                ? maps[0].MapArt.rect.width / maps[0].MapArt.rect.height : 1080f / 1920f;
            float backdropWidth = Mathf.Max(1080f, 1920f * backdropAspect);
            // Cover the portrait frame at the artwork's native ratio, cropping the excess at its edges.
            AdventureUiBuilder.Place(background.rectTransform, 540f, 960f, backdropWidth, backdropWidth / backdropAspect);
            background.preserveAspect = false;
            background.color = new Color(0.20f, 0.32f, 0.46f);
            background.raycastTarget = true;
            Image shade = CreateImage("World Selection Nightfall", root, null);
            Stretch(shade.rectTransform);
            shade.color = new Color(0.012f, 0.035f, 0.075f, 0.78f);
            Label("World Selection Eyebrow", root, "AEVARETH  /  THE MONSTER REALM", 540, 1860, 930, 38, 25, Gold);
            Label("World Selection Heading", root, "CHOOSE YOUR WORLD", 540, 1797, 1000, 70, 48, Color.white, true);
            Label("World Selection Invitation", root, "Ten realms. Scroll or use the arrow keys to follow the lantern road.", 540, 1740, 1000, 45, 24, new Color(0.78f, 0.86f, 0.91f));

            RectTransform controls = CreateRect("World Selection Controls", root);
            Stretch(controls);
            CanvasGroup controlGroup = controls.gameObject.AddComponent<CanvasGroup>();
            Image viewport = CreateImage("World Selection Viewport", controls, null);
            AdventureUiBuilder.Place(viewport.rectTransform, 540f, 1240f, 1080f, 900f);
            viewport.color = Color.clear;
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = CreateRect("World Selection Islands", viewport.transform);
            content.anchorMin = content.anchorMax = content.pivot = Vector2.zero;
            int rows = Mathf.CeilToInt(maps.Length / 2f);
            float contentHeight = Mathf.Max(900f, rows * 450f + 60f);
            content.sizeDelta = new Vector2(1080f, contentHeight);
            content.anchoredPosition = new Vector2(0f, 900f - contentHeight);
            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.decelerationRate = .1f;
            scroll.scrollSensitivity = 85f;
            var positions = new Vector2[maps.Length];
            for (int i = 0; i < maps.Length; i++)
                positions[i] = new Vector2(i % 2 == 0 ? 300f : 780f, contentHeight - 235f - (i / 2) * 450f);
            var nodes = new WorldSelectionNodeView[maps.Length];
            for (int i = 0; i + 1 < maps.Length; i++)
            {
                Vector2 from = positions[i], to = positions[i + 1];
                from += new Vector2(96f, -88f);
                to += new Vector2(96f, -88f);
                var path = new Vector2[25];
                for (int j = 0; j < path.Length; j++) path[j] = MapRoutePath.Evaluate(from, to, (float)j / (path.Length - 1));
                RectTransform routeRoot = CreateRect("Golden World Trail " + (i + 1), content);
                routeRoot.sizeDelta = content.sizeDelta;
                var route = routeRoot.gameObject.AddComponent<MapRouteGraphic>();
                route.Configure(path, new Color(1f, 0.79f, 0.36f, 0.88f));
            }
            for (int i = 0; i < maps.Length; i++)
                nodes[i] = BuildWorldNode(content, maps[i], positions[i], i);

            RectTransform avatar = CreateRect("World Travel Avatar", content);
            AdventureUiBuilder.Place(avatar, positions[0].x + 96f, positions[0].y - 88f, 1, 1);
            Image shadow = CreateImage("World Avatar Ground Shadow", avatar, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(shadow.rectTransform, 0, 0, 105, 30);
            shadow.color = new Color(0.005f, 0.02f, 0.05f, 0.65f);
            Image avatarPortrait = CreateImage("World Avatar Portrait", avatar, wanderer);
            AdventureUiBuilder.Place(avatarPortrait.rectTransform, 0, 65, 165, 165);
            avatarPortrait.preserveAspect = true;

            Image track = CreateImage("World Selection Scroll Track", controls, null);
            AdventureUiBuilder.Place(track.rectTransform, 1048f, 1240f, 12f, 852f);
            track.color = new Color(.15f, .27f, .33f, .7f);
            Scrollbar scrollbar = track.gameObject.AddComponent<Scrollbar>();
            RectTransform slide = CreateRect("World Selection Scroll Slide", track.transform);
            Stretch(slide);
            Image handle = CreateImage("World Selection Scroll Handle", slide, null);
            Stretch(handle.rectTransform);
            handle.color = Gold;
            scrollbar.handleRect = handle.rectTransform;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            Navigation scrollbarNavigation = scrollbar.navigation;
            scrollbarNavigation.mode = Navigation.Mode.None;
            scrollbar.navigation = scrollbarNavigation;
            scroll.verticalScrollbar = scrollbar;

            Image panel = Panel("World Discovery Panel", controls, 540, 395, 1000, 600, Ink);
            Label("World Details Eyebrow", panel.transform, "DISCOVER THE REALM", 500, 558, 900, 28, 20, Gold);
            Text title = Label("WorldDescriptionTitle", panel.transform, maps[0].DisplayName, 500, 511, 920, 52, 37, Color.white, true);
            Text description = Label("WorldDescription", panel.transform, maps[0].Description, 500, 435, 900, 100, 26, new Color(0.86f, 0.92f, 0.96f));
            description.alignment = TextAnchor.UpperCenter;
            Text status = Label("WorldStatus", panel.transform, "YOUR CURRENT WORLD", 500, 350, 910, 52, 23, Gold);
            Text discovery = Label("World Discovery Count", panel.transform, "WORLD COMPANIONS  /  0 OF 5 DISCOVERED", 500, 294, 900, 30, 20, new Color(0.66f, 0.84f, 0.92f));
            var portraits = new Image[5];
            var names = new Text[5];
            for (int i = 0; i < portraits.Length; i++)
            {
                float x = 130f + i * 185f;
                Image well = Panel("World Monster Well " + i, panel.transform, x, 183, 170, 160, new Color(0.04f, 0.105f, 0.16f, 0.95f));
                Image portrait = CreateImage("WorldMonsterPortrait" + i, well.transform, null);
                AdventureUiBuilder.Place(portrait.rectTransform, 85, 84, 151, 147);
                portrait.preserveAspect = true;
                portrait.color = Color.black;
                portraits[i] = portrait;
                names[i] = Label("WorldMonsterName" + i, panel.transform, "???", x, 76, 175, 45, 22, new Color(0.87f, 0.92f, 0.97f));
                names[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            Text feedback = Label("World Selection Feedback", root, string.Empty, 540, 741, 1000, 50, 22, new Color(0.86f, 0.94f, 1f));
            Button home = Button("WorldSelectionHomeButton", controls, "HOME", 190, 49, 280, 75, false);
            Button enter = Button("WorldSelectionExploreButton", controls, "EXPLORE WORLD", 540, 49, 390, 75, true);
            Button companions = Button("WorldSelectionCompanionsButton", controls, "COMPANIONS", 900, 49, 280, 75, false);

            Image transition = CreateImage("World Arrival Fade", root, null);
            Stretch(transition.rectTransform);
            transition.color = Ink;
            CanvasGroup fade = transition.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            fade.interactable = false;
            transition.gameObject.SetActive(false);
            var fields = new SerializedObject(view);
            SetArray(fields, "_nodes", nodes);
            SetArray(fields, "_portraits", portraits);
            SetArray(fields, "_names", names);
            Set(fields, "_controls", controlGroup);
            Set(fields, "_worldScroll", scroll);
            Set(fields, "_fade", fade);
            Set(fields, "_title", title);
            Set(fields, "_description", description);
            Set(fields, "_status", status);
            Set(fields, "_feedback", feedback);
            Set(fields, "_discovery", discovery);
            Set(fields, "_avatar", avatar);
            Set(fields, "_avatarPortrait", avatarPortrait);
            Set(fields, "_enterButton", enter);
            Set(fields, "_homeButton", home);
            Set(fields, "_companionsButton", companions);
            fields.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            return view;
        }

        private static WorldSelectionNodeView BuildWorldNode(Transform parent, MapDefinition map, Vector2 position, int index)
        {
            RectTransform root = CreateRect("WorldNode_" + map.Id, parent);
            AdventureUiBuilder.Place(root, position.x, position.y, 310, 400);
            Image hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;
            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.None;
            var view = root.gameObject.AddComponent<WorldSelectionNodeView>();
            RectTransform visual = CreateRect("World Island Visual", root);
            AdventureUiBuilder.Place(visual, 155, 200, 1, 1);
            Image glow = CreateImage("World Island Glow", visual, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(glow.rectTransform, 0, 0, 330, 330);
            glow.color = new Color(0.25f, 0.72f, 0.91f, 0.10f);
            Image ring = CreateImage("World Island Ring", visual, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(ring.rectTransform, 0, 0, 294, 294);
            ring.color = Gold;
            Image mask = CreateImage("World Terrain Window", visual, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(mask.rectTransform, 0, 0, 280, 280);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            RectTransform terrainRect = CreateRect("World Terrain", mask.transform);
            Stretch(terrainRect);
            RawImage terrain = terrainRect.gameObject.AddComponent<RawImage>();
            terrain.raycastTarget = false;
            terrain.texture = map.MapArt != null ? map.MapArt.texture : null;
            Image elementPlate = Panel("World Element Plate", visual, 0f, 153f, 224f, 38f, new Color(.015f,.05f,.095f,.98f));
            RectTransform elementRect = CreateRect("World Element Symbol", elementPlate.transform);
            AdventureUiBuilder.Place(elementRect, 23f, 19f, 24f, 24f);
            MapElementGraphic elementSymbol = elementRect.gameObject.AddComponent<MapElementGraphic>();
            elementSymbol.Element = map.Element;
            elementSymbol.color = MapElementGraphic.ElementColor(map.Element);
            elementSymbol.raycastTarget = false;
            Label("World Element Name", elementPlate.transform, Elements.DisplayName(map.Element).ToUpperInvariant(),
                131f, 19f, 172f, 30f, 19, elementSymbol.color);
            Image label = Panel("World Island Nameplate", visual, 0, -169, 315, 96, new Color(0.015f, 0.05f, 0.095f, 0.97f));
            Text title = Label("World Name", label.transform, map.DisplayName, 157.5f, 62, 297, 42, 27, Color.white, true);
            Text status = Label("World Node Status", label.transform, index == 0 ? "CURRENT" : "LOCKED", 157.5f, 23, 290, 29, 20, Gold);
            Text locked = Label("World Locked Mark", visual, "LOCKED", 0, 0, 230, 50, 30, Color.white);
            var fields = new SerializedObject(view);
            Set(fields, "_map", map);
            Set(fields, "_button", button);
            Set(fields, "_visual", visual);
            Set(fields, "_ring", ring);
            Set(fields, "_terrain", terrain);
            Set(fields, "_title", title);
            Set(fields, "_status", status);
            Set(fields, "_lock", locked);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static Image Panel(string name, Transform parent, float x, float y, float width, float height, Color color)
        {
            Image image = CreateImage(name, parent, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
            image.type = Image.Type.Sliced;
            image.color = color;
            AdventureUiBuilder.Place(image.rectTransform, x, y, width, height);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.38f, 0.68f, 0.79f, 0.7f);
            outline.effectDistance = new Vector2(1f, -1f);
            return image;
        }

        private static Button Button(string name, Transform parent, string caption, float x, float y, float width, float height, bool primary)
        {
            Image panel = Panel(name, parent, x, y, width, height, primary ? new Color(0.14f, 0.32f, 0.37f) : Ink);
            panel.raycastTarget = true;
            var button = panel.gameObject.AddComponent<Button>();
            button.targetGraphic = panel;
            ColorBlock colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(0.65f, 0.95f, 1f);
            colors.pressedColor = Gold;
            button.colors = colors;
            Label("Label", panel.transform, caption, width * 0.5f, height * 0.5f, width - 22, height - 10, primary ? 26 : 24, Color.white);
            return button;
        }

        private static Text Label(string name, Transform parent, string caption, float x, float y, float width, float height, int size, Color color, bool heading = false)
        {
            Text label = AdventureUiBuilder.Label(name, parent, caption, x, y, width, height, size, heading);
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private static void Set(SerializedObject target, string field, UnityEngine.Object value)
        {
            SerializedProperty property = target.FindProperty(field);
            if (property == null) throw new InvalidOperationException("World selector field missing: " + field);
            property.objectReferenceValue = value;
        }

        private static void SetArray<T>(SerializedObject target, string field, T[] values) where T : UnityEngine.Object
        {
            SerializedProperty property = target.FindProperty(field);
            if (property == null) throw new InvalidOperationException("World selector array missing: " + field);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
