using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class InterconnectedPersistenceTests
    {
        [Test]
        public void CampaignCollectedChestWithRewardTablePaysAgainWhenRegeneratedInPostgame()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-postgame-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "journey.json");
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            var first = ScriptableObject.CreateInstance<MapDefinition>();
            var second = ScriptableObject.CreateInstance<MapDefinition>();
            var origin = ScriptableObject.CreateInstance<MapDefinition>();
            var table = ScriptableObject.CreateInstance<TreasureRewardTable>();
            table.MinimumCoins = table.MaximumCoins = 37;
            table.Entries = new[] { new TreasureRewardEntry { ItemId = ItemIds.VitalDraught } };
            var chest = new MapNodeDefinition
            {
                Id = "table-cache", Trigger = NodeTrigger.Treasure, StandaloneGameplay = true, PostgameGameplay = true,
                PostgameRegeneration = PostgameRegenerationPolicy.WorldRevisit, RandomTreasureRewards = table
            };
            first.Id = "fixture-first";
            first.Nodes = new[] { new MapNodeDefinition { Id = "arrival" }, new MapNodeDefinition { Id = "campaign-stop" }, chest };
            second.Id = "fixture-second";
            second.Nodes = new[] { new MapNodeDefinition { Id = "arrival" } };
            origin.Id = "fixture-origin";
            origin.IsEndless = true;
            origin.Nodes = new[] { new MapNodeDefinition { Id = "arrival" },
                new MapNodeDefinition { Id = "origin-boss", Trigger = NodeTrigger.Boss, EndlessGameplay = true } };
            origin.GuardianChallengeNodeId = "origin-boss";
            catalog.Worlds = new[] { first, second, origin };
            File.WriteAllText(path, "{\"version\":25,\"skillSeed\":41,\"currentMapId\":\"fixture-first\"," +
                "\"currentNodes\":[{\"mapId\":\"fixture-first\",\"nodeId\":\"campaign-stop\"}]," +
                "\"storyFlags\":[\"campaign-legacy-completion:fixture-first\",\"campaign-legacy-completion:fixture-second\"]}");
            var session = new WorldSession(path) { ExplorationContent = false };
            typeof(WorldSession).GetField("_adventureCatalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, catalog);
            try
            {
                OpenChest();
                Assert.That(session.Progress.HasCompleted(first.Id, chest.Id), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(37));
                Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1));

                Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                Assert.That(session.TryEnterWorld(second), Is.True, session.LastError);
                Assert.That(session.TryEnterWorld(first), Is.True, session.LastError);
                Assert.That(session.HasNodeEvent(first, chest), Is.True, "The regenerated chest is offered again.");
                OpenChest();
                // The lone chest also completes the world's "open chests" objective, which adds its own coins.
                Assert.That(session.Progress.Coins, Is.GreaterThanOrEqualTo(74), "The regenerated chest pays its table.");
                Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(2));
                Assert.That(session.HasNodeEvent(first, chest), Is.False, "Collecting resolves the regenerated slot.");
                int coins = session.Progress.Coins;
                Assert.That(session.CompleteNode(first, chest), Is.True, session.LastError);
                Assert.That(session.Progress.Coins, Is.EqualTo(coins), "A resolved slot never pays twice.");
                Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(table);
                Object.DestroyImmediate(origin);
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(catalog);
                Directory.Delete(folder, true);
            }

            void OpenChest()
            {
                Assert.That(session.TryBeginPlatformerTravel(first, chest.Id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                Assert.That(session.CompleteNode(first, chest), Is.True, session.LastError);
            }
        }

        [Test]
        public void RevisitAndCooldownPreserveIndependentReceiptsAndUnresolvedEncounters()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-postgame-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "journey.json");
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            var first = ScriptableObject.CreateInstance<MapDefinition>();
            var second = ScriptableObject.CreateInstance<MapDefinition>();
            var origin = ScriptableObject.CreateInstance<MapDefinition>();
            var species = ScriptableObject.CreateInstance<MonsterDefinition>();
            species.Id = "fixture-wild-family";
            species.MaxHp = 10;
            species.Attack = 10;
            var revisit = Node("revisit-cache", NodeTrigger.Treasure, PostgameRegenerationPolicy.WorldRevisit);
            var cooldown = Node("timed-cache", NodeTrigger.Treasure, PostgameRegenerationPolicy.Cooldown);
            cooldown.RespawnCooldownSeconds = 60;
            var unresolved = Node("stable-wild", NodeTrigger.Wild, PostgameRegenerationPolicy.WorldRevisit);
            // Seed 41 produces absent/present rolls for 6 and 11, and present/absent/present for 10.
            var optionalRevisit = Optional("optional-wild-6", NodeTrigger.Wild, PostgameRegenerationPolicy.WorldRevisit);
            var optionalCooldown = Optional("optional-wild-10", NodeTrigger.Treasure, PostgameRegenerationPolicy.Cooldown);
            var unvisitedCooldown = Optional("optional-wild-11", NodeTrigger.Wild, PostgameRegenerationPolicy.Cooldown);
            first.Id = "fixture-first";
            first.Nodes = new[] { new MapNodeDefinition { Id = "arrival" }, new MapNodeDefinition { Id = "campaign-stop" },
                revisit, cooldown, unresolved, optionalRevisit, optionalCooldown, unvisitedCooldown };
            first.EncounterPool = new[] { species };
            second.Id = "fixture-second";
            second.Nodes = new[] { new MapNodeDefinition { Id = "arrival" } };
            origin.Id = "fixture-origin";
            origin.IsEndless = true;
            origin.Nodes = new[] { new MapNodeDefinition { Id = "arrival" },
                new MapNodeDefinition { Id = "origin-boss", Trigger = NodeTrigger.Boss, EndlessGameplay = true } };
            origin.GuardianChallengeNodeId = "origin-boss";
            catalog.Worlds = new[] { first, second, origin };
            DateTime utc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.WriteAllText(path, "{\"version\":25,\"skillSeed\":41,\"currentMapId\":\"fixture-first\"," +
                "\"currentNodes\":[{\"mapId\":\"fixture-first\",\"nodeId\":\"campaign-stop\"}]," +
                "\"storyFlags\":[\"campaign-legacy-completion:fixture-first\",\"campaign-legacy-completion:fixture-second\"]}");
            try
            {
                var session = Open();
                Assert.That(session.IsPostgameAdventureActive, Is.False);
                Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                Assert.That(session.IsPostgameAdventureActive, Is.True);
                Assert.That(session.PostgameCampaignReturnWorldId, Is.EqualTo(first.Id));
                Assert.That(session.TryEnterWorld(first), Is.True, session.LastError);
                Assert.That(session.Progress.GetCurrentNodeId(first.Id), Is.EqualTo("arrival"));
                Assert.That(session.TryGetWildEncounterPreview(first, unresolved, out var wild, out int level, out int stage), Is.True);
                Assert.That(session.HasNodeEvent(first, optionalRevisit), Is.False);
                Assert.That(session.HasNodeEvent(first, unvisitedCooldown), Is.False);
                Assert.That(session.HasNodeEvent(first, optionalCooldown), Is.True);
                OpenChest(session, revisit);
                OpenChest(session, cooldown);
                OpenChest(session, optionalCooldown);
                int claimedCoins = session.Progress.Coins;
                session = Open();
                Assert.That(session.HasNodeEvent(first, revisit) || session.HasNodeEvent(first, cooldown), Is.False);
                Assert.That(session.TryEnterWorld(first), Is.True, session.LastError);
                Assert.That(session.GetPostgameWorldGeneration(first), Is.Zero);
                Assert.That(session.HasNodeEvent(first, optionalRevisit), Is.False, "Same-world entry preserves the unoffered generation.");
                Assert.That(session.TryEnterWorld(second), Is.True, session.LastError);
                Assert.That(session.TryEnterWorld(first), Is.True, session.LastError);
                Assert.That(session.HasNodeEvent(first, revisit), Is.True);
                Assert.That(session.HasNodeEvent(first, optionalRevisit), Is.True, "A real revisit can retry the absent optional slot.");
                Assert.That(session.HasNodeEvent(first, cooldown), Is.False);
                Assert.That(session.GetPostgameWorldGeneration(first), Is.EqualTo(1));
                Assert.That(session.GetPostgameWorldGeneration(second), Is.Zero);
                Assert.That(session.TryGetWildEncounterPreview(first, unresolved, out var again, out int sameLevel, out int sameStage), Is.True);
                Assert.That((again, sameLevel, sameStage), Is.EqualTo((wild, level, stage)));
                Assert.That(session.Progress.Coins, Is.EqualTo(claimedCoins));

                utc = utc.AddSeconds(61);
                Assert.That(session.HasNodeEvent(first, cooldown), Is.True);
                Assert.That(session.HasNodeEvent(first, unvisitedCooldown), Is.True, "An initially absent slot can mature on cooldown alone.");
                Assert.That(session.HasNodeEvent(first, optionalCooldown), Is.False, "The first timed retry remains absent.");
                Assert.That(session.GetPostgameWorldGeneration(first), Is.EqualTo(1), "A read does not reset the stored chest.");
                OpenChest(session, cooldown);
                Assert.That(session.GetPostgameWorldGeneration(first), Is.EqualTo(2));
                Assert.That(session.Progress.Coins, Is.EqualTo(claimedCoins + cooldown.RewardCoins));
                utc = utc.AddSeconds(60);
                Assert.That(session.HasNodeEvent(first, optionalCooldown), Is.True, "The next timed retry makes this slot available.");
                OpenChest(session, optionalCooldown);
                Assert.That(session.Progress.Coins, Is.EqualTo(claimedCoins + cooldown.RewardCoins + optionalCooldown.RewardCoins));
                session = Open();
                Assert.That(session.HasNodeEvent(first, optionalCooldown), Is.False);
                Assert.That(session.Progress.GetCurrentNodeId(first.Id), Is.EqualTo(optionalCooldown.Id));
                Assert.That(session.TryLeavePostgameAdventure(first), Is.True, session.LastError);
                Assert.That(session.Progress.GetCurrentNodeId(first.Id), Is.EqualTo("campaign-stop"));
                Assert.That(session.TryEnterWorld(origin), Is.True, session.LastError);
                Assert.That(session.TryEnterWorld(first), Is.True, session.LastError);
                Assert.That(session.Progress.GetCurrentNodeId(first.Id), Is.EqualTo(optionalCooldown.Id));
                Assert.That(session.HasNodeEvent(first, optionalCooldown), Is.False);
                Assert.That(session.Progress.GetCampaignCheckpointId(first.Id), Is.EqualTo("campaign-stop"));
            }
            finally
            {
                Object.DestroyImmediate(species);
                Object.DestroyImmediate(origin);
                Object.DestroyImmediate(second);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(catalog);
                Directory.Delete(folder, true);
            }

            WorldSession Open()
            {
                var session = new WorldSession(path, () => utc) { ExplorationContent = false };
                typeof(WorldSession).GetField("_adventureCatalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(session, catalog);
                return session;
            }

            void OpenChest(WorldSession session, MapNodeDefinition node)
            {
                Assert.That(session.TryBeginPlatformerTravel(first, node.Id), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                Assert.That(session.CompleteNode(first, node), Is.True, session.LastError);
            }

            static MapNodeDefinition Node(string id, NodeTrigger trigger, PostgameRegenerationPolicy policy) => new MapNodeDefinition
            {
                Id = id, Trigger = trigger, StandaloneGameplay = true, PostgameGameplay = true,
                PostgameRegeneration = policy, RewardCoins = 27
            };

            static MapNodeDefinition Optional(string id, NodeTrigger trigger, PostgameRegenerationPolicy policy)
            {
                var node = Node(id, trigger, policy);
                node.EndlessSpawnChancePercent = 80;
                node.RespawnCooldownSeconds = 60;
                return node;
            }
        }
    }
}
