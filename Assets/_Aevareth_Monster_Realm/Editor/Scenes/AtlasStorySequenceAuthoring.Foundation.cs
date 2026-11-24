using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class AtlasStorySequenceAuthoring
    {
        private static void ValidateCatalog(MapDefinition[] maps)
        {
            if (maps == null || maps.Length != 25 || maps.Any(map => map == null || string.IsNullOrEmpty(map.Id)) ||
                maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != maps.Length ||
                maps.Count(map => map.IsEndless) != 1 || !maps[maps.Length - 1].IsEndless)
                throw new InvalidOperationException("The adventure catalog must contain 24 unique campaign maps and one endless map.");
            foreach (var map in maps)
            {
                if (Map(map.Id) != map || !map.Nodes.Any(node => node.Id == "arrival") ||
                    (map.IsEndless ? !string.IsNullOrEmpty(map.CampaignCompletionNodeId) :
                        !map.Nodes.Any(node => node.Id == map.CampaignCompletionNodeId)))
                    throw new InvalidOperationException("Incomplete world progression binding: " + map.Id);
            }
        }

        private static int AppendFoundationMarkers(WorldSelectionView view, MapDefinition[] maps)
        {
            var nodes = new SerializedObject(view).FindProperty("_nodes");
            int prior = nodes.arraySize;
            if (prior == maps.Length) return 0;
            var saved = SavedIds(nodes, item => (item.objectReferenceValue as WorldSelectionNodeView)?.Map?.Id);
            var additions = maps.Where(map => !saved.Contains(map.Id)).ToArray();
            if (prior < 10 || saved.Distinct().Count() != prior || prior + additions.Length != maps.Length)
                throw new InvalidOperationException("Preserve the unexpected Atlas marker list.");
            AtlasMarkerAuthoring.AppendAdditionalWorlds(view, additions, prior,
                additions.Select(map => Position(Array.IndexOf(maps, map))).ToArray(), new Vector2(3900f, 3900f));
            return additions.Length;
        }

        private static int BindMapList(SerializedProperty array, MapDefinition[] maps, string[] order)
        {
            string Id(SerializedProperty item) => (item.objectReferenceValue as MapDefinition)?.Id;
            var saved = SavedIds(array, Id);
            if (saved.Distinct().Count() != saved.Length || saved.Any(id => !order.Contains(id)))
                throw new InvalidOperationException("Preserve the unexpected world list on " + array.serializedObject.targetObject.name);
            var additions = maps.Where(map => !saved.Contains(map.Id)).ToArray();
            array.arraySize = maps.Length;
            for (int i = 0; i < additions.Length; i++) array.GetArrayElementAtIndex(saved.Length + i).objectReferenceValue = additions[i];
            return additions.Length + Reorder(array, order, Id);
        }
    }
}
