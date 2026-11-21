using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed class ScenarioSimulationResult
    {
        public int VisitedStates;
        public bool Truncated;
        public bool Incomplete;
        public readonly List<string> Issues = new List<string>();
        public readonly List<string[]> CompletedPaths = new List<string[]>();
        public readonly List<string[]> FailedPaths = new List<string[]>();
        public readonly List<WorldProgress> TerminalStates = new List<WorldProgress>();
        public bool Passed => !Truncated && !Incomplete && Issues.Count == 0 && CompletedPaths.Count + FailedPaths.Count > 0;
    }

    /// <summary>Bounded conditional path exploration over copied progress. Encounter and reward callbacks use the caller's authority.</summary>
    public static class ScenarioSimulation
    {
        private sealed class State
        {
            public string NodeId;
            public WorldProgress Progress;
            public List<string> Path;
        }

        public static ScenarioSimulationResult Explore(RealmAdventureCatalog catalog, string questId, WorldProgress seed,
            Func<WorldProgress, string, string, bool> applyReward = null, int maxStates = 2048, int maxSteps = 128, string starterId = null,
            Func<WorldProgress, ScenarioNode, bool> completeEncounter = null)
        {
            var result = new ScenarioSimulationResult();
            if (catalog == null || seed == null || maxStates < 1 || maxSteps < 1)
            { result.Issues.Add("Simulation requires a catalog, initial state and positive bounds."); return result; }
            foreach (string issue in ScenarioValidation.Validate(catalog)) result.Issues.Add(issue);
            if (result.Issues.Count > 0) return result;
            var quest = catalog.FindScenario(questId);
            if (quest == null || !quest.Enabled) { result.Issues.Add("The requested quest is missing or disabled."); return result; }
            var status = seed.GetScenarioStatus(quest.Id);
            if (status == ScenarioQuestStatus.Completed || status == ScenarioQuestStatus.Failed)
            { result.Issues.Add("The supplied quest is already finished; simulation will not replay its rewards."); return result; }
            if (status == ScenarioQuestStatus.Inactive && (!seed.IsScenarioWorldUnlocked(quest.WorldId) ||
                !ScenarioConditions.Evaluate(quest.Prerequisites, seed, starterId)))
            { result.Issues.Add("The supplied initial state cannot start this quest."); return result; }
            if (quest.Kind == ScenarioQuestKind.Main && !string.IsNullOrEmpty(seed.MainScenarioId) && seed.MainScenarioId != quest.Id)
            { result.Issues.Add("Another main quest is already active in the supplied initial state."); return result; }
            var initial = seed.Copy();
            string start = status == ScenarioQuestStatus.Active ? seed.GetScenarioNode(quest.Id) : quest.EntryNodeId;
            if (quest.FindNode(start) == null) { result.Issues.Add("The saved quest step is missing from its current definition."); return result; }
            initial.SetScenarioProgress(quest.Id, ScenarioQuestStatus.Active, start);
            if (quest.Kind == ScenarioQuestKind.Main) initial.MainScenarioId = quest.Id;
            var pending = new Queue<State>();
            pending.Enqueue(new State { NodeId = start, Progress = initial, Path = new List<string>() });
            while (pending.Count > 0)
            {
                if (result.VisitedStates >= maxStates) { result.Truncated = true; break; }
                var state = pending.Dequeue();
                result.VisitedStates++;
                if (state.Path.Count >= maxSteps) { result.Truncated = true; continue; }
                var node = quest.FindNode(state.NodeId);
                if (node == null) { result.Issues.Add("Missing node after " + string.Join(" > ", state.Path) + "."); continue; }
                state.Path.Add(node.Id);
                state.Progress.SetScenarioProgress(quest.Id, ScenarioQuestStatus.Active, node.Id);
                bool acceptedPriorAcquisition = false;
                if (node.Kind == ScenarioNodeKind.Encounter && node.EncounterGoal == ScenarioEncounterGoal.Capture)
                {
                    var encounter = catalog.FindScenarioEncounter(node.EncounterId);
                    if (state.Progress.HasAcquiredScenarioMonster(encounter?.Monster?.Id, starterId))
                    {
                        if (!node.AcceptPriorAcquisition)
                        { result.Issues.Add(Trace(state, "The capture target was already acquired; this step needs an explicit prior-acquisition branch or opt-in.")); continue; }
                        acceptedPriorAcquisition = true;
                    }
                }
                if (node.Kind == ScenarioNodeKind.Encounter && !acceptedPriorAcquisition)
                {
                    if (completeEncounter == null)
                    {
                        result.Incomplete = true;
                        result.Issues.Add(Trace(state, "An authoritative encounter callback is required; battle and capture success were not assumed."));
                        continue;
                    }
                    if (!completeEncounter(state.Progress, node)) { result.Issues.Add(Trace(state, "The encounter outcome did not complete its objective.")); continue; }
                }
                bool previouslyCompleted = state.Progress.HasCompletedScenarioNode(quest.Id, node.Id);
                string error;
                if (!previouslyCompleted)
                {
                    if (!ScenarioEffects.TryApply(state.Progress, node.GrantedFlags, node.WorldUnlockIds, node.CounterEffects, out error, node.WorldCompletionIds))
                    { result.Issues.Add(Trace(state, error)); continue; }
                    if (!ApplyReward(state, node.RewardId, "quest:" + quest.Id + "/node:" + node.Id, applyReward, result)) continue;
                }
                if (node.Kind == ScenarioNodeKind.Complete)
                {
                    if (!node.Failure && !ApplyReward(state, quest.CompletionRewardId, "quest:" + quest.Id + "/complete", applyReward, result)) continue;
                    state.Progress.CompleteScenarioNode(quest.Id, node.Id);
                    state.Progress.SetScenarioProgress(quest.Id, node.Failure ? ScenarioQuestStatus.Failed : ScenarioQuestStatus.Completed, node.Id);
                    (node.Failure ? result.FailedPaths : result.CompletedPaths).Add(state.Path.ToArray());
                    result.TerminalStates.Add(state.Progress);
                    continue;
                }
                var choices = new List<string>();
                string previousChoice = state.Progress.GetScenarioChoice(ScenarioQuestDefinition.ChoiceKey(quest.Id, node.Id));
                if (node.Kind == ScenarioNodeKind.Choice)
                {
                    foreach (var edge in node.Transitions)
                        if ((string.IsNullOrEmpty(previousChoice) || previousChoice == edge.Id) &&
                            ScenarioConditions.Evaluate(edge.Conditions, state.Progress, starterId)) choices.Add(edge.Id);
                }
                else choices.Add(null);
                if (choices.Count == 0) result.Issues.Add(Trace(state, "No choice is available."));
                foreach (string choice in choices)
                {
                    var next = new State { Progress = state.Progress.Copy(), Path = new List<string>(state.Path) };
                    if (!ScenarioTransitions.TrySelect(node, choice, next.Progress, out var edge, out error, starterId))
                    { result.Issues.Add(Trace(state, error)); continue; }
                    if (node.Kind == ScenarioNodeKind.Choice)
                    {
                        if (!string.IsNullOrEmpty(previousChoice) && previousChoice != edge.Id)
                        { result.Issues.Add(Trace(next, "This choice is already permanently recorded.")); continue; }
                        next.Progress.SetScenarioChoice(ScenarioQuestDefinition.ChoiceKey(quest.Id, node.Id), edge.Id);
                        next.Path.Add("choice:" + edge.Id);
                    }
                    if (!previouslyCompleted && !ScenarioEffects.TryApply(next.Progress, edge.GrantedFlags, edge.WorldUnlockIds, edge.CounterEffects, out error, edge.WorldCompletionIds))
                    { result.Issues.Add(Trace(next, error)); continue; }
                    if (!ApplyReward(next, edge.RewardId, "quest:" + quest.Id + "/choice:" + node.Id, applyReward, result)) continue;
                    next.Progress.CompleteScenarioNode(quest.Id, node.Id);
                    next.NodeId = edge.ToNodeId;
                    if (pending.Count + result.VisitedStates >= maxStates) { result.Truncated = true; continue; }
                    pending.Enqueue(next);
                }
            }
            return result;
        }

        private static bool ApplyReward(State state, string rewardId, string entitlement, Func<WorldProgress, string, string, bool> apply,
            ScenarioSimulationResult result)
        {
            if (string.IsNullOrEmpty(rewardId)) return true;
            if (apply == null)
            {
                result.Incomplete = true;
                result.Issues.Add(Trace(state, "Reward " + rewardId + " needs the authoritative reward callback; its effects were not assumed."));
                return false;
            }
            if (apply(state.Progress, rewardId, entitlement)) return true;
            result.Issues.Add(Trace(state, "Reward " + rewardId + " was rejected."));
            return false;
        }

        private static string Trace(State state, string issue) => string.Join(" > ", state.Path) + ": " + issue;
    }
}
