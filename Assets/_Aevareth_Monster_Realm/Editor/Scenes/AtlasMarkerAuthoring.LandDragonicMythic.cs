using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class AtlasMarkerAuthoring
    {
        internal static void AppendAdditionalWorlds(WorldSelectionView view, MapDefinition[] maps, int prior, Vector2[] markers, Vector2 minimumContent)
        {
            var data = new SerializedObject(view);
            var nodes = data.FindProperty("_nodes");
            if (nodes.arraySize != prior || markers.Length != maps.Length) throw new InvalidOperationException("Append only to the reviewed " + prior + "-node Atlas.");
            // The last canonical marker is the styling template for every appended world.
            var template = (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(9).objectReferenceValue;
            var previous = (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(prior - 1).objectReferenceValue;
            nodes.arraySize = prior + maps.Length;
            for (int i = 0; i < maps.Length; i++)
            {
                var node = UnityEngine.Object.Instantiate(template, template.transform.parent);
                node.name = "WorldNode_" + maps[i].Id;
                var rect = (RectTransform)node.transform;
                rect.anchoredPosition = markers[i];
                var fields = new SerializedObject(node);
                fields.FindProperty("_map").objectReferenceValue = maps[i];
                var title = (Text)fields.FindProperty("_title").objectReferenceValue;
                if (title != null) title.text = maps[i].DisplayName;
                var terrain = (RawImage)fields.FindProperty("_terrain").objectReferenceValue;
                if (terrain != null) terrain.texture = maps[i].MapArt.texture;
                var icon = (Image)fields.FindProperty("_gildedElement").objectReferenceValue;
                if (icon == null) throw new InvalidOperationException("Preserve the authored element socket on Atlas markers.");
                icon.sprite = FantasyUiStyle.Sprite("Elements/element_" + Elements.AssetKey(maps[i].Element) + ".png");
                icon.color = MapElementGraphic.ElementColor(maps[i].Element);
                fields.ApplyModifiedPropertiesWithoutUndo();
                StyleMarker(node);
                // Cloned automatic navigation must not point back into the template's own hierarchy.
                node.Button.navigation = new Navigation { mode = Navigation.Mode.Automatic };
                nodes.GetArrayElementAtIndex(prior + i).objectReferenceValue = node;
                var trail = new GameObject("Golden World Trail " + (prior + i), typeof(RectTransform), typeof(CanvasRenderer), typeof(MapRouteGraphic)).GetComponent<MapRouteGraphic>();
                trail.transform.SetParent(view.Scroll.content, false);
                trail.transform.SetSiblingIndex(1);
                trail.Configure(previous.Position + new Vector2(96f, -88f), node.Position + new Vector2(96f, -88f), new Color(1f, .82f, .43f));
                previous = node;
            }
            data.ApplyModifiedPropertiesWithoutUndo();
            var size = view.Scroll.content.sizeDelta;
            view.Scroll.content.sizeDelta = new Vector2(Mathf.Max(minimumContent.x, size.x), Mathf.Max(minimumContent.y, size.y));
            AtlasContinentAuthoring.AppendAdditionalWorlds(view.Scroll.content, maps,
                Enumerable.Range(prior, maps.Length).Select(i => (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue).ToArray());
        }
    }
}
