namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        internal const string GameplayProofPrefix = "gameplay-proof/";

        private static string GameplayProof(string kind, string worldId, string id) =>
            GameplayProofPrefix + kind + "/" + NodeKey(worldId, id);

        private bool HasGameplayProof(string kind, string worldId, string id) =>
            !string.IsNullOrEmpty(worldId) && !string.IsNullOrEmpty(id) &&
            HasScenarioAchievement(GameplayProof(kind, worldId, id));

        public bool HasGameplayObjective(string worldId, string id) => HasGameplayProof("objective", worldId, id);
        public bool HasGameplayDefeat(string worldId, string monsterId) => HasGameplayProof("defeated", worldId, monsterId);
        public bool HasGameplayCapture(string worldId, string monsterId) => HasGameplayProof("captured", worldId, monsterId);
        public bool HasGameplayEncounterVictory(string worldId, string nodeId) => HasGameplayProof("victory", worldId, nodeId);
        public bool HasGameplayDiscovery(string worldId, string nodeId) => HasGameplayProof("discovered", worldId, nodeId);
        public bool HasResolvedGameplayWildEncounter(string worldId, string nodeId) => HasGameplayProof("wild-resolved", worldId, nodeId);

        public int DistinctGameplayWildEncounters(string worldId) => string.IsNullOrEmpty(worldId)
            ? 0 : GetScenarioCounter(GameplayProof("wild-count", worldId, "total"));

        internal void RecordGameplayObjective(string worldId, string id) =>
            GrantScenarioAchievement(GameplayProof("objective", worldId, id));

        internal void RecordGameplayDiscovery(string worldId, string nodeId) =>
            GrantScenarioAchievement(GameplayProof("discovered", worldId, nodeId));

        internal void RecordGameplayEncounterVictory(string worldId, string nodeId) =>
            GrantScenarioAchievement(GameplayProof("victory", worldId, nodeId));

        internal void RecordGameplayBattle(string worldId, string nodeId, string monsterId, bool wild, bool captured)
        {
            if (!captured) RecordGameplayEncounterVictory(worldId, nodeId);
            if (!wild) return;

            GrantScenarioAchievement(GameplayProof(captured ? "captured" : "defeated", worldId, monsterId));
            // One underlying location counts once across defeat, capture, and later generations.
            string resolved = GameplayProof("wild-resolved", worldId, nodeId);
            if (HasScenarioAchievement(resolved)) return;
            GrantScenarioAchievement(resolved);
            AddScenarioCounter(GameplayProof("wild-count", worldId, "total"), 1);
        }
    }
}
