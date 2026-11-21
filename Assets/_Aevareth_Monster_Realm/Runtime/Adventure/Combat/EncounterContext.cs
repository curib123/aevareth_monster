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
        internal string ScenarioOccurrenceId { get; set; } = string.Empty;
        public string CompanionId { get; private set; } = string.Empty;
        internal string StarterId { get; private set; } = string.Empty;
        internal MonsterDefinition CompanionDefinition { get; set; }
        public bool IsTrainer => Node.Trigger == NodeTrigger.Trainer || Node.Trigger == NodeTrigger.Boss;

        internal EncounterContext(MapDefinition map, MapNodeDefinition node, MonsterDefinition enemy,int? savedLevel=null,
            string scenarioOccurrenceId=null)
        {
            Map = map;
            Node = node;
            Enemy = enemy;
            ScenarioOccurrenceId = scenarioOccurrenceId ?? string.Empty;
            // Saved checkpoints retain their encounter level even if content is retuned.
            Level = savedLevel.HasValue ? MonsterGrowth.ClampLevel(savedLevel.Value) :
                enemy != null ? enemy.ResolveEncounterLevel(node.Level) : MonsterGrowth.ClampLevel(node.Level);
        }

        internal void BindCompanion(string monsterId, string starterId)
        {
            CompanionId = monsterId;
            StarterId = starterId;
        }
    }
}
