using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    [Serializable]
    public struct PostgameObjective
    {
        public NodeTrigger Trigger;
        [Min(1)] public int Count;
        [Min(0)] public int Coins, Crystals;

        public PostgameObjective(NodeTrigger trigger, int count, int coins, int crystals = 0)
        { Trigger = trigger; Count = count; Coins = coins; Crystals = crystals; }

        public bool IsValid => Count > 0 && Coins >= 0 && Crystals >= 0 &&
            (Trigger == NodeTrigger.Wild || Trigger == NodeTrigger.Trainer || Trigger == NodeTrigger.Treasure || Trigger == NodeTrigger.Boss);
    }

    [CreateAssetMenu(menuName = "Aevareth/Map", fileName = "Map")]
    public sealed class MapDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        public string Subtitle;
        [TextArea] public string Description;
        public string RequiredWorldId;
        public string RequiredWorldNodeId;
        [Tooltip("Retained chapter checkpoint. Used for travel and historical save migration.")]
        public string CampaignCompletionNodeId;
        [Tooltip("Optional guardian milestone for the retained exploration content.")]
        public string CampaignGuardianNodeId;
        [Tooltip("Authored world boss. Its battle victory contributes to the campaign unlock.")]
        public string GuardianChallengeNodeId;
        public bool IsEndless;
        public bool OverrideGameplayPopulation;
        public GameplayPopulation GameplayPopulationOverride;
        [Min(0), Tooltip("HUD steps for this world, counting the Guardian. Zero uses Game Balance's objective curve.")]
        public int ObjectiveStepsOverride;
        [Tooltip("An endless world's route: location ids in the order a convergence walks them, starting with its Guide. Written by Author Endless Route.")]
        public string[] EndlessRoute = Array.Empty<string>();
        public MapElement Element;
        public MapElement[] ConvergingElements = Array.Empty<MapElement>();
        public Color Accent = Color.cyan;
        public Sprite MapArt;
        public Sprite ExplorationArt;
        public Sprite BattleArt;
        [Tooltip("Authored map canvas size. Zero preserves the original inset node layout.")]
        public Vector2 MapSize = Vector2.zero;
        [Tooltip("Authored exploration canvas size. Zero preserves the field artwork's native ratio.")]
        public Vector2 FieldSize = Vector2.zero;
        [Tooltip("Base HP cap for ordinary Common wild battles on this course. Zero uses the species' full battle stats.")]
        [Min(0)] public int CommonWildBaseHpCap;
        [Tooltip("Offence for ordinary Common wilds, as a percentage of their trained encounter offence.")]
        [Range(1, 100)] public int CommonWildOffencePercent = 100;
        [Tooltip("Encounter-only stat adjustments for named challenges. Owned companions keep their species stats.")]
        public EncounterStatBudget[] ChallengeBudgets = Array.Empty<EncounterStatBudget>();
        public MonsterDefinition[] EncounterPool = Array.Empty<MonsterDefinition>();
        [Tooltip("Optional Wild roster used by generated postgame encounters. Empty retains this world's native pool.")]
        public MonsterDefinition[] PostgameRoster = Array.Empty<MonsterDefinition>();
        [Tooltip("Divine families eligible for hidden postgame discoveries and Divine Challengers in this world.")]
        public MonsterDefinition[] PostgameDivineRoster = Array.Empty<MonsterDefinition>();
        [Tooltip("Optional rotation of repeatable postgame objectives. Empty uses Game Balance defaults.")]
        public PostgameObjective[] PostgameObjectiveRotation = Array.Empty<PostgameObjective>();
        public MapNodeDefinition[] Nodes = Array.Empty<MapNodeDefinition>();
        public MapRouteDefinition[] Routes = Array.Empty<MapRouteDefinition>();
        public MapRouteDefinition[] FieldRoutes = Array.Empty<MapRouteDefinition>();
        public string AdventureChapter;
        public float EstimatedMinHours, EstimatedMaxHours;
    }

    [Serializable]
    public sealed class EncounterStatBudget
    {
        public string NodeId;
        [Range(1, 100)] public int HpPercent = 100;
        [Range(1, 100)] public int OffencePercent = 100;
        [Tooltip("Fixed defence for this encounter. Older budgets retain full species defence.")]
        [Range(1, 100)] public int DefencePercent = 100;
    }

    [Serializable]
    public sealed class MapRouteDefinition
    {
        public string FromNodeId;
        public string ToNodeId;
        [Tooltip("Normalized map positions, including both endpoints, in travel order.")]
        public Vector2[] Waypoints = Array.Empty<Vector2>();
    }
}
