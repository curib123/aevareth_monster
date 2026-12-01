using System;

namespace Aevareth.Adventure
{
    public enum ScenarioQuestKind { Main, Side, Capture }
    public enum ScenarioQuestStatus { Inactive, Active, Completed, Failed }
    public enum ScenarioNodeKind { Talk, Choice, Encounter, Interact, Complete }
    /// <summary>Victory includes a successful capture; Capture requires acquisition and stays retryable after defeat.</summary>
    public enum ScenarioEncounterGoal { Victory, Capture }
    public enum ScenarioConditionKind
    {
        Flag, QuestActive, QuestCompleted, ChoiceEquals, WorldUnlocked, OwnsMonster,
        ItemAtLeast, CounterAtLeast, Achievement, CaptureOpportunity, QuestFailed, PlayerExperienceAtLeast, MonsterPreviouslyAcquired,
        DefeatedMonster, CapturedMonster, ResolvedMonster, DefeatedEncounter, DistinctWildEncountersAtLeast,
        OpenedTreasure, DiscoveredLocation, GameplayObjectiveCompleted,
        /// <summary>Defeat or capture at one wild location. Appended last: serialized values keep their meaning.</summary>
        ResolvedEncounter
    }

    [Serializable]
    public sealed class ScenarioCondition
    {
        public ScenarioConditionKind Kind;
        public string Key;
        public string Value;
        public int Amount;
    }

    /// <summary>All clauses must hold, at least one nonempty Any clause must hold, and no None clause may hold.</summary>
    [Serializable]
    public sealed class ScenarioRequirements
    {
        public ScenarioCondition[] All = Array.Empty<ScenarioCondition>();
        public ScenarioCondition[] Any = Array.Empty<ScenarioCondition>();
        public ScenarioCondition[] None = Array.Empty<ScenarioCondition>();
    }

    [Serializable]
    public sealed class ScenarioCounterEffect
    {
        public string Id;
        public int Amount;
    }

    [Serializable]
    public sealed class ScenarioTransition
    {
        public string Id, ChoiceText, Response, ToNodeId, RewardId;
        public ScenarioRequirements Conditions = new ScenarioRequirements();
        public string[] GrantedFlags = Array.Empty<string>();
        public string[] WorldUnlockIds = Array.Empty<string>();
        public string[] WorldCompletionIds = Array.Empty<string>();
        public ScenarioCounterEffect[] CounterEffects = Array.Empty<ScenarioCounterEffect>();
    }

    [Serializable]
    public sealed class ScenarioNode
    {
        public string Id, Objective, LocationId, ActorId, EncounterId, RewardId;
        public string Title, Speaker, Prompt, Response, DialogueKey;
        public ScenarioNodeKind Kind;
        public bool Failure;
        public ScenarioEncounterGoal EncounterGoal;
        public bool AcceptPriorAcquisition;
        public string[] GrantedFlags = Array.Empty<string>();
        public string[] WorldUnlockIds = Array.Empty<string>();
        public string[] WorldCompletionIds = Array.Empty<string>();
        public ScenarioCounterEffect[] CounterEffects = Array.Empty<ScenarioCounterEffect>();
        public ScenarioTransition[] Transitions = Array.Empty<ScenarioTransition>();
    }

    [Serializable]
    public sealed class ScenarioQuestDefinition
    {
        public string Id, WorldId, Title, Summary, EntryNodeId, CompletionRewardId;
        public bool Enabled;
        public ScenarioQuestKind Kind;
        public int Order;
        public ScenarioRequirements Prerequisites = new ScenarioRequirements();
        public ScenarioNode[] Nodes = Array.Empty<ScenarioNode>();

        public ScenarioNode FindNode(string id)
        {
            foreach (var node in Nodes ?? Array.Empty<ScenarioNode>())
                if (node != null && string.Equals(node.Id, id, StringComparison.Ordinal)) return node;
            return null;
        }

        public static string ChoiceKey(string questId, string nodeId) => questId + "/" + nodeId;
    }

    [Serializable]
    public sealed class ScenarioEndingDefinition
    {
        public string Id, GroupId, Title, RewardId;
        public bool Enabled;
        public int Priority;
        public bool Fallback;
        public ScenarioRequirements Conditions = new ScenarioRequirements();
    }
}
