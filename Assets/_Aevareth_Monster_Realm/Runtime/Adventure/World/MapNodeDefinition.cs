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
