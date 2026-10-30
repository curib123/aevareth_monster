using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    [CreateAssetMenu(menuName = "Aevareth/Map", fileName = "Map")]
    public sealed class MapDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public string Subtitle;
        [TextArea] public string Description;
        public string RequiredWorldId;
        public string RequiredWorldNodeId;
        public MapElement Element;
        public Color Accent = Color.cyan;
        public Sprite MapArt;
        public Sprite ExplorationArt;
        public Sprite BattleArt;
        [Tooltip("Authored map canvas size. Zero preserves the original inset node layout.")]
        public Vector2 MapSize = Vector2.zero;
        [Tooltip("Authored exploration canvas size. Zero preserves the field artwork's native ratio.")]
        public Vector2 FieldSize = Vector2.zero;
        public MonsterDefinition[] EncounterPool = Array.Empty<MonsterDefinition>();
        public MapNodeDefinition[] Nodes = Array.Empty<MapNodeDefinition>();
        public MapRouteDefinition[] Routes = Array.Empty<MapRouteDefinition>();
        public MapRouteDefinition[] FieldRoutes = Array.Empty<MapRouteDefinition>();
        public string AdventureChapter;
        public float EstimatedMinHours, EstimatedMaxHours;
    }

    [Serializable]
    public sealed class MapRouteDefinition
    {
        public string FromNodeId;
        public string ToNodeId;
        [Tooltip("Normalized map positions, including both endpoints, in travel order.")]
        public Vector2[] Waypoints = Array.Empty<Vector2>();
    }
}
