using System;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class AtlasContinentAuthoring
    {
        internal static void AppendAdditionalWorlds(RectTransform content, MapDefinition[] maps, WorldSelectionNodeView[] nodes)
        {
            var layer = content.Find(LayerName);
            if (layer == null) throw new InvalidOperationException("Preserve the existing authored Atlas continent layer.");
            for (int i = 0; i < maps.Length; i++)
            {
                var prefab = ContinentPrefab(maps[i], maps[i].MapArt);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, layer);
                AdventureUiBuilder.Place((RectTransform)instance.transform, nodes[i].Position.x, nodes[i].Position.y, 670f, 510f);
            }
        }
    }
}
