using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Read-only content checks. Structural reachability is distinct from a simulated conditional playthrough.</summary>
    public static class ScenarioValidation
    {
        public static IReadOnlyList<string> Validate(RealmAdventureCatalog catalog, MapDefinition[] maps = null,
            MonsterDefinition[] monsters = null, CommerceCatalog commerce = null, bool includeDisabled = false)
        {
            var errors = new List<string>();
            if (catalog == null) { errors.Add("The scenario catalog is missing."); return errors; }
            errors.AddRange(ValidateGameplayObjectives(catalog, null, monsters, commerce));
            if (!catalog.HasValidWorldStories()) errors.Add("World story assets have duplicate identities or invalid world ownership.");
            CheckIds(catalog.Scenarios, row => row?.Id, "quest", errors);
            CheckIds(catalog.ScenarioRewards, row => row?.Id, "reward", errors);
            CheckIds(catalog.ScenarioSpawns, row => row?.Id, "spawn", errors);
            CheckIds(catalog.ScenarioEncounters, row => row?.Id, "encounter", errors);
            CheckIds(catalog.ScenarioEndings, row => row?.Id, "ending", errors);

            foreach (var world in catalog.WorldStories)
            {
                if (world == null) continue;
                foreach (var quest in world.Scenarios ?? Array.Empty<ScenarioQuestDefinition>())
                    if (quest != null && quest.WorldId != world.WorldId) errors.Add("Quest " + quest.Id + " belongs to a different world asset.");
                foreach (var spawn in world.ScenarioSpawns ?? Array.Empty<ScenarioSpawnDefinition>())
                    if (spawn != null && spawn.WorldId != world.WorldId) errors.Add("Spawn " + spawn.Id + " belongs to a different world asset.");
                foreach (var encounter in world.ScenarioEncounters ?? Array.Empty<ScenarioEncounterDefinition>())
                    if (encounter != null && encounter.WorldId != world.WorldId) errors.Add("Encounter " + encounter.Id + " belongs to a different world asset.");
                foreach (var reward in world.ScenarioRewards ?? Array.Empty<ScenarioReward>())
                    if (reward != null)
                    {
                        CheckUnlockOrder(catalog, world.WorldId, reward.WorldUnlocks, "Reward " + reward.Id, errors);
                        CheckWorldCompletions(world.WorldId, reward.WorldCompletions, "Reward " + reward.Id, errors);
                    }
                foreach (var ending in world.ScenarioEndings ?? Array.Empty<ScenarioEndingDefinition>())
                    if (ending != null && (includeDisabled || ending.Enabled))
                        CheckReward(ending.RewardId, "Ending " + ending.Id, catalog, errors, world.WorldId);
            }

            foreach (var quest in catalog.Scenarios)
            {
                if (quest == null || !includeDisabled && !quest.Enabled) continue;
                string owner = "Quest " + quest.Id;
                if (!Enum.IsDefined(typeof(ScenarioQuestKind), quest.Kind)) errors.Add(owner + " has an invalid kind.");
                if (catalog.FindQuest(quest.Id) != null) errors.Add(owner + " reuses a retained legacy quest identity.");
                CheckWorld(quest.WorldId, owner, errors);
                CheckRequirements(quest.Prerequisites, owner, catalog, monsters, commerce, errors);
                CheckReward(quest.CompletionRewardId, owner, catalog, errors, quest.WorldId, CompletionHasBattleContext(quest));
                foreach (var condition in Clauses(quest.Prerequisites))
                {
                    if (condition == null || !IsQuestCondition(condition.Kind)) continue;
                    if (condition.Key == quest.Id && Contains(quest.Prerequisites?.All, condition))
                        errors.Add(owner + " requires its own state before it can start.");
                    var dependency = catalog.FindScenario(condition.Key);
                    if (quest.Kind == ScenarioQuestKind.Main && dependency != null && dependency.Kind != ScenarioQuestKind.Main)
                        errors.Add(owner + " cannot require an optional quest to start.");
                    if (quest.Kind == ScenarioQuestKind.Main && condition.Kind == ScenarioConditionKind.QuestActive &&
                        Contains(quest.Prerequisites?.All, condition)) errors.Add(owner + " cannot require another simultaneously active main quest.");
                }
                CheckGraph(quest, catalog, maps, monsters, commerce, errors);
            }
            CheckQuestCycles(catalog, includeDisabled, errors);
            CheckIndependentQuestLocations(catalog, includeDisabled, errors);

            foreach (var spawn in catalog.ScenarioSpawns)
            {
                if (spawn == null || !includeDisabled && !spawn.Enabled) continue;
                string owner = "Spawn " + spawn.Id;
                CheckLocation(spawn.WorldId, spawn.LocationId, owner, maps, errors);
                CheckRequirements(spawn.Requirements, owner, catalog, monsters, commerce, errors);
                CheckBinding(spawn.QuestId, spawn.StageId, spawn.WorldId, owner, catalog, errors);
                if (!Enum.IsDefined(typeof(ScenarioSpawnRole), spawn.Role)) errors.Add(owner + " has an invalid role.");
                var quest = catalog.FindScenario(spawn.QuestId);
                var stage = quest?.FindNode(spawn.StageId);
                if (stage != null && stage.LocationId != spawn.LocationId)
                    errors.Add(owner + " must use its quest stage's authored location.");
                if (spawn.Role == ScenarioSpawnRole.PrimaryNpc && (quest == null || quest.Kind != ScenarioQuestKind.Main))
                    errors.Add(owner + " must bind a main quest to be a primary NPC.");
                if (spawn.Role == ScenarioSpawnRole.PrimaryNpc && stage != null && !string.IsNullOrEmpty(stage.ActorId) && stage.ActorId != spawn.Id)
                    errors.Add(owner + " conflicts with its quest stage's primary actor identity.");
                if (spawn.Role != ScenarioSpawnRole.Ambient && string.IsNullOrWhiteSpace(spawn.QuestId))
                    errors.Add(owner + " needs a quest and stage binding.");
                if (spawn.Role == ScenarioSpawnRole.Encounter || !string.IsNullOrEmpty(spawn.EncounterId))
                {
                    var encounter = catalog.FindScenarioEncounter(spawn.EncounterId);
                    if (encounter == null || !encounter.Enabled || encounter.WorldId != spawn.WorldId || encounter.LocationId != spawn.LocationId)
                        errors.Add(owner + " needs an enabled encounter at the same location.");
                }
            }

            foreach (var encounter in catalog.ScenarioEncounters)
            {
                if (encounter == null || !includeDisabled && !encounter.Enabled) continue;
                string owner = "Encounter " + encounter.Id;
                var node = CheckLocation(encounter.WorldId, encounter.LocationId, owner, maps, errors);
                CheckRequirements(encounter.Requirements, owner, catalog, monsters, commerce, errors);
                CheckBinding(encounter.QuestId, encounter.StageId, encounter.WorldId, owner, catalog, errors,
                    encounter.RespawnPolicy == ScenarioEncounterRespawnPolicy.OncePerQuestStage);
                var questStage = catalog.FindScenario(encounter.QuestId)?.FindNode(encounter.StageId);
                if (questStage != null && (questStage.Kind != ScenarioNodeKind.Encounter || questStage.EncounterId != encounter.Id ||
                    questStage.LocationId != encounter.LocationId)) errors.Add(owner + " must match its bound quest's encounter step.");
                if (!Enum.IsDefined(typeof(ScenarioEncounterRespawnPolicy), encounter.RespawnPolicy)) errors.Add(owner + " has an invalid respawn policy.");
                if (encounter.RespawnPolicy == ScenarioEncounterRespawnPolicy.OncePerQuestStage && string.IsNullOrEmpty(encounter.QuestId))
                    errors.Add(owner + " needs a quest binding for a per-stage occurrence.");
                if (string.IsNullOrEmpty(encounter.QuestId) && encounter.RespawnPolicy == ScenarioEncounterRespawnPolicy.RepeatableTraining &&
                    (encounter.Requirements == null || (encounter.Requirements.All?.Length ?? 0) + (encounter.Requirements.Any?.Length ?? 0) +
                     (encounter.Requirements.None?.Length ?? 0) == 0)) errors.Add(owner + " needs explicit unlock conditions for questless training.");
                if (!string.IsNullOrEmpty(encounter.CaptureOpportunityId) && !ValidId(encounter.CaptureOpportunityId))
                    errors.Add(owner + " has an invalid capture opportunity identity.");
                if (node != null)
                {
                    if (node.ScenarioEncounterId != encounter.Id)
                        errors.Add(owner + " needs a matching ScenarioEncounterId on its map location.");
                    if (node.Trigger == NodeTrigger.Wild && encounter.Monster == null)
                        errors.Add(owner + " needs its own explicit monster; map fallbacks and random pools are not scenario content.");
                    if (node.Trigger != NodeTrigger.Wild && node.Trigger != NodeTrigger.Trainer && node.Trigger != NodeTrigger.Boss)
                        errors.Add(owner + " is not bound to a battle location.");
                    if ((node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss) && !node.TryGetTrainerTeam(out _, out string teamError))
                        errors.Add(owner + ": " + teamError);
                }
                if (encounter.Monster != null && encounter.Monster.IsRetired)
                    errors.Add(owner + " references a removed monster.");
                if (encounter.Monster != null && monsters != null && Array.Find(monsters, m => m != null && m.Id == encounter.Monster.Id) == null)
                    errors.Add(owner + " references a monster outside the catalog.");
                if (encounter.Monster != null && !encounter.Monster.HasValidLevelPolicy)
                    errors.Add(owner + " references a monster with an invalid encounter level policy.");
            }

            foreach (var reward in catalog.ScenarioRewards)
            {
                if (reward == null) continue;
                string owner = "Reward " + reward.Id;
                if (reward.PlayerExperience < 0 || reward.MonsterExperience < 0 || reward.Coins < 0 || reward.Crystals < 0)
                    errors.Add(owner + " has a negative amount.");
                if (!Enum.IsDefined(typeof(RewardMonsterExperienceMode), reward.ExperienceMode)) errors.Add(owner + " has an invalid EXP recipient mode.");
                var itemIds = new HashSet<string>(StringComparer.Ordinal);
                foreach (var item in reward.Items ?? Array.Empty<ItemGrant>())
                    if (item == null || string.IsNullOrWhiteSpace(item.ItemId) || item.Count <= 0 || !itemIds.Add(item.ItemId) ||
                        commerce != null && commerce.FindItem(item.ItemId) == null) errors.Add(owner + " has an invalid, duplicate or unknown item grant.");
                CheckEffects(reward.Flags, reward.WorldUnlocks, null, owner, errors);
                CheckWorldCompletions(null, reward.WorldCompletions, owner, errors);
                CheckTokens(reward.Achievements, owner + " achievement", errors);
                foreach (string achievement in reward.Achievements ?? Array.Empty<string>())
                    if (achievement != null && achievement.StartsWith(WorldProgress.GameplayProofPrefix, StringComparison.Ordinal))
                        errors.Add(owner + " uses a reserved gameplay proof identity.");
                CheckTokens(reward.CaptureOpportunities, owner + " capture opportunity", errors);
            }

            var fallbackGroups = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ending in catalog.ScenarioEndings)
            {
                if (ending == null || !includeDisabled && !ending.Enabled) continue;
                string owner = "Ending " + ending.Id;
                if (!ValidId(ending.GroupId)) errors.Add(owner + " needs a stable group identity.");
                if (ending.Fallback && !fallbackGroups.Add(ending.GroupId ?? string.Empty)) errors.Add(owner + " duplicates its group's fallback.");
                CheckRequirements(ending.Conditions, owner, catalog, monsters, commerce, errors);
                CheckReward(ending.RewardId, owner, catalog, errors);
            }
            return errors;
        }

        /// <summary>Validates world-scoped automatic objectives independently of the scenario opt-in.</summary>
        public static IReadOnlyList<string> ValidateGameplayObjectives(RealmAdventureCatalog catalog, string worldId = null) =>
            ValidateGameplayObjectives(catalog, worldId, null, null);

        private static IReadOnlyList<string> ValidateGameplayObjectives(RealmAdventureCatalog catalog, string worldId,
            MonsterDefinition[] monsters, CommerceCatalog commerce)
        {
            var errors = new List<string>();
            if (catalog == null) { errors.Add("The gameplay objective catalog is missing."); return errors; }
            foreach (var story in catalog.WorldStories)
            {
                if (story == null || worldId != null && story.WorldId != worldId ||
                    story.GameplayObjectives == null || story.GameplayObjectives.Length == 0) continue;
                string owner = "Gameplay objectives for " + story.WorldId;
                if (story.GameplayProgressionVersion != 1) errors.Add(owner + " use an unsupported configuration version.");
                var map = Array.Find(catalog.Worlds ?? Array.Empty<MapDefinition>(), candidate => candidate != null && candidate.Id == story.WorldId);
                if (!ValidId(story.WorldId) || map == null) errors.Add(owner + " reference an unknown world.");
                int worldOwners = 0;
                foreach (var candidate in catalog.WorldStories)
                    if (candidate != null && candidate.WorldId == story.WorldId) worldOwners++;
                if (worldOwners > 1) errors.Add(owner + " have duplicate world assets.");

                CheckIds(story.GameplayObjectives, objective => objective?.Id, owner, errors);
                var index = new Dictionary<string, GameplayObjectiveDefinition>(StringComparer.Ordinal);
                var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var objective in story.GameplayObjectives)
                {
                    if (objective == null || !ValidId(objective.Id) || index.ContainsKey(objective.Id)) continue;
                    index.Add(objective.Id, objective);
                    edges.Add(objective.Id, new List<string>());
                }
                foreach (var objective in index.Values)
                {
                    string label = owner + "/" + objective.Id;
                    if (string.IsNullOrWhiteSpace(objective.Title)) errors.Add(label + " needs a title.");
                    if (!Enum.IsDefined(typeof(GameplayObjectiveKind), objective.Kind)) errors.Add(label + " has an invalid kind.");
                    CheckTokens(objective.PrerequisiteIds, label + " prerequisite", errors);
                    foreach (string id in objective.PrerequisiteIds ?? Array.Empty<string>())
                        CheckGameplayDependency(objective, id, true, label, index, edges, errors);

                    var conditions = objective.Requirements;
                    if ((conditions?.All?.Length ?? 0) + (conditions?.Any?.Length ?? 0) + (conditions?.None?.Length ?? 0) == 0)
                        errors.Add(label + " needs at least one completion requirement.");
                    CheckRequirements(conditions, label, catalog, monsters, commerce, errors);
                    foreach (var condition in Clauses(conditions))
                    {
                        if (!ScenarioConditions.IsValid(condition)) continue;
                        if (condition.Kind == ScenarioConditionKind.GameplayObjectiveCompleted)
                            CheckGameplayDependency(objective, condition.Key, Contains(conditions.All, condition), label, index, edges, errors);
                        else CheckGameplayCondition(condition, map, monsters, label, errors);
                    }

                    CheckReward(objective.RewardId, label, catalog, errors, story.WorldId);
                    var reward = catalog.FindScenarioReward(objective.RewardId);
                    if (reward != null && ((reward.WorldUnlocks?.Length ?? 0) > 0 || (reward.WorldCompletions?.Length ?? 0) > 0))
                        errors.Add(label + " must leave world unlocks and completions to campaign progression.");
                }
                if (HasCycle(edges)) errors.Add(owner + " contain a mandatory prerequisite cycle.");
            }
            return errors;
        }

        private static void CheckGameplayDependency(GameplayObjectiveDefinition objective, string id, bool mandatory, string owner,
            Dictionary<string, GameplayObjectiveDefinition> index, Dictionary<string, List<string>> edges, List<string> errors)
        {
            if (!ValidId(id) || !index.TryGetValue(id, out var dependency))
            { errors.Add(owner + " requires an unknown objective " + (id ?? "<null>") + " in its own world."); return; }
            if (id == objective.Id) errors.Add(owner + " references its own completion.");
            if (objective.Kind == GameplayObjectiveKind.Main && dependency.Kind != GameplayObjectiveKind.Main)
                errors.Add(owner + " cannot depend on an optional or hidden objective.");
            if (mandatory) edges[objective.Id].Add(id);
        }

        private static void CheckGameplayCondition(ScenarioCondition condition, MapDefinition map, MonsterDefinition[] monsters,
            string owner, List<string> errors)
        {
            switch (condition.Kind)
            {
                case ScenarioConditionKind.DefeatedMonster:
                case ScenarioConditionKind.CapturedMonster:
                case ScenarioConditionKind.ResolvedMonster:
                    if (monsters != null && Array.Find(monsters,
                        monster => monster != null && !monster.IsRetired && monster.Id == condition.Key) == null)
                        errors.Add(owner + " requires an unknown or retired monster " + condition.Key + ".");
                    break;
                case ScenarioConditionKind.DefeatedEncounter:
                case ScenarioConditionKind.ResolvedEncounter:
                case ScenarioConditionKind.OpenedTreasure:
                case ScenarioConditionKind.DiscoveredLocation:
                    var node = map == null ? null : Array.Find(map.Nodes ?? Array.Empty<MapNodeDefinition>(),
                        location => location != null && !location.IsRetired && location.Id == condition.Key);
                    if (node == null) errors.Add(owner + " requires an unknown or retired location " + condition.Key + ".");
                    else if (condition.Kind == ScenarioConditionKind.ResolvedEncounter && node.Trigger != NodeTrigger.Wild ||
                        condition.Kind == ScenarioConditionKind.OpenedTreasure && node.Trigger != NodeTrigger.Treasure ||
                        condition.Kind == ScenarioConditionKind.DefeatedEncounter && node.Trigger != NodeTrigger.Wild &&
                        node.Trigger != NodeTrigger.Trainer && node.Trigger != NodeTrigger.Boss)
                        errors.Add(owner + " uses an incompatible location for " + condition.Kind + ": " + condition.Key + ".");
                    break;
            }
        }

        private static void CheckGraph(ScenarioQuestDefinition quest, RealmAdventureCatalog catalog, MapDefinition[] maps,
            MonsterDefinition[] monsters, CommerceCatalog commerce, List<string> errors)
        {
            string owner = "Quest " + quest.Id;
            var nodes = quest.Nodes ?? Array.Empty<ScenarioNode>();
            if (nodes.Length == 0 || nodes.Length > 2048) { errors.Add(owner + " needs between 1 and 2048 nodes."); return; }
            CheckIds(nodes, node => node?.Id, owner + " node", errors);
            var index = new Dictionary<string, ScenarioNode>(StringComparer.Ordinal);
            foreach (var node in nodes) if (node != null && ValidId(node.Id) && !index.ContainsKey(node.Id)) index.Add(node.Id, node);
            if (string.IsNullOrWhiteSpace(quest.EntryNodeId) || !index.ContainsKey(quest.EntryNodeId))
            { errors.Add(owner + " has no valid entry node."); return; }
            var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var reverse = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string id in index.Keys) { edges[id] = new List<string>(); reverse[id] = new List<string>(); }
            bool captureObjective = false;
            foreach (var node in index.Values)
            {
                string source = owner + "/" + node.Id;
                if (!Enum.IsDefined(typeof(ScenarioNodeKind), node.Kind)) errors.Add(source + " has an invalid node kind.");
                if (node.Failure && node.Kind != ScenarioNodeKind.Complete) errors.Add(source + " can fail a quest only at a terminal Complete node.");
                if (node.AcceptPriorAcquisition && (node.Kind != ScenarioNodeKind.Encounter || node.EncounterGoal != ScenarioEncounterGoal.Capture))
                    errors.Add(source + " can accept prior acquisition only for a capture objective.");
                if (!Enum.IsDefined(typeof(ScenarioEncounterGoal), node.EncounterGoal)) errors.Add(source + " has an invalid encounter goal.");
                var authoredNode = node.Kind != ScenarioNodeKind.Complete ? CheckLocation(quest.WorldId, node.LocationId, source, maps, errors) : null;
                CheckReward(node.RewardId, source, catalog, errors, quest.WorldId,
                    HasGuaranteedBattleContext(node) || node.Kind == ScenarioNodeKind.Complete && TerminalHasBattleContext(quest, node));
                CheckEffects(node.GrantedFlags, node.WorldUnlockIds, node.CounterEffects, source, errors);
                CheckUnlockOrder(catalog, quest.WorldId, node.WorldUnlockIds, source, errors);
                CheckWorldCompletions(quest.WorldId, node.WorldCompletionIds, source, errors);
                if (!string.IsNullOrEmpty(node.ActorId))
                {
                    var actor = catalog.FindScenarioSpawn(node.ActorId);
                    if (actor == null || !actor.Enabled || actor.WorldId != quest.WorldId || actor.LocationId != node.LocationId ||
                        actor.QuestId != quest.Id || actor.StageId != node.Id) errors.Add(source + " has an invalid actor binding.");
                }
                if (node.Kind == ScenarioNodeKind.Encounter)
                {
                    var encounter = catalog.FindScenarioEncounter(node.EncounterId);
                    if (encounter == null || !encounter.Enabled || encounter.WorldId != quest.WorldId || encounter.LocationId != node.LocationId ||
                        encounter.QuestId != quest.Id || encounter.StageId != node.Id &&
                        !(string.IsNullOrEmpty(encounter.StageId) && encounter.RespawnPolicy == ScenarioEncounterRespawnPolicy.OncePerQuestStage))
                        errors.Add(source + " has an invalid encounter binding.");
                    if (node.EncounterGoal == ScenarioEncounterGoal.Capture)
                    {
                        captureObjective = true;
                        if (encounter != null && encounter.RespawnPolicy != ScenarioEncounterRespawnPolicy.RetryUntilCaptured)
                            errors.Add(source + " must allow retry until capture so defeating its target cannot strand the quest.");
                        var monster = encounter?.Monster;
                        if (authoredNode != null && authoredNode.Trigger != NodeTrigger.Wild || monster != null && monster.IsRetired)
                            errors.Add(source + " requires capture of an uncapturable battle target.");
                    }
                }
                var transitions = node.Transitions ?? Array.Empty<ScenarioTransition>();
                CheckIds(transitions, edge => edge?.Id, source + " transition", errors);
                if (node.Kind == ScenarioNodeKind.Complete && transitions.Length != 0) errors.Add(source + " is terminal but has outgoing transitions.");
                if (node.Kind != ScenarioNodeKind.Complete && transitions.Length == 0) errors.Add(source + " has no continuation.");
                foreach (var edge in transitions)
                {
                    if (edge == null) continue;
                    CheckRequirements(edge.Conditions, source + "/" + edge.Id, catalog, monsters, commerce, errors);
                    CheckEffects(edge.GrantedFlags, edge.WorldUnlockIds, edge.CounterEffects, source + "/" + edge.Id, errors);
                    CheckUnlockOrder(catalog, quest.WorldId, edge.WorldUnlockIds, source + "/" + edge.Id, errors);
                    CheckWorldCompletions(quest.WorldId, edge.WorldCompletionIds, source + "/" + edge.Id, errors);
                    CheckReward(edge.RewardId, source + "/" + edge.Id, catalog, errors, quest.WorldId, HasGuaranteedBattleContext(node));
                    if (node.Kind == ScenarioNodeKind.Choice && string.IsNullOrWhiteSpace(edge.ChoiceText)) errors.Add(source + " has an unlabeled choice.");
                    if (string.IsNullOrWhiteSpace(edge.ToNodeId) || !index.ContainsKey(edge.ToNodeId)) errors.Add(source + " points to an unknown node.");
                    else { edges[node.Id].Add(edge.ToNodeId); reverse[edge.ToNodeId].Add(node.Id); }
                }
            }
            if (quest.Kind == ScenarioQuestKind.Capture && !captureObjective) errors.Add(owner + " needs a capture objective.");
            var reached = Traverse(new[] { quest.EntryNodeId }, edges);
            var terminals = new List<string>();
            foreach (var node in index.Values) if (node.Kind == ScenarioNodeKind.Complete) terminals.Add(node.Id);
            var canFinish = Traverse(terminals, reverse);
            foreach (string id in index.Keys)
            {
                if (!reached.Contains(id)) errors.Add(owner + " has unreachable node " + id + ".");
                if (!canFinish.Contains(id)) errors.Add(owner + " cannot finish from " + id + ".");
            }
            if (HasCycle(edges)) errors.Add(owner + " contains a cycle. Repeatable encounters must not loop the quest graph.");
            if (quest.Kind == ScenarioQuestKind.Capture)
            {
                var successes = new List<string>();
                var beforeCapture = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var node in index.Values)
                {
                    if (node.Kind == ScenarioNodeKind.Complete && !node.Failure) successes.Add(node.Id);
                    beforeCapture[node.Id] = node.Kind == ScenarioNodeKind.Encounter && node.EncounterGoal == ScenarioEncounterGoal.Capture
                        ? new List<string>() : edges[node.Id];
                }
                var canSucceed = Traverse(successes, reverse);
                bool captureCanSucceed = false;
                foreach (var node in index.Values)
                    if (node.Kind == ScenarioNodeKind.Encounter && node.EncounterGoal == ScenarioEncounterGoal.Capture &&
                        reached.Contains(node.Id) && canSucceed.Contains(node.Id)) captureCanSucceed = true;
                if (!captureCanSucceed) errors.Add(owner + " needs a capture objective that can reach a successful ending.");
                var withoutCapture = Traverse(new[] { quest.EntryNodeId }, beforeCapture);
                foreach (string success in successes)
                    if (withoutCapture.Contains(success)) errors.Add(owner + " can succeed without completing its capture objective.");
            }
        }

        private static void CheckRequirements(ScenarioRequirements requirements, string owner, RealmAdventureCatalog catalog,
            MonsterDefinition[] monsters, CommerceCatalog commerce, List<string> errors)
        {
            if (requirements == null) return;
            var requiredAtoms = new HashSet<string>(StringComparer.Ordinal);
            var excluded = new HashSet<string>(StringComparer.Ordinal);
            var selectedChoices = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var condition in Clauses(requirements))
            {
                if (!ScenarioConditions.IsValid(condition)) { errors.Add(owner + " has a malformed condition."); continue; }
                if (IsQuestCondition(condition.Kind) && (catalog.FindScenario(condition.Key) == null || !catalog.FindScenario(condition.Key).Enabled))
                    errors.Add(owner + " requires an unknown or disabled quest " + condition.Key + ".");
                if (condition.Kind == ScenarioConditionKind.WorldUnlocked) CheckWorld(condition.Key, owner, errors);
                if (condition.Kind == ScenarioConditionKind.ItemAtLeast && commerce != null && commerce.FindItem(condition.Key) == null)
                    errors.Add(owner + " requires an unknown item " + condition.Key + ".");
                if ((condition.Kind == ScenarioConditionKind.OwnsMonster || condition.Kind == ScenarioConditionKind.MonsterPreviouslyAcquired) &&
                    monsters != null && Array.Find(monsters, m => m != null && m.Id == condition.Key) == null)
                    errors.Add(owner + " requires an unknown monster " + condition.Key + ".");
                if (condition.Kind == ScenarioConditionKind.ChoiceEquals)
                {
                    int separator = condition.Key.IndexOf('/');
                    var quest = separator > 0 ? catalog.FindScenario(condition.Key.Substring(0, separator)) : null;
                    var node = quest?.FindNode(condition.Key.Substring(separator + 1));
                    if (node == null || node.Kind != ScenarioNodeKind.Choice || Array.Find(node.Transitions ?? Array.Empty<ScenarioTransition>(),
                        edge => edge != null && edge.Id == condition.Value) == null) errors.Add(owner + " requires an unknown choice " + condition.Key + ".");
                }
            }
            foreach (var condition in requirements.All ?? Array.Empty<ScenarioCondition>())
            {
                if (!ScenarioConditions.IsValid(condition)) continue;
                requiredAtoms.Add(Atom(condition));
                if (condition.Kind == ScenarioConditionKind.ChoiceEquals)
                {
                    if (selectedChoices.TryGetValue(condition.Key, out string previous) && previous != condition.Value)
                        errors.Add(owner + " requires mutually exclusive choices.");
                    selectedChoices[condition.Key] = condition.Value;
                }
            }
            foreach (var condition in requirements.None ?? Array.Empty<ScenarioCondition>())
                if (ScenarioConditions.IsValid(condition)) excluded.Add(Atom(condition));
            foreach (string atom in requiredAtoms) if (excluded.Contains(atom)) errors.Add(owner + " both requires and excludes the same condition.");
        }

        private static void CheckQuestCycles(RealmAdventureCatalog catalog, bool includeDisabled, List<string> errors)
        {
            var edges = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var quest in catalog.Scenarios)
                if (quest != null && ValidId(quest.Id) && (includeDisabled || quest.Enabled) && !edges.ContainsKey(quest.Id)) edges.Add(quest.Id, new List<string>());
            foreach (var quest in catalog.Scenarios)
                if (quest != null && quest.Id != null && edges.ContainsKey(quest.Id))
                    foreach (var condition in quest.Prerequisites?.All ?? Array.Empty<ScenarioCondition>())
                        if (condition != null && condition.Kind == ScenarioConditionKind.QuestCompleted && condition.Key != null && edges.ContainsKey(condition.Key))
                            edges[quest.Id].Add(condition.Key);
            if (HasCycle(edges)) errors.Add("Quest prerequisites contain a mandatory completion cycle.");
        }

        private static void CheckIndependentQuestLocations(RealmAdventureCatalog catalog, bool includeDisabled, List<string> errors)
        {
            var locations = new Dictionary<string, List<ScenarioQuestDefinition>>(StringComparer.Ordinal);
            foreach (var quest in catalog.Scenarios)
            {
                if (quest == null || !includeDisabled && !quest.Enabled) continue;
                var ownLocations = new HashSet<string>(StringComparer.Ordinal);
                foreach (var node in quest.Nodes ?? Array.Empty<ScenarioNode>())
                {
                    if (node == null || node.Kind == ScenarioNodeKind.Complete || string.IsNullOrWhiteSpace(node.LocationId)) continue;
                    string key = WorldProgress.NodeKey(quest.WorldId, node.LocationId);
                    if (!ownLocations.Add(key)) continue;
                    if (!locations.TryGetValue(key, out var owners)) locations.Add(key, owners = new List<ScenarioQuestDefinition>());
                    foreach (var other in owners)
                        if (quest.Kind != ScenarioQuestKind.Main || other.Kind != ScenarioQuestKind.Main)
                            errors.Add("Quests " + other.Id + " and " + quest.Id + " share " + key + "; independently active quests need distinct logical locations.");
                    owners.Add(quest);
                }
            }
        }

        private static HashSet<string> Traverse(IEnumerable<string> starts, Dictionary<string, List<string>> edges)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var queue = new Queue<string>();
            foreach (string id in starts) if (id != null && edges.ContainsKey(id) && seen.Add(id)) queue.Enqueue(id);
            while (queue.Count > 0) foreach (string next in edges[queue.Dequeue()]) if (seen.Add(next)) queue.Enqueue(next);
            return seen;
        }

        private static bool HasCycle(Dictionary<string, List<string>> edges)
        {
            var degree = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string key in edges.Keys) degree[key] = 0;
            foreach (var targets in edges.Values) foreach (string target in targets) if (degree.ContainsKey(target)) degree[target]++;
            var ready = new Queue<string>();
            foreach (var pair in degree) if (pair.Value == 0) ready.Enqueue(pair.Key);
            int count = 0;
            while (ready.Count > 0)
            {
                string id = ready.Dequeue(); count++;
                foreach (string next in edges[id]) if (degree.ContainsKey(next) && --degree[next] == 0) ready.Enqueue(next);
            }
            return count != degree.Count;
        }

        private static void CheckBinding(string questId, string stageId, string worldId, string owner, RealmAdventureCatalog catalog, List<string> errors,
            bool allowQuestScope = false)
        {
            if (string.IsNullOrEmpty(questId) && string.IsNullOrEmpty(stageId)) return;
            var quest = catalog.FindScenario(questId);
            if (quest == null || !quest.Enabled || quest.WorldId != worldId ||
                !(allowQuestScope && string.IsNullOrEmpty(stageId)) && quest.FindNode(stageId) == null)
                errors.Add(owner + " has an unknown, disabled or mismatched quest stage.");
        }

        private static MapNodeDefinition CheckLocation(string worldId, string locationId, string owner, MapDefinition[] maps, List<string> errors)
        {
            CheckWorld(worldId, owner, errors);
            if (string.IsNullOrWhiteSpace(locationId)) { errors.Add(owner + " needs an authored location."); return null; }
            if (maps == null) return null;
            var map = Array.Find(maps, row => row != null && row.Id == worldId);
            var node = map == null ? null : Array.Find(map.Nodes ?? Array.Empty<MapNodeDefinition>(), row => row != null && row.Id == locationId);
            if (node == null) errors.Add(owner + " references an unknown map location.");
            return node;
        }

        private static void CheckWorld(string worldId, string owner, List<string> errors)
        { if (!RealmAdventureCatalog.IsKnownCampaignWorld(worldId)) errors.Add(owner + " references an unknown campaign world."); }
        private static void CheckReward(string rewardId, string owner, RealmAdventureCatalog catalog, List<string> errors,
            string sourceWorld = null, bool battleContext = false)
        {
            if (string.IsNullOrEmpty(rewardId)) return;
            var reward = catalog.FindScenarioReward(rewardId);
            if (reward == null) errors.Add(owner + " references an unknown reward " + rewardId + ".");
            else
            {
                if (sourceWorld != null) CheckUnlockOrder(catalog, sourceWorld, reward.WorldUnlocks, owner, errors);
                CheckWorldCompletions(sourceWorld, reward.WorldCompletions, owner, errors);
                if (reward.MonsterExperience > 0 && reward.ExperienceMode == RewardMonsterExperienceMode.Contributors && !battleContext)
                    errors.Add(owner + " uses a contribution EXP reward without a guaranteed battle result.");
            }
        }
        private static bool CompletionHasBattleContext(ScenarioQuestDefinition quest)
        {
            bool terminalFound = false;
            foreach (var node in quest.Nodes ?? Array.Empty<ScenarioNode>())
                if (node != null && node.Kind == ScenarioNodeKind.Complete && !node.Failure)
                { terminalFound = true; if (!TerminalHasBattleContext(quest, node)) return false; }
            return terminalFound;
        }
        private static bool TerminalHasBattleContext(ScenarioQuestDefinition quest, ScenarioNode terminal)
        {
            if (terminal.Id == quest.EntryNodeId) return false;
            bool incoming = false;
            foreach (var node in quest.Nodes ?? Array.Empty<ScenarioNode>())
                if (node != null) foreach (var edge in node.Transitions ?? Array.Empty<ScenarioTransition>())
                    if (edge != null && edge.ToNodeId == terminal.Id)
                    { incoming = true; if (!HasGuaranteedBattleContext(node)) return false; }
            return incoming;
        }
        private static bool HasGuaranteedBattleContext(ScenarioNode node) => node.Kind == ScenarioNodeKind.Encounter &&
            !(node.EncounterGoal == ScenarioEncounterGoal.Capture && node.AcceptPriorAcquisition);
        private static void CheckUnlockOrder(RealmAdventureCatalog catalog, string sourceWorld, string[] unlocks, string owner, List<string> errors)
        {
            int sourceIndex = catalog.CampaignChapterIndex(sourceWorld);
            if (sourceIndex < 0) return;
            foreach (string world in unlocks ?? Array.Empty<string>())
                if (catalog.CampaignChapterIndex(world) > sourceIndex + 1) errors.Add(owner + " skips the canonical world unlock order.");
        }
        private static void CheckEffects(string[] flags, string[] worlds, ScenarioCounterEffect[] counters, string owner, List<string> errors)
        {
            CheckTokens(flags, owner + " flag", errors);
            foreach (string flag in flags ?? Array.Empty<string>())
                if (flag == "lanterns-beacon-restored") errors.Add(owner + " reuses a legacy flag with an implicit reward; use an explicit scenario reward instead.");
            CheckTokens(worlds, owner + " world unlock", errors);
            foreach (string world in worlds ?? Array.Empty<string>()) CheckWorld(world, owner, errors);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var counter in counters ?? Array.Empty<ScenarioCounterEffect>())
                if (counter == null || !ValidId(counter.Id) || counter.Amount == 0 || !ids.Add(counter.Id)) errors.Add(owner + " has an invalid or duplicate counter effect.");
        }
        private static void CheckWorldCompletions(string sourceWorld, string[] completedWorlds, string owner, List<string> errors)
        {
            CheckTokens(completedWorlds, owner + " world completion", errors);
            foreach (string world in completedWorlds ?? Array.Empty<string>())
            {
                CheckWorld(world, owner, errors);
                if (sourceWorld != null && sourceWorld != world) errors.Add(owner + " can complete only its own authored world.");
            }
        }
        private static void CheckTokens(string[] values, string owner, List<string> errors)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string value in values ?? Array.Empty<string>())
                if (!WorldProgress.ValidScenarioId(value) || value.Length > 128 || !seen.Add(value)) errors.Add(owner + " has an invalid, oversized or duplicate identity.");
        }
        private static void CheckIds<T>(T[] rows, Func<T, string> key, string owner, List<string> errors)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows ?? Array.Empty<T>())
            { string id = key(row); if (!ValidId(id) || !seen.Add(id)) errors.Add("Invalid or duplicate " + owner + " identity: " + (id ?? "<null>") + "."); }
        }
        public static bool ValidId(string id)
        {
            if (string.IsNullOrWhiteSpace(id) || id.Length > 128) return false;
            foreach (char c in id) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_' || c == '.')) return false;
            return true;
        }
        private static bool IsQuestCondition(ScenarioConditionKind kind) => kind == ScenarioConditionKind.QuestActive || kind == ScenarioConditionKind.QuestCompleted || kind == ScenarioConditionKind.QuestFailed;
        private static bool Contains(ScenarioCondition[] clauses, ScenarioCondition condition) => clauses != null && Array.IndexOf(clauses, condition) >= 0;
        private static string Atom(ScenarioCondition condition) => condition.Kind + ":" + condition.Key + ":" + condition.Value + ":" + condition.Amount;
        private static IEnumerable<ScenarioCondition> Clauses(ScenarioRequirements requirements)
        {
            if (requirements == null) yield break;
            foreach (var condition in requirements.All ?? Array.Empty<ScenarioCondition>()) yield return condition;
            foreach (var condition in requirements.Any ?? Array.Empty<ScenarioCondition>()) yield return condition;
            foreach (var condition in requirements.None ?? Array.Empty<ScenarioCondition>()) yield return condition;
        }
    }
}
