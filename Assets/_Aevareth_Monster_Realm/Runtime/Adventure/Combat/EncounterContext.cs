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
        public int Stage { get; }
        internal string InstanceId { get; set; }=Guid.NewGuid().ToString("N");
        internal string ScenarioOccurrenceId { get; set; } = string.Empty;
        internal string EndlessOccurrenceId { get; set; } = string.Empty;
        public string CompanionId { get; private set; } = string.Empty;
        internal string StarterId { get; private set; } = string.Empty;
        internal MonsterDefinition CompanionDefinition { get; set; }
        public bool IsTrainer => Node.Trigger == NodeTrigger.Trainer || Node.Trigger == NodeTrigger.Boss;

        internal EncounterContext(MapDefinition map, MapNodeDefinition node, MonsterDefinition enemy,int? savedLevel=null,
            string scenarioOccurrenceId=null, int savedStage=0, bool restoringSavedForm=false)
        {
            Map = map;
            Node = node;
            Enemy = enemy;
            ScenarioOccurrenceId = scenarioOccurrenceId ?? string.Empty;
            // Saved checkpoints retain their encounter level even if content is retuned.
            Level = savedLevel.HasValue ? MonsterGrowth.ClampLevel(savedLevel.Value) :
                enemy != null ? enemy.ResolveEncounterLevel(node.Level) : MonsterGrowth.ClampLevel(node.Level);
            Stage = enemy != null ? enemy.ResolveEvolutionStage(Level, savedStage) : 1;
            if (enemy != null && node.Trigger == NodeTrigger.Wild && Stage > enemy.GetEvolutionStage(Level) &&
                !(restoringSavedForm && enemy.CanRestoreWildEvolutionStage(Level, Stage)))
                throw new ArgumentOutOfRangeException(nameof(savedStage), "A wild form must be eligible at its encounter level.");
        }

        internal void BindCompanion(string monsterId, string starterId)
        {
            CompanionId = monsterId;
            StarterId = starterId;
        }
    }
}
