using System;

namespace Aevareth.Adventure
{
    /// <summary>The single pending encounter shared by the map and battle scenes.</summary>
    public sealed class EncounterContext
    {
        public MapDefinition Map { get; }
        public MapNodeDefinition Node { get; }
        public MonsterDefinition Enemy { get; }
        public int Level { get; }
        internal string InstanceId { get; set; }=Guid.NewGuid().ToString("N");
        public string CompanionId { get; private set; } = string.Empty;
        internal string StarterId { get; private set; } = string.Empty;
        internal MonsterDefinition CompanionDefinition { get; set; }
        public bool IsTrainer => Node.Trigger == NodeTrigger.Trainer || Node.Trigger == NodeTrigger.Boss;

        internal EncounterContext(MapDefinition map, MapNodeDefinition node, MonsterDefinition enemy,int? savedLevel=null)
        {
            Map = map;
            Node = node;
            Enemy = enemy;
            // Saved checkpoints retain their encounter level; newly encountered
            // Legendary monsters always begin at level one.
            Level = savedLevel.HasValue ? MonsterGrowth.ClampLevel(savedLevel.Value) :
                enemy != null && enemy.Type == MonsterType.Legendary ? 1 : MonsterGrowth.ClampLevel(node.Level);
        }

        internal void BindCompanion(string monsterId, string starterId)
        {
            CompanionId = monsterId;
            StarterId = starterId;
        }
    }
}
