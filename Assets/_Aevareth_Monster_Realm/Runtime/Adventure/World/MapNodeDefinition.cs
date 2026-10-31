using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum NodeTrigger { None, Npc, Trainer, Wild, Boss, Treasure, Portal }
    public enum NodeVisitResult { Locked, Empty, Dialogue, Battle, Portal, Adventure }
    public enum NodeFacing { Forward, Backward, Left, Right }

    [Serializable]
    public sealed class NodeStoryPhase
    {
        public string Id;
        public string[] RequiredStoryFlags = Array.Empty<string>();
        public string GrantedStoryFlag;
        [TextArea] public string Dialogue;
    }

    [Serializable]
    public sealed class MapNodeDefinition
    {
        public string Id;
        public string Title;
        public Vector2 Position;
        public Vector2 FieldPosition;
        public NodeTrigger Trigger;
        public bool IsStory;
        public bool HideUntilUnlocked;
        public string[] PrerequisiteNodeIds = Array.Empty<string>();
        public string[] NeighborNodeIds = Array.Empty<string>();
        public bool AllowReplay = true;
        public int RewardCoins;
        [Tooltip("Override the default chest items. The reward panel supports up to two distinct inventory items.")]
        public bool UseCustomTreasureRewards;
        public ItemGrant[] TreasureRewards = Array.Empty<ItemGrant>();

        public ItemGrant[] ChestItems => UseCustomTreasureRewards ? TreasureRewards : new[]
        {
            new ItemGrant { ItemId = ItemIds.VitalDraught, Count = 1 },
            new ItemGrant { ItemId = ItemIds.GreaterVitalDraught, Count = 1 }
        };

        public bool HasValidTreasureRewards(CommerceCatalog catalog)
        {
            if (!UseCustomTreasureRewards) return true;
            if (TreasureRewards == null || TreasureRewards.Length > 2 || catalog == null || !catalog.IsValid) return false;
            var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            foreach (var reward in TreasureRewards)
            {
                if (reward == null || reward.Count <= 0 || string.IsNullOrWhiteSpace(reward.ItemId) || !seen.Add(reward.ItemId)) return false;
                var item = catalog.FindItem(reward.ItemId);
                if (item == null || item.Icon == null) return false;
            }
            return true;
        }
        public string EventId;
        public string QuestId;
        public string RequiredStoryFlag;
        public string GrantedStoryFlag;
        public NodeStoryPhase[] StoryPhases = Array.Empty<NodeStoryPhase>();
        public string TargetWorldId;
        public string TargetNodeId;
        public string Speaker;
        public Sprite Portrait;
        [TextArea] public string Dialogue;
        public MonsterDefinition TrainerMonster;
        public MonsterDefinition[] WildPool = Array.Empty<MonsterDefinition>();
        public int Level = 5;
        public string AdventureId;
        public string[] AdventureRequiredFlags = Array.Empty<string>();
        public EnemyStrategy Strategy = EnemyStrategy.Balanced;
        public int DifficultyTier;
        public float CaptureResistance = 1f;
        public bool Legendary;
    }
}
