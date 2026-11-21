using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        internal RealmAdventureCatalog ScenarioCatalog => _adventureCatalog != null ? _adventureCatalog : RealmAdventureCatalog.Load();
        public bool ScenariosEnabled => ScenarioCatalog != null && ScenarioCatalog.ScenariosEnabled;
        private RealmAdventureCatalog _validatedScenarioCatalog;
        private int _validatedScenarioRevision = -1;
        private int _validatedCatalogRevision = -1;
        private string _scenarioConfigurationError;
        private readonly Dictionary<string, AdventureActivity> _scenarioActivities = new Dictionary<string, AdventureActivity>(StringComparer.Ordinal);
        private WorldProgress _scenarioActivityProgress;
        private int _scenarioActivityRevision = -1;
        private int _scenarioActivityCatalogRevision = -1;
        private MapDefinition[] _scenarioMaps;

        private bool ValidateScenarioContent()
        {
            var catalog = ScenarioCatalog;
            if (catalog == null || !catalog.ScenariosEnabled) return CommerceFail("Scenario content is not enabled.");
            if (_validatedScenarioCatalog != catalog || _validatedScenarioRevision != RealmWorldStory.Revision || _validatedCatalogRevision != catalog.Revision)
            {
                var errors = ScenarioValidation.Validate(catalog, _scenarioMaps, _recoveryCatalog, _adventureCommerce);
                _scenarioConfigurationError = errors.Count == 0 ? string.Empty : errors[0];
                _validatedScenarioCatalog = catalog;
                _validatedScenarioRevision = RealmWorldStory.Revision;
                _validatedCatalogRevision = catalog.Revision;
            }
            if (!string.IsNullOrEmpty(_scenarioConfigurationError)) return CommerceFail(_scenarioConfigurationError);
            if (!string.IsNullOrEmpty(Progress.MainScenarioId))
            {
                var main = catalog.FindScenario(Progress.MainScenarioId);
                if (main == null || !main.Enabled || main.Kind != ScenarioQuestKind.Main || Progress.GetScenarioStatus(main.Id) != ScenarioQuestStatus.Active)
                    return CommerceFail("The saved main quest needs its original kind and active definition.");
            }
            foreach (string id in Progress.ScenarioQuestIds)
            {
                if (Progress.GetScenarioStatus(id) != ScenarioQuestStatus.Active) continue;
                var quest = catalog.FindScenario(id);
                if (quest == null || !quest.Enabled || quest.FindNode(Progress.GetScenarioNode(id)) == null)
                    return CommerceFail("An active saved quest needs its original definition or an explicit migration: " + id);
                if (quest.Kind == ScenarioQuestKind.Main && Progress.MainScenarioId != id)
                    return CommerceFail("The saved main quest cursor conflicts with its quest state.");
            }
            return true;
        }

        private bool ScenarioCommandReady() => ValidateScenarioContent() &&
            (!IsTravelling && Encounter == null && !HasPendingBattle || CommerceFail("Finish the current journey action first."));

        private ScenarioQuestDefinition NextMainScenario(WorldProgress progress)
        {
            ScenarioQuestDefinition next = null;
            foreach (var quest in ScenarioCatalog.Scenarios)
            {
                if (quest == null || !quest.Enabled || quest.Kind != ScenarioQuestKind.Main ||
                    progress.GetScenarioStatus(quest.Id) != ScenarioQuestStatus.Inactive ||
                    !progress.IsScenarioWorldUnlocked(quest.WorldId) || !ScenarioConditions.Evaluate(quest.Prerequisites, progress, _recoveryStarter)) continue;
                if (next == null || CompareScenarioOrder(quest, next) < 0) next = quest;
            }
            return next;
        }

        private static int CompareScenarioOrder(ScenarioQuestDefinition first, ScenarioQuestDefinition second)
        {
            int world = Array.IndexOf(PostgameRules.WorldIds, first.WorldId).CompareTo(Array.IndexOf(PostgameRules.WorldIds, second.WorldId));
            if (world != 0) return world;
            int order = first.Order.CompareTo(second.Order);
            return order != 0 ? order : string.CompareOrdinal(first.Id, second.Id);
        }

        private bool TryInitializeScenarios()
        {
            if (!ValidateScenarioContent()) return false;
            var updated = Progress.Copy();
            bool advanced = false;
            foreach (string id in Progress.ScenarioQuestIds)
            {
                if (Progress.GetScenarioStatus(id) != ScenarioQuestStatus.Active) continue;
                var quest = ScenarioCatalog.FindScenario(id);
                var node = quest.FindNode(Progress.GetScenarioNode(id));
                if (!HasPriorScenarioCapture(updated, node)) continue;
                if (!ResolveEnteredScenarioNode(updated, quest, node, null, 32)) return false;
                advanced = true;
            }
            if (!advanced && !string.IsNullOrEmpty(Progress.MainScenarioId)) return true;
            if (!ActivateNextMainScenario(updated, 32)) return false;
            if (!advanced && string.IsNullOrEmpty(updated.MainScenarioId) && updated.ScenarioQuestCount == Progress.ScenarioQuestCount) return true;
            return CommitCommerce(updated);
        }

        private bool ActivateNextMainScenario(WorldProgress updated, int remaining)
        {
            while (string.IsNullOrEmpty(updated.MainScenarioId))
            {
                var quest = NextMainScenario(updated);
                if (quest == null) return true;
                if (--remaining < 0) return CommerceFail("Too many automatic quest completions. Split the configured chain.");
                updated.SetScenarioProgress(quest.Id, ScenarioQuestStatus.Active, quest.EntryNodeId);
                updated.MainScenarioId = quest.Id;
                var node = quest.FindNode(quest.EntryNodeId);
                if (node == null) return CommerceFail("This quest has no valid entry step.");
                if (!ResolveEnteredScenarioNode(updated, quest, node, null, remaining)) return false;
            }
            return true;
        }

        public bool TryStartScenario(string questId, string transactionId)
        {
            string operation = "scenario-start:" + questId;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            if (!ScenarioCommandReady()) return false;
            var quest = ScenarioCatalog.FindScenario(questId);
            if (quest == null || !quest.Enabled || Progress.GetScenarioStatus(questId) != ScenarioQuestStatus.Inactive ||
                !Progress.IsScenarioWorldUnlocked(quest.WorldId) || !ScenarioConditions.Evaluate(quest.Prerequisites, Progress, _recoveryStarter))
                return CommerceFail("This quest is not available.");
            if (quest.Kind == ScenarioQuestKind.Main && (!string.IsNullOrEmpty(Progress.MainScenarioId) || NextMainScenario(Progress)?.Id != questId))
                return CommerceFail("Continue the active main quest first.");
            if (quest.Kind != ScenarioQuestKind.Main && Progress.CurrentMapId != quest.WorldId)
                return CommerceFail("Visit this quest's world before accepting it.");
            var updated = Progress.Copy();
            updated.SetScenarioProgress(questId, ScenarioQuestStatus.Active, quest.EntryNodeId);
            if (quest.Kind == ScenarioQuestKind.Main) updated.MainScenarioId = questId;
            var entry = quest.FindNode(quest.EntryNodeId);
            if (entry == null) return CommerceFail("This quest has no valid entry step.");
            if (!ResolveEnteredScenarioNode(updated, quest, entry, null, 32)) return false;
            if (!ActivateNextMainScenario(updated, 32)) return false;
            updated.RecordCommerceReceipt(transactionId, operation);
            return CommitCommerce(updated);
        }

        public bool CanStartScenario(string questId)
        {
            if (!ScenariosEnabled || IsTravelling || Encounter != null || HasPendingBattle) return false;
            var quest = ScenarioCatalog.FindScenario(questId);
            if (quest == null || !quest.Enabled || Progress.GetScenarioStatus(questId) != ScenarioQuestStatus.Inactive ||
                !Progress.IsScenarioWorldUnlocked(quest.WorldId) || !ScenarioConditions.Evaluate(quest.Prerequisites, Progress, _recoveryStarter)) return false;
            var entry = quest.FindNode(quest.EntryNodeId);
            if (entry == null || HasPriorScenarioCapture(Progress, entry) && !entry.AcceptPriorAcquisition) return false;
            return quest.Kind == ScenarioQuestKind.Main
                ? string.IsNullOrEmpty(Progress.MainScenarioId) && NextMainScenario(Progress)?.Id == questId
                : Progress.CurrentMapId == quest.WorldId;
        }

        public bool TryTrackScenario(string questId, string transactionId)
        {
            string operation = "scenario-track:" + questId;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            if (!ScenarioCommandReady()) return false;
            if (!string.IsNullOrEmpty(questId) && Progress.GetScenarioStatus(questId) != ScenarioQuestStatus.Active)
                return CommerceFail("Track an active quest.");
            var updated = Progress.Copy();
            updated.TrackedScenarioId = questId ?? string.Empty;
            updated.RecordCommerceReceipt(transactionId, operation);
            return CommitCommerce(updated);
        }

        public ScenarioNode GetActiveScenarioNode(string questId)
        {
            if (!ScenariosEnabled || Progress.GetScenarioStatus(questId) != ScenarioQuestStatus.Active) return null;
            var quest = ScenarioCatalog.FindScenario(questId);
            return quest != null && quest.Enabled ? quest.FindNode(Progress.GetScenarioNode(questId)) : null;
        }

        public ScenarioQuestDefinition GetScenarioQuestAtLocation(string worldId, string locationId)
        {
            if (!ScenariosEnabled) return null;
            ScenarioQuestDefinition selected = null;
            foreach (var quest in ScenarioCatalog.Scenarios)
            {
                var node = quest != null && quest.WorldId == worldId ? GetActiveScenarioNode(quest.Id) : null;
                if (node == null || node.LocationId != locationId) continue;
                if (selected == null || quest.Id == Progress.MainScenarioId ||
                    selected.Id != Progress.MainScenarioId && CompareScenarioOrder(quest, selected) < 0) selected = quest;
            }
            return selected;
        }

        public string GetMainScenarioObjective() => GetActiveScenarioNode(Progress.MainScenarioId)?.Objective ?? string.Empty;
        public string GetTrackedScenarioObjective() => GetActiveScenarioNode(Progress.TrackedScenarioId)?.Objective ?? string.Empty;

        public bool TryCompleteScenarioNode(string questId, string expectedNodeId, string transitionId, string transactionId)
        {
            string operation = "scenario-step:" + questId + ":" + expectedNodeId + ":" + transitionId;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            if (!ScenarioCommandReady()) return false;
            var quest = ScenarioCatalog.FindScenario(questId);
            var node = GetActiveScenarioNode(questId);
            if (quest == null || node == null || node.Id != expectedNodeId) return CommerceFail("This action belongs to an earlier quest step.");
            if (node.Kind == ScenarioNodeKind.Encounter || node.Kind == ScenarioNodeKind.Complete)
                return CommerceFail("This step is completed by its authoritative outcome.");
            if (Progress.CurrentMapId != quest.WorldId || !Progress.IsScenarioWorldUnlocked(quest.WorldId) ||
                !string.IsNullOrEmpty(node.LocationId) && Progress.GetCurrentNodeId(quest.WorldId) != node.LocationId)
                return CommerceFail("Reach this quest's location first.");
            var updated = Progress.Copy();
            if (!AdvanceScenario(updated, quest, node, transitionId, null)) return false;
            updated.RecordCommerceReceipt(transactionId, operation);
            return CommitCommerce(updated);
        }

        private bool ApplyScenarioNodeEffects(WorldProgress updated, ScenarioQuestDefinition quest, ScenarioNode node, BattleState battle)
        {
            if (updated.HasCompletedScenarioNode(quest.Id, node.Id)) return true;
            if (!ScenarioEffects.TryApply(updated, node.GrantedFlags, node.WorldUnlockIds, node.CounterEffects, out string error, node.WorldCompletionIds)) return CommerceFail(error);
            return ApplyScenarioReward(updated, node.RewardId, "quest:" + quest.Id + "/node:" + node.Id, battle);
        }

        private bool FinishScenario(WorldProgress updated, ScenarioQuestDefinition quest, ScenarioNode node, BattleState battle)
        {
            if (node.Kind != ScenarioNodeKind.Complete || (node.Transitions?.Length ?? 0) != 0) return CommerceFail("This quest needs a terminal completion step.");
            if (!ApplyScenarioNodeEffects(updated, quest, node, battle) ||
                !node.Failure && !ApplyScenarioReward(updated, quest.CompletionRewardId, "quest:" + quest.Id + "/complete", battle)) return false;
            updated.CompleteScenarioNode(quest.Id, node.Id);
            updated.SetScenarioProgress(quest.Id, node.Failure ? ScenarioQuestStatus.Failed : ScenarioQuestStatus.Completed, node.Id);
            return true;
        }

        private bool AdvanceScenario(WorldProgress updated, ScenarioQuestDefinition quest, ScenarioNode node, string transitionId, BattleState battle, int remaining = 32)
        {
            if (remaining <= 0) return CommerceFail("Too many automatic scenario transitions. Split the configured chain.");
            if (!ApplyScenarioNodeEffects(updated, quest, node, battle)) return false;
            if (!ScenarioTransitions.TrySelect(node, transitionId, updated, out var edge, out string error, _recoveryStarter)) return CommerceFail(error);
            if (edge == null) return CommerceFail("This step has no continuation.");
            if (node.Kind == ScenarioNodeKind.Choice)
            {
                string key = ScenarioQuestDefinition.ChoiceKey(quest.Id, node.Id);
                string previousChoice = updated.GetScenarioChoice(key);
                if (!string.IsNullOrEmpty(previousChoice) && previousChoice != edge.Id) return CommerceFail("This choice is already permanently recorded.");
                updated.SetScenarioChoice(key, edge.Id);
            }
            if (!updated.HasCompletedScenarioNode(quest.Id, node.Id) &&
                !ScenarioEffects.TryApply(updated, edge.GrantedFlags, edge.WorldUnlockIds, edge.CounterEffects, out error, edge.WorldCompletionIds)) return CommerceFail(error);
            if (!ApplyScenarioReward(updated, edge.RewardId, "quest:" + quest.Id + "/choice:" + node.Id, battle)) return false;
            var next = quest.FindNode(edge.ToNodeId);
            if (next == null) return CommerceFail("The next quest step is unavailable.");
            updated.CompleteScenarioNode(quest.Id, node.Id);
            updated.SetScenarioProgress(quest.Id, ScenarioQuestStatus.Active, next.Id);
            if (!ResolveEnteredScenarioNode(updated, quest, next, battle, remaining - 1)) return false;
            return ActivateNextMainScenario(updated, remaining - 1);
        }

        private bool HasPriorScenarioCapture(WorldProgress progress, ScenarioNode node)
        {
            if (node == null || node.Kind != ScenarioNodeKind.Encounter || node.EncounterGoal != ScenarioEncounterGoal.Capture) return false;
            var definition = ScenarioCatalog.FindScenarioEncounter(node.EncounterId);
            return definition?.Monster != null && progress.HasAcquiredScenarioMonster(definition.Monster.Id, _recoveryStarter);
        }

        private bool ResolveEnteredScenarioNode(WorldProgress updated, ScenarioQuestDefinition quest, ScenarioNode node, BattleState battle, int remaining)
        {
            if (node.Kind == ScenarioNodeKind.Complete) return FinishScenario(updated, quest, node, battle);
            if (!HasPriorScenarioCapture(updated, node)) return true;
            if (!node.AcceptPriorAcquisition)
                return CommerceFail("This capture target was already acquired. The quest needs its configured ownership alternative.");
            return AdvanceScenario(updated, quest, node, null, battle, remaining);
        }

        public bool TrySelectScenarioEnding(string groupId, string transactionId)
        {
            string operation = "scenario-ending:" + groupId;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            if (!ScenarioCommandReady()) return false;
            var updated = Progress.Copy();
            if (string.IsNullOrEmpty(updated.GetScenarioEnding(groupId)))
            {
                var ending = ScenarioEndings.Select(ScenarioCatalog, updated, groupId, out string error, _recoveryStarter);
                if (ending == null) return CommerceFail(string.IsNullOrEmpty(error) ? "No ending is available yet." : error);
                if (!ApplyScenarioReward(updated, ending.RewardId, "ending:" + groupId)) return false;
                updated.SetScenarioEnding(groupId, ending.Id);
            }
            updated.RecordCommerceReceipt(transactionId, operation);
            return CommitCommerce(updated);
        }

        public AdventureActivity GetScenarioActivity(MapDefinition map, MapNodeDefinition location)
        {
            if (!ScenariosEnabled || map == null || location == null) return null;
            if (_scenarioActivityProgress != Progress || _scenarioActivityRevision != RealmWorldStory.Revision || _scenarioActivityCatalogRevision != ScenarioCatalog.Revision)
            {
                _scenarioActivities.Clear();
                _scenarioActivityProgress = Progress;
                _scenarioActivityRevision = RealmWorldStory.Revision;
                _scenarioActivityCatalogRevision = ScenarioCatalog.Revision;
            }
            string cacheKey = WorldProgress.NodeKey(map.Id, location.Id);
            if (_scenarioActivities.TryGetValue(cacheKey, out var cached)) return cached;
            var quest = GetScenarioQuestAtLocation(map.Id, location.Id);
            var node = quest != null ? GetActiveScenarioNode(quest.Id) : null;
            if (node == null || node.Kind == ScenarioNodeKind.Encounter || node.Kind == ScenarioNodeKind.Complete) return null;
            var preview = Progress.Copy();
            string previousError = LastError;
            bool validPreview;
            try { validPreview = ApplyScenarioNodeEffects(preview, quest, node, null); }
            finally { LastError = previousError; }
            if (!validPreview) return null;
            var choices = new List<AdventureChoice>();
            foreach (var edge in node.Transitions ?? Array.Empty<ScenarioTransition>())
                if (edge != null && ScenarioConditions.Evaluate(edge.Conditions, preview, _recoveryStarter)) choices.Add(new AdventureChoice
                { Id = edge.Id, Caption = string.IsNullOrEmpty(edge.ChoiceText) ? "Continue" : edge.ChoiceText,
                    Response = string.IsNullOrEmpty(edge.Response) ? node.Response : edge.Response, Correct = true });
            var activity = new AdventureActivity { Id = "scenario:" + quest.Id + "/" + node.Id, MapId = map.Id, NodeId = location.Id,
                Title = string.IsNullOrEmpty(node.Title) ? quest.Title : node.Title,
                Prompt = string.IsNullOrEmpty(node.Prompt) ? node.Objective : node.Prompt, Objective = node.Objective,
                Speaker = string.IsNullOrEmpty(node.Speaker) ? location.Speaker : node.Speaker,
                Kind = node.Kind == ScenarioNodeKind.Choice ? AdventureKind.Choice : AdventureKind.Quest,
                Choices = choices.ToArray(), QuestId = quest.Id };
            _scenarioActivities[cacheKey] = activity;
            return activity;
        }

        public bool TryResolveScenarioActivity(string activityId, string choiceId, string transactionId)
        {
            foreach (var quest in ScenarioCatalog?.Scenarios ?? Array.Empty<ScenarioQuestDefinition>())
                foreach (var node in quest?.Nodes ?? Array.Empty<ScenarioNode>())
                    if (node != null && activityId == "scenario:" + quest.Id + "/" + node.Id)
                    {
                        bool saved = TryCompleteScenarioNode(quest.Id, node.Id, choiceId, transactionId);
                        _adventureResponseId = activityId;
                        var edge = Array.Find(node.Transitions ?? Array.Empty<ScenarioTransition>(), value => value != null && value.Id == choiceId);
                        _adventureResponse = saved ? !string.IsNullOrEmpty(edge?.Response) ? edge.Response : node.Response ?? string.Empty : LastError;
                        return saved;
                    }
            return CommerceFail("This scenario action is unavailable.");
        }

        private bool IsScenarioActivityComplete(string id)
        {
            foreach (var quest in ScenarioCatalog?.Scenarios ?? Array.Empty<ScenarioQuestDefinition>())
                foreach (var node in quest?.Nodes ?? Array.Empty<ScenarioNode>())
                    if (node != null && id == "scenario:" + quest.Id + "/" + node.Id)
                        return Progress.HasCompletedScenarioNode(quest.Id, node.Id);
            return false;
        }
    }
}
