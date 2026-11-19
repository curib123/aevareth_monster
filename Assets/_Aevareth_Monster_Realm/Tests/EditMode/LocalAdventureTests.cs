using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class LocalAdventureTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private const string World = "verdant-reach";
        private const string Job = "verdant-reach-local-boardwalk";

        [Test]
        public void CatalogAndPhysicalNodesAgreeForEveryInvestigationAndJob()
        {
            var catalog = RealmAdventureCatalog.Load();
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Maps/" + world.Id + ".asset");
                var jobs = LocalAdventure.Jobs(world.Index);
                Assert.That(jobs.Length, Is.EqualTo(1 + world.Index / 3));
                foreach (var task in jobs.Concat(LocalAdventure.Investigations(world.Index)))
                {
                    var quest = catalog.FindQuest(task.Id(world.Id));
                    Assert.That(quest, Is.Not.Null, task.Key);
                    Assert.That(quest.Retired, Is.False, task.Key);
                    var node = map.Nodes.Single(n => n.Id == task.SiteNode);
                    Assert.That(node.AdventureId, Is.EqualTo(quest.ActivityIds.Single()));
                    Assert.That(node.RewardCoins, Is.Zero, "The activity owns the payout.");
                    Assert.That(catalog.FindActivity(node.AdventureId).RewardCoins, Is.EqualTo(task.CoinBudget(world.Index)));
                    Assert.That(quest.IsLocalJob, Is.EqualTo(!task.Required));
                    if (!task.Required) Assert.That(map.Nodes.Single(n => n.Id == task.GiverNode).AdventureId, Is.EqualTo(quest.OfferActivityId));
                }
                Assert.That(LocalAdventure.Investigations(world.Index).Length, Is.EqualTo(world.Index / 4));
            }
        }

        [Test]
        public void AcceptReloadAbandonReacceptCompleteAndReplayPaysOnce()
        {
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aevareth-local-" + Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "world.json");
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Maps/" + World + ".asset");
                var catalog = RealmAdventureCatalog.Load();
                var commerce = CommerceCatalog.Load();
                var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Monsters/leafkit.asset");
                var team = new[] { starter };
                var job = catalog.FindQuest(Job);
                Assert.That(job, Is.Not.Null, "Verdant's saved world story must contain the boardwalk job.");
                var offer = catalog.FindActivity(job.OfferActivityId);
                var restore = catalog.FindActivity(job.ActivityIds.Single());
                File.WriteAllText(path, "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"coins\":20," +
                    "\"storyFlags\":[\"adventure-complete-verdant-reach-star-1\"],\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"" + offer.NodeId + "\"}]}");
                WorldSession Load()
                {
                    var loaded = new WorldSession(path);
                    Assert.That(loaded.TryInitializeAdventure(catalog, commerce, starter.Id, team), Is.True, loaded.LastError);
                    loaded.GetAdventureActivity(map, map.Nodes.Single(n => n.Id == offer.NodeId));
                    return loaded;
                }
                var session = Load();
                bool Resolve(string id, string choice, string receipt) => session.TryResolveAdventureActivity(catalog, id, choice, starter.Id, team, receipt);
                Assert.That(session.CanOfferLocalJob(job), Is.True);
                Assert.That(Resolve(restore.Id, "restore", "too-soon"), Is.False);
                Assert.That(Resolve(offer.Id, "accept", "first-offer"), Is.True, session.LastError);
                session = Load();
                Assert.That(session.IsTrackingLocalJob(job), Is.True);
                Assert.That(ExplorationGuidance.Destination(session, map).Id, Is.EqualTo(restore.NodeId));
                Assert.That(session.TryAbandonLocalJob(Job), Is.True);
                session = Load();
                Assert.That(session.IsLocalJobActive(job) || session.IsTrackingLocalJob(job), Is.False);
                Assert.That(session.CanOfferLocalJob(job), Is.True);
                Assert.That(Resolve(offer.Id, "accept", "first-offer"), Is.True);
                Assert.That(session.IsLocalJobActive(job), Is.False, "Retrying an old receipt must not reaccept an abandoned job.");
                Assert.That(Resolve(offer.Id, "accept", "second-offer"), Is.True, session.LastError);
                Assert.That(session.TryBeginPlatformerTravel(map, restore.NodeId), Is.True, session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                int coins = session.Progress.Coins;
                Assert.That(Resolve(restore.Id, "restore", "boardwalk-paid"), Is.True, session.LastError);
                session = Load();
                Assert.That(session.IsLocalJobFinished(job), Is.True);
                Assert.That(session.IsTrackingLocalJob(job) || session.IsLocalJobActive(job) || session.CanOfferLocalJob(job), Is.False);
                Assert.That(Resolve(restore.Id, "restore", "boardwalk-paid"), Is.True);
                Assert.That(session.Progress.Coins, Is.EqualTo(coins + restore.RewardCoins));
            }
            finally { directory.Delete(true); }
        }

        [Test]
        public void MarshJobResumesOnlyItsTwoNamedIndividuals()
        {
            const string world = "venomfen-marsh";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Maps/" + world + ".asset");
            var catalog = RealmAdventureCatalog.Load();
            var job = catalog.FindQuest(world + "-local-medicine-landing");
            Assert.That(job, Is.Not.Null, "The saved medicine landing job is required.");
            var slots = job.EncounterNodeIds.Select(id => map.Nodes.Single(n => n.Id == id)).ToArray();
            Assert.That(slots.Length, Is.EqualTo(2));
            var offer = catalog.FindActivity(job.OfferActivityId);
            var work = catalog.FindActivity(job.ActivityIds.Single());
            var untouched = map.Nodes.First(n => n.Trigger == NodeTrigger.Wild && n.IsFiniteWild && !slots.Contains(n) && string.IsNullOrEmpty(n.RequiredStoryFlag));
            var starter = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Monsters/leafkit.asset");
            var team = new[] { starter };
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aevareth-marsh-" + Guid.NewGuid().ToString("N")));
            try
            {
                string path = Path.Combine(directory.FullName, "world.json");
                File.WriteAllText(path, "{\"version\":13,\"currentMapId\":\"" + world + "\",\"storyFlags\":[\"" +
                    AdventureFlags.Done(FallingStarStory.BeatId(world, 1)) + "\"],\"currentNodes\":[{\"mapId\":\"" + world + "\",\"nodeId\":\"" + offer.NodeId + "\"}]}");
                WorldSession Load()
                {
                    var loaded = new WorldSession(path);
                    Assert.That(loaded.TryInitializeAdventure(catalog, CommerceCatalog.Load(), starter.Id, team), Is.True, loaded.LastError);
                    loaded.GetAdventureActivity(map, map.Nodes.Single(n => n.Id == offer.NodeId));
                    return loaded;
                }
                var session = Load();
                void Walk(string id)
                {
                    Assert.That(session.TryBeginPlatformerTravel(map, id), Is.True, session.LastError);
                    Assert.That(session.ArriveAtNode(), Is.True, session.LastError);
                }
                bool Resolve(AdventureActivity activity, string choice) => session.TryResolveAdventureActivity(catalog, activity.Id, choice, starter.Id, team, Guid.NewGuid().ToString("N"));
                void Clear(int index, bool capture)
                {
                    Walk(slots[index].Id);
                    Assert.That(session.VisitNode(map, slots[index].Id, 93), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
                    Assert.That(session.ResolveEncounter(true, capture), Is.True, session.LastError);
                    Assert.That(session.HasNodeEvent(map, slots[index]), Is.False);
                }
                foreach (var slot in slots)
                {
                    Assert.That(session.IsNodeVisible(map, slot), Is.False, slot.Id);
                    Assert.That(session.HasNodeEvent(map, slot), Is.False, slot.Id);
                }
                bool otherAvailable = session.HasNodeEvent(map, untouched);
                Assert.That(Resolve(offer, "accept"), Is.True, session.LastError);
                Assert.That(ExplorationGuidance.Destination(session, map).Id, Is.EqualTo(slots[0].Id));
                Clear(0, false);
                Assert.That(session.TryAbandonLocalJob(job.Id), Is.True, session.LastError);
                session = Load();
                Assert.That(session.HasNodeEvent(map, slots[0]) || session.HasNodeEvent(map, slots[1]), Is.False);
                Assert.That(session.IsNodeVisible(map, slots[1]), Is.False);
                Assert.That(session.HasNodeEvent(map, untouched), Is.EqualTo(otherAvailable));
                Walk(offer.NodeId);
                Assert.That(Resolve(offer, "accept"), Is.True, session.LastError);
                Assert.That(session.HasNodeEvent(map, slots[0]), Is.False);
                Assert.That(session.HasNodeEvent(map, slots[1]), Is.True);
                Assert.That(session.NextLocalJobNode(job), Is.EqualTo(slots[1].Id));
                Assert.That(Resolve(work, "restore"), Is.False);
                Clear(1, true);
                session = Load();
                Assert.That(session.NextLocalJobNode(job), Is.EqualTo(work.NodeId));
                Walk(work.NodeId);
                Assert.That(Resolve(work, "restore"), Is.True, session.LastError);
                session = Load();
                Assert.That(session.IsLocalJobFinished(job), Is.True);
                Assert.That(slots.All(n => !session.HasNodeEvent(map, n)), Is.True);
                Assert.That(session.HasNodeEvent(map, untouched), Is.EqualTo(otherAvailable));
            }
            finally { directory.Delete(true); }
        }

        [Test]
        public void ReturningResidentsRecallOnlyCompletedMeetingsAndRepairs()
        {
            var catalog = RealmAdventureCatalog.Load();
            var rowan = catalog.FindActivity("tideglass-coast-rowan-at-the-pier");
            var nessa = catalog.FindActivity("frostveil-expanse-inquiry-rescue-line");
            var lira = catalog.FindActivity("astral-reverie-inquiry-first-bearing");
            var mira = catalog.FindActivity("astral-reverie-inquiry-second-bearing");
            string path = Path.Combine(Path.GetTempPath(), "aevareth-cast-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var fresh = new WorldSession(path).Progress;
                foreach (var character in new[] { rowan, nessa, lira, mira })
                    Assert.That(LocalAdventure.ReturningGreeting(character, fresh), Is.Null);
                File.WriteAllText(path, "{\"version\":13,\"completedNodes\":[\"verdant-reach/traveler\"],\"storyFlags\":[" +
                    "\"adventure-complete-zephyr-heights-local-windsock\",\"adventure-complete-verdant-reach-local-boardwalk\"," +
                    "\"local-job-active-tideglass-coast-local-dive-bell\"]}");
                var restored = new WorldSession(path).Progress;
                Assert.That(LocalAdventure.ReturningGreeting(rowan, restored), Does.Contain("Emerald Falls"));
                Assert.That(LocalAdventure.ReturningGreeting(nessa, restored), Does.Contain("Sora"));
                Assert.That(LocalAdventure.ReturningGreeting(lira, restored), Does.Contain("boardwalk"));
                Assert.That(LocalAdventure.ReturningGreeting(mira, restored), Is.Null, "Accepting the coastal job leaves its outcome open.");
                File.WriteAllText(path, File.ReadAllText(path).Replace("local-job-active-tideglass", "adventure-complete-tideglass"));
                Assert.That(LocalAdventure.ReturningGreeting(mira, new WorldSession(path).Progress), Does.Contain("diver"));
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [Test]
        public void EarlierFragmentCreditsItsInquiriesWithoutRewardsOrLocalRepairs()
        {
            var directory = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "aevareth-inquiry-" + Guid.NewGuid().ToString("N")));
            try
            {
                var world = FallingStarStory.Find("astral-reverie");
                string path = Path.Combine(directory.FullName, "world.json");
                string fragment = AdventureFlags.Done(world.Beats[4].Id);
                File.WriteAllText(path, "{\"version\":13,\"coins\":313,\"storyFlags\":[\"" + fragment + "\"]}");
                var old = new WorldSession(path);
                Assert.That(LocalAdventure.CreditEarlierInvestigations(old.Progress), Is.True);
                Assert.That(LocalAdventure.Investigations(world.Index).All(t => old.IsAdventureComplete(t.Id(world.Id))), Is.True);
                Assert.That(old.Progress.Coins, Is.EqualTo(313));
                Assert.That(LocalAdventure.CreditEarlierInvestigations(old.Progress), Is.False);
                Assert.That(LocalAdventure.Jobs(world.Index).Any(t => old.IsAdventureComplete(t.Id(world.Id))), Is.False);
                var marsh = FallingStarStory.Find("venomfen-marsh");
                Assert.That(LocalAdventure.Investigations(marsh.Index).Any(t => old.IsAdventureComplete(t.Id(marsh.Id))), Is.False);
            }
            finally { directory.Delete(true); }
        }
    }
}
