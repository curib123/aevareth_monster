using System;

namespace Aevareth.Adventure
{
    /// <summary>Pure reads shared by objectives, quest transitions, spawns, and ending selection.</summary>
    public static class ScenarioConditions
    {
        public static bool Evaluate(ScenarioRequirements requirements, WorldProgress progress, string starterId = null, string worldId = null)
        {
            if (requirements == null) return true;
            if (!ValidClauses(requirements.All) || !ValidClauses(requirements.Any) || !ValidClauses(requirements.None)) return false;
            if (progress == null && ((requirements.All?.Length ?? 0) + (requirements.Any?.Length ?? 0) +
                (requirements.None?.Length ?? 0) > 0)) return false;
            foreach (var condition in requirements.All ?? Array.Empty<ScenarioCondition>())
                if (!Evaluate(condition, progress, starterId, worldId)) return false;
            var any = requirements.Any ?? Array.Empty<ScenarioCondition>();
            if (any.Length > 0)
            {
                bool found = false;
                foreach (var condition in any) found |= Evaluate(condition, progress, starterId, worldId);
                if (!found) return false;
            }
            foreach (var condition in requirements.None ?? Array.Empty<ScenarioCondition>())
            {
                // Malformed negation must not turn invalid content into an unlocked gate.
                if (!IsValid(condition) || Evaluate(condition, progress, starterId, worldId)) return false;
            }
            return true;
        }

        internal static bool ValidClauses(ScenarioCondition[] conditions)
        {
            foreach (var condition in conditions ?? Array.Empty<ScenarioCondition>()) if (!IsValid(condition)) return false;
            return true;
        }

        public static bool Evaluate(ScenarioCondition condition, WorldProgress progress, string starterId = null, string worldId = null)
        {
            if (progress == null || !IsValid(condition)) return false;
            worldId ??= progress.CurrentMapId;
            switch (condition.Kind)
            {
                case ScenarioConditionKind.Flag: return progress.HasStoryFlag(condition.Key);
                case ScenarioConditionKind.QuestActive: return progress.GetScenarioStatus(condition.Key) == ScenarioQuestStatus.Active;
                case ScenarioConditionKind.QuestCompleted: return progress.GetScenarioStatus(condition.Key) == ScenarioQuestStatus.Completed;
                case ScenarioConditionKind.QuestFailed: return progress.GetScenarioStatus(condition.Key) == ScenarioQuestStatus.Failed;
                case ScenarioConditionKind.ChoiceEquals: return string.Equals(progress.GetScenarioChoice(condition.Key), condition.Value, StringComparison.Ordinal);
                case ScenarioConditionKind.WorldUnlocked: return progress.IsScenarioWorldUnlocked(condition.Key);
                case ScenarioConditionKind.OwnsMonster:
                    if (!string.IsNullOrEmpty(starterId) && string.Equals(starterId, condition.Key, StringComparison.Ordinal)) return true;
                    foreach (string id in progress.CapturedMonsterIds)
                        if (string.Equals(id, condition.Key, StringComparison.Ordinal)) return true;
                    return false;
                case ScenarioConditionKind.MonsterPreviouslyAcquired: return progress.HasAcquiredScenarioMonster(condition.Key, starterId);
                case ScenarioConditionKind.ItemAtLeast: return progress.GetItemCount(condition.Key) >= condition.Amount;
                case ScenarioConditionKind.CounterAtLeast: return progress.GetScenarioCounter(condition.Key) >= condition.Amount;
                case ScenarioConditionKind.PlayerExperienceAtLeast: return progress.PlayerExperience >= condition.Amount;
                case ScenarioConditionKind.Achievement: return progress.HasScenarioAchievement(condition.Key);
                case ScenarioConditionKind.CaptureOpportunity: return progress.HasScenarioCaptureOpportunity(condition.Key);
                case ScenarioConditionKind.DefeatedMonster: return progress.HasGameplayDefeat(worldId, condition.Key);
                case ScenarioConditionKind.CapturedMonster:
                    return progress.HasGameplayCapture(worldId, condition.Key) || progress.HasAcquiredScenarioMonster(condition.Key, starterId);
                case ScenarioConditionKind.ResolvedMonster:
                    return progress.HasGameplayDefeat(worldId, condition.Key) || progress.HasGameplayCapture(worldId, condition.Key);
                case ScenarioConditionKind.DefeatedEncounter: return progress.HasGameplayEncounterVictory(worldId, condition.Key);
                case ScenarioConditionKind.ResolvedEncounter: return progress.HasResolvedGameplayWildEncounter(worldId, condition.Key);
                case ScenarioConditionKind.DistinctWildEncountersAtLeast:
                    return progress.DistinctGameplayWildEncounters(worldId) >= condition.Amount;
                case ScenarioConditionKind.OpenedTreasure: return progress.HasCompleted(worldId, condition.Key);
                case ScenarioConditionKind.DiscoveredLocation: return progress.HasGameplayDiscovery(worldId, condition.Key);
                case ScenarioConditionKind.GameplayObjectiveCompleted: return progress.HasGameplayObjective(worldId, condition.Key);
                default: return false;
            }
        }

        public static bool IsValid(ScenarioCondition condition) => condition != null &&
            Enum.IsDefined(typeof(ScenarioConditionKind), condition.Kind) &&
            (condition.Kind == ScenarioConditionKind.DistinctWildEncountersAtLeast
                ? condition.Amount > 0 && string.IsNullOrEmpty(condition.Key) : WorldProgress.ValidScenarioId(condition.Key)) &&
            (condition.Kind != ScenarioConditionKind.ChoiceEquals || WorldProgress.ValidScenarioId(condition.Value)) &&
            (condition.Kind != ScenarioConditionKind.PlayerExperienceAtLeast || condition.Key == "player") &&
            (condition.Kind != ScenarioConditionKind.ItemAtLeast && condition.Kind != ScenarioConditionKind.CounterAtLeast &&
             condition.Kind != ScenarioConditionKind.PlayerExperienceAtLeast || condition.Amount >= 0);
    }

    public static class ScenarioEndings
    {
        /// <summary>Only a matching fallback is considered when no ordinary ending in this group matches.</summary>
        public static ScenarioEndingDefinition Select(RealmAdventureCatalog catalog, WorldProgress progress, string groupId,
            out string error, string starterId = null)
        {
            error = string.Empty;
            if (catalog == null || progress == null || string.IsNullOrWhiteSpace(groupId))
            { error = "An ending needs its catalog, progress and group."; return null; }
            ScenarioEndingDefinition selected = null, fallback = null;
            bool tied = false, fallbackTied = false;
            foreach (var ending in catalog.ScenarioEndings)
            {
                if (ending == null || !ending.Enabled || ending.GroupId != groupId ||
                    !ScenarioConditions.Evaluate(ending.Conditions, progress, starterId)) continue;
                if (ending.Fallback)
                {
                    if (fallback != null) fallbackTied = true;
                    fallback = ending;
                }
                else if (selected == null || ending.Priority > selected.Priority)
                { selected = ending; tied = false; }
                else if (ending.Priority == selected.Priority) tied = true;
            }
            if (selected != null && !tied) return selected;
            if (selected != null) { error = "More than one ending has the winning priority in " + groupId + "."; return null; }
            if (fallbackTied) { error = "More than one fallback ending matches " + groupId + "."; return null; }
            return fallback;
        }
    }
}
