using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private const string OriginWorldId = "aevareth-origin-realm";
        private const string OriginBossId = "origin-convergence-boss";
        internal const string OriginGuideId = "origin-guide-001";

        /// <summary>
        /// The Convergence Guide briefs a new journey once. It is a tapped Guide like the campaign's, not an endless slot, so it
        /// never resolves; the route sends the player to it until the first visit.
        /// </summary>
        private static (MapNodeDefinition Node, Vector2 Site)[] PlanOriginGuide(PlatformerAdventureView view, MapDefinition map,
            PlatformerStoryPoint[] points)
        {
            if (map.Nodes.Any(node => node?.Id == OriginGuideId)) return Array.Empty<(MapNodeDefinition, Vector2)>();
            var guide = new MapNodeDefinition
            {
                Id = OriginGuideId, Title = "Convergence Guide", Speaker = "Convergence Guide", Trigger = NodeTrigger.Npc,
                Position = new Vector2(.08f, .5f), FieldPosition = new Vector2(.08f, .5f), StandaloneGameplay = true, AllowReplay = true,
                EventId = map.Id + "/" + OriginGuideId,
                Dialogue = "Every convergence hits harder. Clear what you can, beat the Champion, then take the gate."
            };
            var site = FindPopulationSites(view, map, points, new[] { .08f }, GuideClearance)[0];
            return new[] { (guide, site) };
        }

        [MenuItem("Tools/Aevareth/Platformer/Author Origin Realm Gameplay")]
        public static void AuthorOriginRealmGameplay()
        {
            const string worldSelection = "AEVARETH_AUTHOR_WORLD";
            string previous = Environment.GetEnvironmentVariable(worldSelection);
            try
            {
                Environment.SetEnvironmentVariable(worldSelection, OriginWorldId);
                AuthorCampaignGameplayPopulation();
            }
            finally { Environment.SetEnvironmentVariable(worldSelection, previous); }
        }

        private static (MapNodeDefinition Node, Vector2 Site)[] PlanOriginGameplayPopulation(PlatformerAdventureView view,
            MapDefinition map, int chapter)
        {
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var existing = map.Nodes.Where(node => node != null && node.EndlessGameplay).ToArray();
            if (existing.Length > 0)
            {
                var presenter = view.GetComponent<PlatformerStoryPresentation>();
                var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
                if (presenter == null || controls == null || !existing.Any(node => node.Id == map.GuardianChallengeNodeId && node.Trigger == NodeTrigger.Boss))
                    throw new InvalidOperationException("The saved Origin course needs its gameplay bindings and convergence boss.");
                foreach (var node in existing) VerifyPopulationActor(view, presenter, controls, map, node, points);
                return PlanOriginGuide(view, map, points);
            }

            var budget = GameBalance.Current.CampaignPopulationFor(chapter, map);
            var roster = CampaignAuthoringRoster();
            var wilds = roster.Where(monster => monster.Kind == MonsterKind.Wild).ToArray();
            var divine = roster.Where(monster => monster.Kind == MonsterKind.Divine).ToArray();
            var treasure = TreasureRewardAuthoring.LoadWorldTable(map);
            const int divineSlots = 4;
            if (wilds.Length < 4 || divine.Length < divineSlots || treasure == null || !treasure.IsValid(CommerceCatalog.Load()))
                throw new InvalidOperationException("Origin needs its active mixed roster and a valid treasure table.");
            long count = (long)budget.WildCount + budget.TrainerCount + budget.ChestCount + divineSlots + 1;
            int capacity = PackPopulationSites(GroundedPopulationCandidates(view, map, points, out _, out _)).Count;
            if (count > capacity) throw new InvalidOperationException("Origin's gameplay population exceeds its grounded course capacity.");

            var planned = new List<MapNodeDefinition>((int)count);
            for (int i = 0; i < budget.WildCount; i++)
            {
                var node = Add(NodeTrigger.Wild, "origin-wild-" + (i + 1).ToString("000"), "Wild Habitat",
                    (i + .5f) / budget.WildCount, 88 + i % 5 * 2);
                // Keep early habitats spread through the course as deeper encounters rotate into their own slots.
                node.EndlessMinimumDepth = i % 3 == 0 ? 0 : i % 4;
                node.EndlessSpawnChancePercent = i % 3 == 0 ? 100 : 70;
                node.RewardCoins = 26;
            }
            for (int i = 0; i < budget.TrainerCount; i++)
            {
                var node = Add(NodeTrigger.Trainer, "origin-trainer-" + (i + 1).ToString("000"), "Convergence Trainer",
                    (i + .35f) / budget.TrainerCount, 92 + i % 3 * 2);
                node.TrainerMonster = wilds[i % wilds.Length];
                node.EndlessMinimumDepth = i % 3;
                node.EndlessSpawnChancePercent = i == 0 ? 100 : 75;
                node.Strategy = (EnemyStrategy)(i % 5);
                node.DifficultyTier = 1;
                node.RewardCoins = 40;
            }
            for (int i = 0; i < budget.ChestCount; i++)
            {
                var node = Add(NodeTrigger.Treasure, "origin-chest-" + (i + 1).ToString("000"), "Convergence Chest",
                    (i + .75f) / budget.ChestCount, 1);
                node.RandomTreasureRewards = treasure;
                node.EndlessMinimumDepth = i;
                node.EndlessSpawnChancePercent = i == 0 ? 100 : 70;
            }
            for (int i = 0; i < divineSlots; i++)
            {
                var node = Add(NodeTrigger.Wild, "origin-divine-" + (i + 1).ToString("000"), "Divine Discovery", .17f + i * .18f, 96);
                int slot = i;
                node.WildPool = divine.Where((_, index) => index % divineSlots == slot).ToArray();
                node.RequiresCapture = true;
                node.Strategy = EnemyStrategy.Adaptive;
                node.EndlessMinimumDepth = 1 + i * 2;
            }
            var boss = Add(NodeTrigger.Boss, OriginBossId, "Convergence Champion", .94f, MonsterGrowth.MaxLevel);
            boss.TrainerMonster = wilds.FirstOrDefault(monster => monster.Element == MapElement.Hybrid) ?? wilds[0];
            boss.Strategy = EnemyStrategy.Adaptive;
            boss.DifficultyTier = 2;
            boss.RewardCoins = 85;

            var ordered = planned.OrderBy(node => node.Position.x).ThenBy(node => node.Id, StringComparer.Ordinal).ToArray();
            var sites = FindPopulationSites(view, map, points, ordered.Select(node => node.Position.x).ToArray());
            map.EncounterPool = wilds;
            map.GuardianChallengeNodeId = OriginBossId;
            return ordered.Select((node, index) => (node, sites[index])).ToArray();

            MapNodeDefinition Add(NodeTrigger trigger, string id, string title, float progress, int level)
            {
                if (map.Nodes.Any(node => node?.Id == id) || view.SupportsLocation(map.Id, id))
                    throw new InvalidOperationException("Preserve the already stored Origin location: " + id);
                var node = new MapNodeDefinition
                {
                    Id = id, Title = title, Trigger = trigger, Level = level,
                    Position = new Vector2(progress, .5f), FieldPosition = new Vector2(progress, .5f),
                    StandaloneGameplay = true, EndlessGameplay = true, EventId = map.Id + "/" + id
                };
                planned.Add(node);
                return node;
            }
        }
    }
}
