using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public enum ScenarioSpawnRole { PrimaryNpc, OptionalNpc, Ambient, Encounter }

    /// <summary>Conditions for one authored course actor; the scene continues to own its visual and trigger.</summary>
    [Serializable]
    public sealed class ScenarioSpawnDefinition
    {
        public string Id;
        public bool Enabled = true;
        public string WorldId;
        public string LocationId;
        public string Identity;
        public ScenarioSpawnRole Role;
        public int Priority;
        public string QuestId;
        public string StageId;
        public ScenarioRequirements Requirements = new ScenarioRequirements();
        public string EncounterId;
    }

    public static class ScenarioSpawnSelector
    {
        /// <summary>Only the main-story slot is exclusive. Optional actors keep their independently evaluated state.</summary>
        public static ScenarioSpawnDefinition SelectPrimary(IEnumerable<ScenarioSpawnDefinition> definitions,
            Func<ScenarioSpawnDefinition, bool> isEligible)
        {
            if (definitions == null || isEligible == null) return null;
            ScenarioSpawnDefinition selected = null;
            foreach (var candidate in definitions)
                if (IsPrimary(candidate) && isEligible(candidate) && IsPreferredPrimary(candidate, selected))
                    selected = candidate;
            return selected;
        }

        public static bool IsPreferredPrimary(ScenarioSpawnDefinition candidate, ScenarioSpawnDefinition current)
        {
            if (!IsPrimary(candidate)) return false;
            if (!IsPrimary(current)) return true;
            return candidate.Priority > current.Priority || candidate.Priority == current.Priority &&
                string.CompareOrdinal(candidate.Id, current.Id) < 0;
        }

        private static bool IsPrimary(ScenarioSpawnDefinition definition) => definition != null && definition.Enabled &&
            definition.Role == ScenarioSpawnRole.PrimaryNpc && !string.IsNullOrWhiteSpace(definition.Id);
    }
}
