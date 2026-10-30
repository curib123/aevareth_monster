using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>One editable landing configuration shared by every elemental field.</summary>
    [CreateAssetMenu(menuName = "Aevareth/UI/Exploration Node Style")]
    public sealed class ExplorationNodeStyle : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/UI/ExplorationNodeStyle";
        [SerializeField] private Vector2 _markerSize = new Vector2(160,160);
        [SerializeField] private Vector2 _touchTargetSize = new Vector2(176,176);
        [SerializeField, Range(24,36)] private int _captionFontSize = 28;
        [SerializeField, Range(22,32)] private int _stateFontSize = 24;
        [SerializeField, Range(.7f,1.2f)] private float _ringScale = .9f;
        [SerializeField] private Vector2 _portraitSize = new Vector2(140f,150f), _portraitOffset = new Vector2(105f,4f);
        [SerializeField] private MapNodeSymbol _story = MapNodeSymbol.Story;
        [SerializeField] private MapNodeSymbol _dialogue = MapNodeSymbol.Dialogue;
        [SerializeField] private MapNodeSymbol _battle = MapNodeSymbol.Battle;
        [SerializeField] private MapNodeSymbol _treasure = MapNodeSymbol.Treasure;
        [SerializeField] private MapNodeSymbol _camp = MapNodeSymbol.Camp;
        [SerializeField] private MapNodeSymbol _guardian = MapNodeSymbol.Crown;
        [SerializeField] private MapNodeSymbol _portal = MapNodeSymbol.Portal;
        [Header("Existing PNG artwork")]
        [SerializeField] private Sprite _treasureArt, _campArt, _questArt, _supplyArt, _puzzleArt, _portalArt, _challengeArt, _discoveryArt;

        public Vector2 MarkerSize => Vector2.Max(Vector2.one * 96f, _markerSize);
        public Vector2 TouchTargetSize => Vector2.Max(MarkerSize, _touchTargetSize);
        public int CaptionFontSize => _captionFontSize;
        public int StateFontSize => _stateFontSize;
        public float RingScale => _ringScale;
        public Vector2 PortraitSize => Vector2.Max(Vector2.one * 32f, _portraitSize);
        public Vector2 PortraitOffset => _portraitOffset;
        public static ExplorationNodeStyle Load() => Resources.Load<ExplorationNodeStyle>(ResourcePath);

        public Sprite ArtworkFor(MapNodeDefinition node, AdventureActivity activity)
        {
            if (activity != null)
                switch (activity.Kind)
                {
                    case AdventureKind.Camp: return _campArt;
                    case AdventureKind.Supply: return _supplyArt;
                    case AdventureKind.Puzzle: return _puzzleArt;
                    case AdventureKind.Quest: return node?.Portrait != null ? node.Portrait : _questArt;
                    case AdventureKind.Challenge: return node?.Portrait != null ? node.Portrait : _challengeArt;
                    case AdventureKind.Discovery: return node?.Portrait != null ? node.Portrait : _discoveryArt;
                    default: return node?.Portrait != null ? node.Portrait : _questArt;
                }
            if (node?.Portrait != null) return node.Portrait;
            return node?.Trigger == NodeTrigger.Treasure ? _treasureArt : node?.Trigger == NodeTrigger.Portal ? _portalArt : null;
        }

        public MapNodeSymbol SymbolFor(MapNodeDefinition node, AdventureActivity activity, bool locked)
        {
            if (locked) return MapNodeSymbol.Lock;
            if (activity != null) return activity.Kind == AdventureKind.Camp ? _camp : _story;
            switch (node?.Trigger)
            {
                case NodeTrigger.Npc: return _dialogue;
                case NodeTrigger.Trainer:
                case NodeTrigger.Wild: return _battle;
                case NodeTrigger.Treasure: return _treasure;
                case NodeTrigger.Boss: return _guardian;
                case NodeTrigger.Portal: return _portal;
                default: return _story;
            }
        }
    }
}
