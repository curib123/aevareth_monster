using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static class AtlasPresentationAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        internal const string ScenePath = Root + "Scenes/World Map/World Map.unity";
        internal const string LayoutPath = Root + "Data/Adventure/AtlasLayout.asset";
        private static readonly Vector2 RouteLanding = new Vector2(96f, -88f);

        [MenuItem("Tools/Aevareth/Atlas/Apply Winding Atlas Layout")]
        public static void Apply()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an explicit AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var order = AtlasStorySequenceAuthoring.StoryOrder;
            var layout = Load();
            bool createLayout = layout == null;
            if (createLayout) layout = AtlasLayoutDefinition.WindingRoute(order);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                ApplyTo(view, layout, order);
                if (createLayout) AssetDatabase.CreateAsset(layout, LayoutPath);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Adventure Atlas.");
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("ATLAS_PRESENTATION_AUTHORED worlds=" + order.Length + " regions=" + layout.Regions.Length);
        }

        internal static AtlasLayoutDefinition Load() => AssetDatabase.LoadAssetAtPath<AtlasLayoutDefinition>(LayoutPath);

        internal static void ApplyTo(WorldSelectionView view, AtlasLayoutDefinition layout, string[] order)
        {
            var content = view.Scroll.content;
            var markers = content.GetComponentsInChildren<WorldSelectionNodeView>(true);
            var continents = content.GetComponentsInChildren<AtlasContinent>(true);
            if (layout.Islands.Length != order.Length || markers.Length != order.Length || continents.Length != order.Length ||
                !layout.Islands.Select(island => island.WorldId).OrderBy(id => id).SequenceEqual(order.OrderBy(id => id)))
                throw new InvalidOperationException("The layout needs one island and marker for each canonical world.");
            var positions = order.Select(id => layout.Islands.Single(island => island.WorldId == id)).ToArray();
            var art = order.Select(id => continents.Single(island => island.Map.Id == id).GetComponent<Image>()).ToArray();
            var alpha = art.Select(image => FantasyUiStyle.VisibleRect(image.sprite)).ToArray();
            var sizes = alpha.Select((rect, index) => new Vector2(positions[index].VisibleWidth,
                positions[index].VisibleWidth * art[index].sprite.rect.height / art[index].sprite.rect.width * rect.height / rect.width)).ToArray();
            var footprints = positions.Select((placement, index) => MarkerFootprint(placement.Center, sizes[index])).ToArray();
            var board = new Rect(0, 0, layout.Width, Mathf.Max(footprints.Max(box => box.yMax),
                layout.Regions.Max(region => region.LabelPosition.y + 35f)) + layout.TopMargin);
            var paths = positions.Zip(positions.Skip(1), (from, to) =>
                Enumerable.Range(0, 25).Select(sample => MapRoutePath.Evaluate(from.Center + RouteLanding,
                    to.Center + RouteLanding, sample / 24f)).ToArray()).ToArray();
            ValidateGeometry(layout, order, footprints, board, paths);
            content.sizeDelta = board.size;

            for (int i = 0; i < order.Length; i++)
            {
                Vector2 imageSize = new Vector2(sizes[i].x / alpha[i].width, sizes[i].y / alpha[i].height);
                Vector2 center = positions[i].Center - Vector2.Scale(alpha[i].center - Vector2.one * .5f, imageSize);
                AdventureUiBuilder.Place(art[i].rectTransform, center.x, center.y, imageSize.x, imageSize.y);
                var continent = new SerializedObject(art[i].GetComponent<AtlasContinent>());
                continent.FindProperty("_sealedColor").colorValue = layout.LockedIslandTint;
                continent.ApplyModifiedPropertiesWithoutUndo();
                StyleMarker(markers.Single(marker => marker.Map.Id == order[i]), positions[i].Center, sizes[i]);
            }

            var routes = Enumerable.Range(1, order.Length - 1).Select(index => content.GetComponentsInChildren<MapRouteGraphic>(true)
                .Single(route => route.name == "Golden World Trail " + index)).ToArray();
            var land = content.Find("Atlas Continent Artwork");
            var ocean = (RectTransform)(view.Scroll.viewport.Find("Atlas Ocean") ?? land.Find("Atlas Ocean"));
            ocean.SetParent(view.Scroll.viewport, false);
            StartupSceneBuilder.Stretch(ocean);
            ocean.SetAsFirstSibling();
            var routeLayer = Rect("Atlas Passage Routes", land);
            StartupSceneBuilder.Stretch(routeLayer);
            routeLayer.SetAsFirstSibling();
            for (int i = 0; i < routes.Length; i++)
            {
                var route = routes[i];
                route.transform.SetParent(routeLayer, false);
                route.rectTransform.sizeDelta = board.size;
                route.Configure(paths[i], layout.RouteColor);
                route.ConfigureAtlasStroke(layout.RouteWidth);
            }
            AuthorChrome(view);
            AuthorAtmosphere(view, land, routeLayer, layout, routes);
        }

        private static Rect MarkerFootprint(Vector2 center, Vector2 island) =>
            new Rect(center - new Vector2((island.x + 30f) / 2f, island.y / 2f + 80f), new Vector2(island.x + 30f, island.y + 98f));

        private static void ValidateGeometry(AtlasLayoutDefinition layout, string[] order, Rect[] footprints, Rect board, Vector2[][] paths)
        {
            for (int i = 0; i < footprints.Length; i++)
            {
                Rect box = footprints[i];
                if (!board.Contains(box.min) || !board.Contains(box.max)) throw new InvalidOperationException(order[i] + " is outside the Atlas.");
                box.xMin -= layout.Clearance; box.yMin -= layout.Clearance;
                box.xMax += layout.Clearance; box.yMax += layout.Clearance;
                for (int j = i + 1; j < footprints.Length; j++)
                    if (box.Overlaps(footprints[j])) throw new InvalidOperationException($"Atlas markers {order[i]} and {order[j]} need clearance.");
                for (int j = 0; j < paths.Length; j++)
                    if (j != i && j + 1 != i && paths[j].Any(point => footprints[i].Contains(point)))
                        throw new InvalidOperationException($"Atlas route {order[j]} to {order[j + 1]} crosses {order[i]}.");
            }
            foreach (var region in layout.Regions)
            {
                var label = new Rect(region.LabelPosition - new Vector2(224, 29), new Vector2(448, 58));
                if (!board.Contains(label.min) || !board.Contains(label.max) || footprints.Any(box => box.Overlaps(label)))
                    throw new InvalidOperationException(region.Name + " needs a clear region label.");
            }
        }

        private static void StyleMarker(WorldSelectionNodeView node, Vector2 center, Vector2 island)
        {
            var fields = new SerializedObject(node);
            var rect = (RectTransform)node.transform;
            var hit = MarkerFootprint(center, island);
            // Keep the saved marker position as the island center while the hit rectangle includes its label.
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(.5f, (center.y - hit.yMin) / hit.height);
            rect.anchoredPosition = center;
            rect.sizeDelta = hit.size;
            var visual = Read<RectTransform>(fields, "_visual");
            visual.anchorMin = visual.anchorMax = rect.pivot;
            visual.anchoredPosition = Vector2.zero;
            visual.sizeDelta = Vector2.zero;
            var medallion = new Vector2(-island.x * .395f, -island.y * .30f);
            Place(Read<Image>(fields, "_ring").rectTransform, medallion, 94, 94);
            var face = Read<Image>(fields, "_gildedFace");
            Place(face.rectTransform, medallion, 84, 84);
            Place(Read<Image>(fields, "_gildedElement").rectTransform, new Vector2(42, 42), 52, 52);
            Place((RectTransform)Read<GameObject>(fields, "_gildedLock").transform, medallion + new Vector2(40, -26), 36, 36);
            var complete = visual.Find("Atlas Complete")?.GetComponent<Image>() ?? StartupSceneBuilder.CreateImage(
                "Atlas Complete", visual, FantasyUiStyle.Sprite("Icons/States/state_check.png"));
            Place(complete.rectTransform, medallion + new Vector2(40, -26), 40, 40);
            complete.color = new Color(1, .90f, .61f);
            complete.raycastTarget = false;
            complete.gameObject.SetActive(false);
            fields.FindProperty("_atlasCompletion").objectReferenceValue = complete.gameObject;
            Place(Read<Image>(fields, "_guidanceGlow").rectTransform, medallion, 118, 118);
            var badge = (RectTransform)visual.Find("Chapter Badge");
            Place(badge, medallion + new Vector2(-39, 39), node.Map.IsEndless ? 88 : 50, 40);
            badge.GetComponentInChildren<Text>(true).fontSize = node.Map.IsEndless ? 19 : 25;
            var plate = (RectTransform)visual.Find("World Island Nameplate");
            plate.gameObject.SetActive(true);
            float width = Mathf.Min(island.x, 455);
            Place(plate, new Vector2(0, -island.y * .5f - 29f), width, 58);
            var backing = plate.GetComponent<Image>();
            if (backing != null) { backing.color = new Color(.035f, .085f, .12f, .94f); backing.raycastTarget = false; }
            var title = Read<Text>(fields, "_title");
            Place(title.rectTransform, new Vector2(width * .5f, 29), width - 26, 54);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 22;
            title.resizeTextMaxSize = title.fontSize = 33;
            title.color = new Color(1, .94f, .78f);
            fields.FindProperty("_artworkMarker").boolValue = true;
            fields.FindProperty("_atlasNameplate").objectReferenceValue = plate.gameObject;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorChrome(WorldSelectionView view)
        {
            var fields = new SerializedObject(view);
            var controls = Read<CanvasGroup>(fields, "_controls").transform;
            var guide = Read<Image>(fields, "_chromeGuide");
            var fade = guide.GetComponent<CanvasGroup>() ?? guide.gameObject.AddComponent<CanvasGroup>();
            fields.FindProperty("_atlasPreviewFade").objectReferenceValue = fade;
            foreach (string name in new[] { "Atlas Overview", "Atlas Current" })
            {
                var old = controls.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            string[] keys = { "_atlasOriginButton", "_atlasActivityFilter" };
            string[] names = { "Atlas Origin", "Atlas Activity Filter" };
            string[] labels = { "Origin", "Activities" };
            for (int i = 0; i < keys.Length; i++)
            {
                var button = controls.Find(names[i])?.GetComponent<Button>() ??
                    WorldSelectionBuilder.Button(names[i], controls, labels[i], 0, 0, 156, 74, false);
                GildedArtBuilder.Primary(button, labels[i]);
                button.gameObject.SetActive(false);
                fields.FindProperty(keys[i]).objectReferenceValue = button;
            }
            foreach (var key in new[] { "_description", "_discovery", "_status" })
            {
                var label = Read<Text>(fields, key);
                GildedArtBuilder.Format(label, 24);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 19;
                label.resizeTextMaxSize = 24;
                label.alignment = TextAnchor.MiddleCenter;
            }
            var namesArray = fields.FindProperty("_names");
            for (int i = 0; i < namesArray.arraySize; i++)
            {
                if (!(namesArray.GetArrayElementAtIndex(i).objectReferenceValue is Text family)) continue;
                GildedArtBuilder.Format(family, 21);
                family.resizeTextForBestFit = true;
                family.resizeTextMinSize = 15;
                family.resizeTextMaxSize = 21;
                family.alignment = TextAnchor.MiddleCenter;
            }
            fields.FindProperty("_atlasDefaultZoom").floatValue = .74f;
            fields.FindProperty("_atlasMaximumZoom").floatValue = 1.28f;
            fields.FindProperty("_atlasMapTop").floatValue = 154f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            view.Scroll.scrollSensitivity = 0f;
            view.ApplyLayout();
        }

        private static void AuthorAtmosphere(WorldSelectionView view, Transform land, Transform routes,
            AtlasLayoutDefinition layout, MapRouteGraphic[] trails)
        {
            var mist = Rect("Atlas Regional Atmosphere", land);
            StartupSceneBuilder.Stretch(mist);
            mist.SetSiblingIndex(routes.GetSiblingIndex() + 1);
            var cloudTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "Art/VFX/Cinematic/Textures/Cloud.png");
            var names = new RectTransform[layout.Regions.Length];
            var clouds = layout.Regions.Select((region, index) =>
            {
                var holder = Rect("Region " + region.FirstChapter, mist);
                Place(holder, region.LabelPosition, 0, 0);
                var cloud = holder.Find("Cloud")?.GetComponent<RawImage>() ??
                    new GameObject("Cloud", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
                cloud.transform.SetParent(holder, false);
                Place(cloud.rectTransform, new Vector2(index % 2 == 0 ? -80 : 85, 30), 790, 298);
                cloud.texture = cloudTexture;
                cloud.color = region.MistColor;
                cloud.raycastTarget = false;
                var text = holder.Find("Name")?.GetComponent<Text>() ?? WorldSelectionBuilder.Label("Name", holder,
                    region.Name, 0, 0, 448, 58, 38, Color.white, true);
                text.text = region.Name;
                GildedArtBuilder.Format(text, 37, true);
                text.color = new Color(.14f, .25f, .27f, .96f);
                names[index] = text.rectTransform;
                return cloud.rectTransform;
            }).ToArray();
            var spark = routes.Find("Atlas Route Glint")?.GetComponent<Image>() ??
                StartupSceneBuilder.CreateImage("Atlas Route Glint", routes, AdventureUiBuilder.Circle);
            Place(spark.rectTransform, Vector2.zero, 22, 22);
            spark.color = new Color(.99f, .88f, .57f, .90f);
            spark.raycastTarget = false;
            spark.gameObject.SetActive(false);
            var fields = new SerializedObject(view);
            SanctuaryUi.Array(fields, "_atlasRoutes", trails);
            SanctuaryUi.Array(fields, "_atlasClouds", clouds);
            SanctuaryUi.Array(fields, "_atlasRegionNames", names);
            fields.FindProperty("_atlasRouteSpark").objectReferenceValue = spark.rectTransform;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform Rect(string name, Transform parent) =>
            parent.Find(name) as RectTransform ?? StartupSceneBuilder.CreateRect(name, parent);

        private static T Read<T>(SerializedObject owner, string field) where T : Object =>
            (T)owner.FindProperty(field).objectReferenceValue;

        private static void Place(RectTransform rect, Vector2 center, float width, float height) =>
            AdventureUiBuilder.Place(rect, center.x, center.y, width, height);
    }
}
