using System;
using System.Globalization;

namespace Aevareth.Adventure
{
    public enum ScenarioEncounterRespawnPolicy { Once, RetryUntilCaptured, OncePerQuestStage, RepeatableTraining }

    /// <summary>A fixed encounter binding. Levels, trainer teams and combat tuning remain on the existing map node.</summary>
    [Serializable]
    public sealed class ScenarioEncounterDefinition
    {
        public string Id;
        public bool Enabled = true;
        public string WorldId;
        public string LocationId;
        public string QuestId;
        public string StageId;
        public ScenarioRequirements Requirements = new ScenarioRequirements();
        public MonsterDefinition Monster;
        public ScenarioEncounterRespawnPolicy RespawnPolicy;
        public string CaptureOpportunityId;
        [UnityEngine.HideInInspector, UnityEngine.Tooltip("Legacy guardian-team assertion. Defeated Ancient Guardians are now awarded automatically after boss victories.")]
        public bool GrantGuardianCompanion;
    }

    public static class ScenarioEncounterLifecycle
    {
        /// <summary>Stable occurrence scopes; training counters are advanced by an explicit saved command, never by a visit.</summary>
        public static string OccurrenceId(ScenarioEncounterDefinition definition, string activeStageId = null,
            int trainingOccurrence = 0)
        {
            if (definition == null || string.IsNullOrWhiteSpace(definition.Id)) return string.Empty;
            switch (definition.RespawnPolicy)
            {
                case ScenarioEncounterRespawnPolicy.Once:
                case ScenarioEncounterRespawnPolicy.RetryUntilCaptured:
                    return definition.Id;
                case ScenarioEncounterRespawnPolicy.OncePerQuestStage:
                    if (string.IsNullOrWhiteSpace(definition.QuestId) || string.IsNullOrWhiteSpace(activeStageId) ||
                        !string.IsNullOrEmpty(definition.StageId) && definition.StageId != activeStageId) return string.Empty;
                    return definition.QuestId + ":" + activeStageId;
                case ScenarioEncounterRespawnPolicy.RepeatableTraining:
                    return trainingOccurrence > 0
                        ? definition.Id + ":training:" + trainingOccurrence.ToString(CultureInfo.InvariantCulture)
                        : string.Empty;
                default:
                    return string.Empty;
            }
        }

        public static bool CanSpawn(ScenarioEncounterDefinition definition, string occurrenceId, bool conditionsMet,
            bool resolved, bool captured, bool captureOpportunityAvailable = true)
        {
            if (definition == null || !definition.Enabled || string.IsNullOrWhiteSpace(definition.Id) ||
                string.IsNullOrWhiteSpace(occurrenceId) || !conditionsMet ||
                captured && definition.Monster != null && definition.Monster.Type == MonsterType.Legendary ||
                !string.IsNullOrEmpty(definition.CaptureOpportunityId) && !captureOpportunityAvailable) return false;
            switch (definition.RespawnPolicy)
            {
                case ScenarioEncounterRespawnPolicy.Once:
                    return occurrenceId == definition.Id && !resolved && !captured;
                case ScenarioEncounterRespawnPolicy.RetryUntilCaptured:
                    // Defeat consumes the first completion reward, but keeps the capture opportunity retryable.
                    return occurrenceId == definition.Id && !captured;
                case ScenarioEncounterRespawnPolicy.OncePerQuestStage:
                    if (string.IsNullOrWhiteSpace(definition.QuestId)) return false;
                    string prefix = definition.QuestId + ":";
                    return occurrenceId.StartsWith(prefix, StringComparison.Ordinal) && occurrenceId.Length > prefix.Length &&
                        (string.IsNullOrEmpty(definition.StageId) || occurrenceId == prefix + definition.StageId) && !resolved;
                case ScenarioEncounterRespawnPolicy.RepeatableTraining:
                    string trainingPrefix = definition.Id + ":training:";
                    return occurrenceId.StartsWith(trainingPrefix, StringComparison.Ordinal) &&
                        int.TryParse(occurrenceId.Substring(trainingPrefix.Length), NumberStyles.None,
                            CultureInfo.InvariantCulture, out int occurrence) && occurrence > 0 && !resolved;
                default:
                    return false;
            }
        }
    }
}
