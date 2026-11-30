using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private RealmAdventureCatalog _gameplayValidationCatalog;
        private int _gameplayStoryRevision, _gameplayCatalogRevision;
        private readonly Dictionary<string, bool> _validGameplayWorlds = new Dictionary<string, bool>(StringComparer.Ordinal);

        private RealmWorldStory GameplayStory(string worldId) =>
            ScenarioCatalog?.WorldStories.FirstOrDefault(story => story != null && story.WorldId == worldId);

        private bool GameplayObjectivesValid(MapDefinition map)
        {
            var catalog = ScenarioCatalog;
            if (_gameplayValidationCatalog != catalog || _gameplayStoryRevision != RealmWorldStory.Revision ||
                _gameplayCatalogRevision != catalog.Revision)
            {
                _gameplayValidationCatalog = catalog;
                _gameplayStoryRevision = RealmWorldStory.Revision;
                _gameplayCatalogRevision = catalog.Revision;
                _validGameplayWorlds.Clear();
            }
            if (!_validGameplayWorlds.TryGetValue(map.Id, out bool valid))
                _validGameplayWorlds[map.Id] = valid = ScenarioValidation.ValidateGameplayObjectives(catalog, map.Id).Count == 0;
            return valid;
        }

        private static bool ObjectivePrerequisitesMet(GameplayObjectiveDefinition objective, string worldId, WorldProgress progress) =>
            (objective.PrerequisiteIds ?? Array.Empty<string>()).All(id => progress.HasGameplayObjective(worldId, id));

        internal bool RequiredGameplayObjectivesMet(MapDefinition map, WorldProgress progress)
        {
            var story = GameplayStory(map.Id);
            if (story?.GameplayObjectives == null || story.GameplayObjectives.Length == 0) return true;
            return GameplayObjectivesValid(map) && story.GameplayObjectives.All(objective =>
                objective.Kind != GameplayObjectiveKind.Main || progress.HasGameplayObjective(map.Id, objective.Id));
        }

        internal string GetGameplayObjective() =>
            GetGameplayObjective(Array.Find(CampaignWorlds, world => world != null && world.Id == Progress.CurrentMapId));

        internal string GetGameplayObjective(MapDefinition map)
        {
            if (map == null || map.IsEndless) return null;
            var story = GameplayStory(map.Id);
            if (story?.GameplayObjectives?.Length > 0 && GameplayObjectivesValid(map))
            {
                var next = story.GameplayObjectives.FirstOrDefault(objective => objective.Kind == GameplayObjectiveKind.Main &&
                    !Progress.HasGameplayObjective(map.Id, objective.Id) && ObjectivePrerequisitesMet(objective, map.Id, Progress));
                if (next != null) return next.Title;
            }
            return !ExplorationContent && !ScenariosEnabled && !IsCampaignWorldCompleted(map, Progress) &&
                FindNode(map, map.GuardianChallengeNodeId)?.Trigger == NodeTrigger.Boss ? "Defeat the world boss." : null;
        }

        private bool TryApplyGameplayObjectives(WorldProgress updated)
        {
            var story = GameplayStory(updated.CurrentMapId);
            if (story?.GameplayObjectives == null || story.GameplayObjectives.Length == 0) return true;
            var map = Array.Find(CampaignWorlds, world => world != null && world.Id == story.WorldId);
            if (map == null || !GameplayObjectivesValid(map)) return true;

            bool changed, any = false;
            do
            {
                changed = false;
                foreach (var objective in story.GameplayObjectives)
                {
                    if (updated.HasGameplayObjective(map.Id, objective.Id) ||
                        !ObjectivePrerequisitesMet(objective, map.Id, updated) ||
                        !ScenarioConditions.Evaluate(objective.Requirements, updated, _recoveryStarter, map.Id)) continue;
                    string entitlement = "gameplay-objective/" + WorldProgress.NodeKey(map.Id, objective.Id);
                    if (!ApplyScenarioReward(updated, objective.RewardId, entitlement)) return false;
                    updated.RecordGameplayObjective(map.Id, objective.Id);
                    AddEarnedAdOffer(updated, Core.Advertising.AdOpportunity.QuestCompletion);
                    changed = any = true;
                }
            } while (changed);

            if (any && !IsCampaignWorldCompleted(map, Progress)) ClaimWorldCompletion(updated, map);
            return true;
        }
    }
}
