using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public static class ScenarioTransitions
    {
        /// <summary>Call after the completed node's effects have been applied to the uncommitted candidate.</summary>
        public static bool TrySelect(ScenarioNode node, string transitionId, WorldProgress candidate,
            out ScenarioTransition transition, out string error, string starterId = null)
        {
            transition = null;
            error = string.Empty;
            if (node == null || candidate == null) { error = "The current scenario step is unavailable."; return false; }
            if (node.Kind == ScenarioNodeKind.Complete)
            {
                if ((node.Transitions?.Length ?? 0) != 0 || !string.IsNullOrEmpty(transitionId))
                { error = "A completed step cannot select another transition."; return false; }
                return true;
            }
            int available = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var edge in node.Transitions ?? Array.Empty<ScenarioTransition>())
            {
                if (edge == null || string.IsNullOrWhiteSpace(edge.Id) || string.IsNullOrWhiteSpace(edge.ToNodeId) || !ids.Add(edge.Id))
                { error = "This step has a malformed transition."; return false; }
                if (!ScenarioConditions.Evaluate(edge.Conditions, candidate, starterId)) continue;
                available++;
                if (node.Kind != ScenarioNodeKind.Choice || string.Equals(edge.Id, transitionId, StringComparison.Ordinal)) transition = edge;
            }
            if (node.Kind == ScenarioNodeKind.Choice)
            {
                if (string.IsNullOrEmpty(transitionId) || transition == null)
                { error = "Choose an available action for this step."; return false; }
                return true;
            }
            if (available != 1 || transition == null)
            { error = available == 0 ? "This step has no available continuation." : "This step has conflicting continuations."; transition = null; return false; }
            if (!string.IsNullOrEmpty(transitionId) && transition.Id != transitionId)
            { error = "This action no longer matches the current step."; transition = null; return false; }
            return true;
        }
    }

    public static class ScenarioEffects
    {
        /// <summary>The caller owns the transaction and publishes the candidate only after every validation and save succeeds.</summary>
        public static bool TryApply(WorldProgress candidate, string[] flags, string[] worlds, ScenarioCounterEffect[] counters, out string error,
            string[] completedWorlds = null)
        {
            error = string.Empty;
            if (candidate == null) { error = "Scenario progress is unavailable."; return false; }
            foreach (string flag in flags ?? Array.Empty<string>())
                if (!WorldProgress.ValidScenarioId(flag)) { error = "A story effect has an invalid flag."; return false; }
            foreach (string world in worlds ?? Array.Empty<string>())
                if (!RealmAdventureCatalog.IsKnownCampaignWorld(world)) { error = "A story effect unlocks an unknown world."; return false; }
            foreach (string world in completedWorlds ?? Array.Empty<string>())
                if (!RealmAdventureCatalog.IsKnownCampaignWorld(world)) { error = "A story effect completes an unknown world."; return false; }
            foreach (var effect in counters ?? Array.Empty<ScenarioCounterEffect>())
                if (effect == null || !ScenarioValidation.ValidId(effect.Id) || effect.Amount == 0)
                { error = "A story effect has an invalid counter."; return false; }
            foreach (string flag in flags ?? Array.Empty<string>()) candidate.GrantStoryFlag(flag);
            foreach (string world in worlds ?? Array.Empty<string>()) candidate.UnlockScenarioWorld(world);
            foreach (string world in completedWorlds ?? Array.Empty<string>()) candidate.CompleteScenarioWorld(world);
            foreach (var effect in counters ?? Array.Empty<ScenarioCounterEffect>()) candidate.AddScenarioCounter(effect.Id, effect.Amount);
            return true;
        }
    }
}
