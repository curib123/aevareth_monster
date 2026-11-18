using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// Authority oracle for the Falling Star journey: the real guidance (arrow and question mark), real travel, real node and battle
    /// resolution and the real session saves. Battle victories are supplied, not balance-tested.
    /// </summary>
    public sealed class RealmCampaignAuthorityReachabilityTests
    {
        [Test, Timeout(180000)]
        public void GuidanceAloneRestoresTheFallingStarInAllTenWorlds()
        {
            var journey = GuidedCampaignWalk.Play("route-a", null);
            var world = journey.World;
            Assert.That(world.Progress.HasStoryFlag(FallingStarStory.RestoredFlag), Is.True);
            Assert.That(PostgameRules.MainAdventureComplete(world.Progress), Is.True);
            foreach (var story in FallingStarStory.Worlds)
            {
                Assert.That(world.Progress.HasCompleted(story.Id, "guardian"), Is.True, story.Id + " Guardian");
                foreach (var beat in story.Beats)
                    Assert.That(world.IsAdventureComplete(beat.Id), Is.True, beat.Id);
                var chapter = journey.Catalog.Chapters.Single(c => c.MapId == story.Id);
                Assert.That(chapter.MainActivityIds.All(world.IsAdventureComplete), Is.True, story.Id);
            }
            Assert.That(journey.Stops.Count, Is.GreaterThanOrEqualTo(FallingStarStory.Worlds.Length * FallingStarStory.BeatsPerWorld));
            Assert.That(journey.Stops.Any(s => s.Activity != null && journey.Catalog.IsRetired(journey.Catalog.FindActivity(s.Activity)) && s.Event), Is.False,
                "A retired activity never becomes an event.");
            TestContext.WriteLine("Guided journey: " + journey.Stops.Count + " stops, supplied battle victories, in-memory save only.");
        }

        [Test, Timeout(180000)]
        public void TheJourneyVisitsEveryStepOfEveryWorldOnceAndInOrder()
        {
            var journey = GuidedCampaignWalk.Play("route-a", null);
            foreach (var chapter in journey.Catalog.Chapters)
                foreach (string id in chapter.MainActivityIds)
                {
                    var activity = journey.Catalog.FindActivity(id);
                    var map = journey.Maps.Single(m => m.Id == chapter.MapId);
                    var node = map.Nodes.Single(n => n.Id == activity.NodeId);
                    if (activity.RewardCoins > 0)
                        Assert.That(node.RewardCoins, Is.Zero, id + " already pays coins through its activity.");
                    int expectedCoins = activity.RewardCoins > 0 ? activity.RewardCoins : node.RewardCoins;
                    var stop = journey.Stops.Single(s => s.Event && s.Activity == id);
                    Assert.That(stop.CoinsEarned, Is.EqualTo(expectedCoins), id + " first-clear wallet delta");
                }
            var events = journey.Stops.Where(s => s.Event && s.Activity != null && s.Activity.Contains("-star-")).ToList();
            var expected = FallingStarStory.Worlds.SelectMany(world => world.Beats.Select(beat => beat.Id)).ToList();
            Assert.That(events.Select(s => s.Activity), Is.EqualTo(expected),
                "Each step is an event exactly once, in the story's order, with no skipping or repeating.");
            Assert.That(journey.Stops.Select(s => s.Map).Distinct().ToArray(), Is.EqualTo(FallingStarStory.Worlds.Select(w => w.Id).ToArray()),
                "Worlds are visited one after another and never revisited.");
            foreach (var stop in journey.Stops)
            {
                var story = FallingStarStory.Find(stop.Map);
                var map = journey.Maps.Single(m => m.Id == stop.Map);
                var beat = story.Beats.FirstOrDefault(b => b.Id == stop.Activity);
                if (beat != null) Assert.That(stop.Node, Is.EqualTo(beat.NodeId), "The arrow points at the step's own place.");
                Assert.That(map.Nodes.Any(n => n.Id == stop.Node), Is.True, stop.Map + "/" + stop.Node);
            }
        }

        [Test, Timeout(240000)]
        public void GuidedStoryReloadsEveryStepAndCompletesItsHomeEpilogueExactlyOnce()
        {
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-story-checkpoints-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "world.json");
            try
            {
                var journey = GuidedCampaignWalk.Play("route-a", path);
                var world = journey.World;
                Assert.That(journey.Reloads, Is.EqualTo(journey.Stops.Count), "Every committed stop was reloaded from disk and matched.");
                Assert.That(journey.Reloads, Is.GreaterThanOrEqualTo(FallingStarStory.Worlds.Length * FallingStarStory.BeatsPerWorld));
                foreach (var story in FallingStarStory.Worlds) Assert.That(world.Progress.HasCompleted(story.Id, "guardian"), Is.True, story.Id);
                foreach (string flag in PostgameRules.FinalStoryFlags) Assert.That(world.Progress.HasStoryFlag(flag), Is.True, flag);
                var current = journey.Maps.Single(map => map.Id == world.Progress.CurrentMapId);
                Assert.That(ExplorationGuidance.ShouldReturnHome(world, current), Is.True, "The arrow now points home.");
                Assert.That(world.CanBeginEpilogue(journey.Catalog), Is.True);
                var home = journey.Maps[0];
                var epilogueNode = home.Nodes.Single(n => n.AdventureId == "concord-epilogue");
                Assert.That(world.IsUnlocked(home, epilogueNode), Is.True, "The Home epilogue's place opens: " + world.GetLockedReason(home, epilogueNode));
                Assert.That(world.PostgameUnlocked, Is.False, "The Home epilogue is still an explicit final acceptance.");
                Assert.That(world.TryCompleteEpilogue(journey.Catalog, Guid.NewGuid().ToString("N")), Is.True, world.LastError);
                Assert.That(new WorldSession(path).PostgameUnlocked, Is.True);
                string committed = File.ReadAllText(path);
                int coins = world.Progress.Coins;
                Assert.That(world.TryCompleteEpilogue(journey.Catalog, Guid.NewGuid().ToString("N")), Is.True);
                Assert.That(File.ReadAllText(path), Is.EqualTo(committed), "Reopening a finished epilogue must not save or grant again.");
                Assert.That(world.Progress.Coins, Is.EqualTo(coins));
                TestContext.WriteLine("Reloaded " + journey.Reloads + " committed guided steps; all ten worlds and the Home epilogue complete. Battle victories supplied; fixture saves only.");
            }
            finally
            {
                // This unique test directory contains only its own progress, backups and temporary writes.
                foreach (string file in Directory.GetFiles(directory)) File.Delete(file);
                Directory.Delete(directory);
            }
        }
    }
}
