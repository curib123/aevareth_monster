namespace Aevareth.Adventure
{
    /// <summary>The single pending encounter shared by the map and battle scenes.</summary>
    public sealed class EncounterContext
    {
        public MapDefinition Map { get; }
        public MapNodeDefinition Node { get; }
        public MonsterDefinition Enemy { get; }
        public int Level { get; }
        public string CompanionId { get; private set; } = string.Empty;
        internal string StarterId { get; private set; } = string.Empty;
        internal MonsterDefinition CompanionDefinition { get; set; }
        public bool IsTrainer => Node.Trigger == NodeTrigger.Trainer || Node.Trigger == NodeTrigger.Boss;

        internal EncounterContext(MapDefinition map, MapNodeDefinition node, MonsterDefinition enemy)
        {
            Map = map;
            Node = node;
            Enemy = enemy;
            Level = System.Math.Max(1, node.Level);
        }

        internal void BindCompanion(string monsterId, string starterId)
        {
            CompanionId = monsterId;
            StarterId = starterId;
        }
    }
}
