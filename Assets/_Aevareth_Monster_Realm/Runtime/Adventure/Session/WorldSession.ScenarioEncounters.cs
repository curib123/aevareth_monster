using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public ScenarioSpawnDefinition GetScenarioSpawnDefinition(string id) => ScenariosEnabled ? ScenarioCatalog.FindScenarioSpawn(id) : null;

        private bool ScenarioScopeAvailable(string questId, string stageId, ScenarioRequirements requirements)
        {
            if (!ScenarioConditions.Evaluate(requirements, Progress, _recoveryStarter)) return false;
            if (string.IsNullOrEmpty(questId)) return string.IsNullOrEmpty(stageId);
            var quest = ScenarioCatalog.FindScenario(questId);
            return quest != null && quest.Enabled && Progress.GetScenarioStatus(questId) == ScenarioQuestStatus.Active &&
                (string.IsNullOrEmpty(stageId) || Progress.GetScenarioNode(questId) == stageId);
        }

        private bool ScenarioSpawnEligible(ScenarioSpawnDefinition spawn, string worldId)
        {
            if (spawn == null || !spawn.Enabled || spawn.WorldId != worldId || !IsScenarioWorldAvailable(Progress, worldId) ||
                !ScenarioScopeAvailable(spawn.QuestId, spawn.StageId, spawn.Requirements)) return false;
            if (spawn.Role == ScenarioSpawnRole.PrimaryNpc && spawn.QuestId != Progress.MainScenarioId) return false;
            if (!string.IsNullOrEmpty(spawn.EncounterId))
            {
                var encounter = ScenarioCatalog.FindScenarioEncounter(spawn.EncounterId);
                if (encounter == null || encounter.WorldId != worldId || encounter.LocationId != spawn.LocationId || !ScenarioEncounterAvailable(encounter)) return false;
            }
            return true;
        }

        public bool TryGetScenarioSpawnState(string worldId, string spawnId, out bool visible, out bool triggerNeeded)
        {
            visible = triggerNeeded = false;
            if (!ScenariosEnabled) return false;
            var spawn = ScenarioCatalog.FindScenarioSpawn(spawnId);
            if (spawn == null || spawn.WorldId != worldId) return false;
            if (!ScenarioSpawnEligible(spawn, worldId)) return true;
            if (spawn.Role == ScenarioSpawnRole.PrimaryNpc &&
                ScenarioSpawnSelector.SelectPrimary(ScenarioCatalog.ScenarioSpawns, value => ScenarioSpawnEligible(value, worldId)) != spawn) return true;
            visible = true;
            triggerNeeded = spawn.Role != ScenarioSpawnRole.Ambient;
            return true;
        }

        private string ScenarioOccurrence(ScenarioEncounterDefinition definition, bool nextTraining = true)
        {
            int counter = Progress.GetScenarioCounter("encounter:" + definition.Id);
            if (nextTraining && definition.RespawnPolicy == ScenarioEncounterRespawnPolicy.RepeatableTraining && counter < int.MaxValue) counter++;
            return ScenarioEncounterLifecycle.OccurrenceId(definition, Progress.GetScenarioNode(definition.QuestId), counter);
        }

        private bool ScenarioEncounterAvailable(ScenarioEncounterDefinition definition)
        {
            if (!ScenariosEnabled || definition == null || !definition.Enabled || !IsScenarioWorldAvailable(Progress, definition.WorldId) ||
                !ScenarioEncounterScopeAvailable(definition)) return false;
            if (definition.Monster != null && !definition.Monster.HasValidLevelPolicy) return false;
            bool claimedSpecies = definition.Monster != null && definition.Monster.Type == MonsterType.Legendary && HasClaimedHiddenLegendary(definition.Monster);
            if (claimedSpecies) return false;
            string occurrence = ScenarioOccurrence(definition);
            return ScenarioEncounterLifecycle.CanSpawn(definition, occurrence, true,
                Progress.HasScenarioEncounterResolved(definition.Id, occurrence), Progress.HasScenarioEncounterCaptured(definition.Id),
                string.IsNullOrEmpty(definition.CaptureOpportunityId) || Progress.HasScenarioCaptureOpportunity(definition.CaptureOpportunityId));
        }

        private bool ScenarioEncounterScopeAvailable(ScenarioEncounterDefinition definition)
        {
            if (!ScenarioScopeAvailable(definition.QuestId, definition.StageId, definition.Requirements)) return false;
            if (string.IsNullOrEmpty(definition.QuestId)) return true;
            var quest = ScenarioCatalog.FindScenario(definition.QuestId);
            var node = quest?.FindNode(Progress.GetScenarioNode(definition.QuestId));
            return node != null && node.Kind == ScenarioNodeKind.Encounter && node.EncounterId == definition.Id &&
                node.LocationId == definition.LocationId && quest.WorldId == definition.WorldId;
        }

        private ScenarioEncounterDefinition ScenarioEncounterFor(MapDefinition map, MapNodeDefinition node)
        {
            if (!ScenariosEnabled || map == null || node == null || string.IsNullOrEmpty(node.ScenarioEncounterId)) return null;
            var definition = ScenarioCatalog.FindScenarioEncounter(node.ScenarioEncounterId);
            return definition != null && definition.WorldId == map.Id && definition.LocationId == node.Id ? definition : null;
        }

        private bool HasScenarioNodeEvent(MapDefinition map, MapNodeDefinition node)
        {
            if (node.Trigger == NodeTrigger.Portal) return true;
            var quest = GetScenarioQuestAtLocation(map.Id, node.Id);
            var step = quest != null ? GetActiveScenarioNode(quest.Id) : null;
            if (step != null && step.Kind != ScenarioNodeKind.Encounter && step.Kind != ScenarioNodeKind.Complete) return true;
            if (!string.IsNullOrEmpty(node.ScenarioEncounterId))
            {
                var definition = ScenarioEncounterFor(map, node);
                return definition != null && ScenarioEncounterAvailable(definition) &&
                    (node.Trigger == NodeTrigger.Wild ? definition.Monster != null :
                    (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss) && node.TryGetTrainerTeam(out _, out _));
            }
            return false;
        }

        private NodeVisitResult VisitScenarioNode(MapDefinition map, MapNodeDefinition node)
        {
            if (!ValidateScenarioContent()) return NodeVisitResult.Locked;
            if (node.Trigger == NodeTrigger.Portal) return NodeVisitResult.Portal;
            if (GetScenarioActivity(map, node) != null) return NodeVisitResult.Dialogue;
            var definition = ScenarioEncounterFor(map, node);
            if (definition == null || !ScenarioEncounterAvailable(definition)) return NodeVisitResult.Empty;
            string occurrence = ScenarioOccurrence(definition);
            MonsterDefinition enemy = definition.Monster;
            int? level = null;
            if (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss)
            {
                if (!node.TryGetTrainerTeam(out var team, out string error)) { CommerceFail(error); return NodeVisitResult.Locked; }
                enemy = team[0].Monster;
                level = team[0].Level;
            }
            if (enemy == null || !enemy.HasValidLevelPolicy) { CommerceFail("This encounter needs a valid fixed monster and level policy."); return NodeVisitResult.Locked; }
            if (definition.RespawnPolicy == ScenarioEncounterRespawnPolicy.RepeatableTraining)
            {
                if (Progress.GetScenarioCounter("encounter:" + definition.Id) == int.MaxValue)
                { CommerceFail("This training counter has reached its supported limit."); return NodeVisitResult.Locked; }
            }
            if (enemy.Type == MonsterType.Legendary && !RecordHiddenLegendaryDiscovery(enemy)) return NodeVisitResult.Locked;
            Encounter = node.Trigger == NodeTrigger.Wild ? CreateWildEncounter(map, node, enemy, occurrence) :
                new EncounterContext(map, node, enemy, level, occurrence);
            return NodeVisitResult.Battle;
        }

        private bool PrepareScenarioBattle(WorldProgress updated)
        {
            if (string.IsNullOrEmpty(Encounter?.Node?.ScenarioEncounterId)) return true;
            var definition = ScenarioEncounterFor(Encounter.Map, Encounter.Node);
            if (definition == null || !ValidateScenarioCheckpoint(Encounter)) return CommerceFail("This scenario encounter is no longer available.");
            if (definition.RespawnPolicy == ScenarioEncounterRespawnPolicy.RepeatableTraining)
            {
                if (Encounter.ScenarioOccurrenceId != ScenarioOccurrence(definition)) return CommerceFail("This training occurrence is stale.");
                updated.AddScenarioCounter("encounter:" + definition.Id, 1);
            }
            return true;
        }

        private bool ValidateScenarioCheckpoint(EncounterContext context)
        {
            if (string.IsNullOrEmpty(context?.Node?.ScenarioEncounterId)) return string.IsNullOrEmpty(context?.ScenarioOccurrenceId);
            var definition = ScenarioEncounterFor(context.Map, context.Node);
            bool preparing = !HasPendingBattle && !ReferenceEquals(context, _activeBattleEncounter);
            if (definition == null || !definition.Enabled || string.IsNullOrEmpty(context.ScenarioOccurrenceId) ||
                context.ScenarioOccurrenceId != ScenarioOccurrence(definition, preparing) ||
                !ScenarioEncounterScopeAvailable(definition)) return false;
            if (!string.IsNullOrEmpty(definition.CaptureOpportunityId) && !Progress.HasScenarioCaptureOpportunity(definition.CaptureOpportunityId)) return false;
            if (context.Node.Trigger == NodeTrigger.Wild && (definition.Monster == null || definition.Monster.Id != context.Enemy?.Id)) return false;
            bool uniqueCapture = definition.RespawnPolicy == ScenarioEncounterRespawnPolicy.Once ||
                definition.RespawnPolicy == ScenarioEncounterRespawnPolicy.RetryUntilCaptured || context.Enemy.Type == MonsterType.Legendary;
            if (context.Enemy.Type == MonsterType.Legendary && HasClaimedHiddenLegendary(context.Enemy)) return false;
            return !uniqueCapture || !Progress.HasScenarioEncounterCaptured(definition.Id);
        }

        private bool ApplyScenarioBattleResult(WorldProgress updated, BattleState battle, bool victory, bool captured)
        {
            if (string.IsNullOrEmpty(Encounter.Node.ScenarioEncounterId)) return true;
            var definition = ScenarioEncounterFor(Encounter.Map, Encounter.Node);
            if (definition == null || !ValidateScenarioCheckpoint(Encounter)) return CommerceFail("The scenario battle needs its original active definition.");
            if (!victory) return true;
            updated.RecordScenarioEncounter(definition.Id, Encounter.ScenarioOccurrenceId, true, captured);
            if (captured) updated.ConsumeScenarioCaptureOpportunity(definition.CaptureOpportunityId);
            foreach (var quest in ScenarioCatalog.Scenarios)
            {
                if (quest == null || !quest.Enabled || Progress.GetScenarioStatus(quest.Id) != ScenarioQuestStatus.Active) continue;
                var node = quest.FindNode(Progress.GetScenarioNode(quest.Id));
                if (node == null || node.Kind != ScenarioNodeKind.Encounter || node.EncounterId != definition.Id) continue;
                if (node.EncounterGoal == ScenarioEncounterGoal.Capture && !captured) continue;
                if (!AdvanceScenario(updated, quest, node, null, battle)) return false;
            }
            return true;
        }
    }
}
