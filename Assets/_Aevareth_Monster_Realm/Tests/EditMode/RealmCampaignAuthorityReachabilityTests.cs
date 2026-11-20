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
        public void EachMandatoryChapterPaysSuppliesAndCoinsWithoutExperienceFromScriptedOutcomes()
        {
            const string lead = "leafkit";
            var starter = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var commerce = CommerceCatalog.Load();
            var entered = new System.Collections.Generic.Dictionary<string, WorldProgress>();
            var latest = new System.Collections.Generic.Dictionary<string, WorldProgress>();
            // The walk plays each Guardian as a real battle and resolves every other step as a scripted outcome.
            var scriptedXp = new System.Collections.Generic.Dictionary<string, int>();
            var battleXp = new System.Collections.Generic.Dictionary<string, int>();
            int observedXp = 0;
            var journey = GuidedCampaignWalk.Play("route-a", null, (session, map, node, phase) =>
            {
                if (phase == "start")
                {
                    if (map.Id == "verdant-reach")
                        Assert.That(session.EnsureStarterLevel(lead, new[] { starter }), Is.True, session.LastError);
                    entered.Add(map.Id, session.Progress);
                    scriptedXp[map.Id] = battleXp[map.Id] = 0;
                }
                else
                {
                    var bucket = node.Trigger == NodeTrigger.Boss ? battleXp : scriptedXp;
                    bucket[map.Id] += session.Progress.GetMonsterExperience(lead) - observedXp;
                }
                observedXp = session.Progress.GetMonsterExperience(lead);
                // WorldSession publishes a new progress object for each successful save.
                latest[map.Id] = session.Progress;
            });

            int lastCoins = 0;
            foreach (var world in FallingStarStory.Worlds)
            {
                var before = entered[world.Id];
                var after = latest[world.Id];
                int startXp = before.GetMonsterExperience(lead), endXp = after.GetMonsterExperience(lead);
                int coins = after.Coins - before.Coins, gained = endXp - startXp;
                var supplies = after.Inventory.Where(kv => kv.Value > before.GetItemCount(kv.Key))
                    .ToDictionary(kv => kv.Key, kv => kv.Value - before.GetItemCount(kv.Key));
                int retailCoins = 0;
                foreach (var item in supplies)
                {
                    var offer = commerce.FindItem(item.Key);
                    Assert.That(offer, Is.Not.Null, world.Id + " item " + item.Key);
                    if (offer.PriceCurrency == Currency.Coins) retailCoins += item.Value * offer.Price;
                }
                var regionalPrism = commerce.PrismFor(journey.Maps.Single(map => map.Id == world.Id).Element);
                int regionalSupply = 3 + world.Index / 3;
                Assert.That(supplies[regionalPrism.Id], Is.EqualTo(regionalSupply), world.Id + " native capture supply");
                int expectedValue = regionalSupply * regionalPrism.Price + commerce.FindItem(ItemIds.VitalDraught).Price +
                    commerce.FindItem(ItemIds.EmpowerElixir).Price + commerce.FindItem(ItemIds.WeakeningFlask).Price;
                // Chapter 2 also pays one growth food that rises in tier across the worlds, plus a Draw Ticket in alternating worlds.
                string food = world.Index < 3 ? ItemIds.GrowthBerry : world.Index < 6 ? ItemIds.SpiritFruit :
                    world.Index < 9 ? ItemIds.ElderNectar : ItemIds.AstralFeast;
                expectedValue += commerce.FindItem(food).Price +
                    (world.Index % 2 == 0 ? commerce.FindItem(WayfarerDrawCatalog.DrawTicketId).Price : 0);
                Assert.That(retailCoins, Is.EqualTo(expectedValue), world.Id + " full supply basket");
                int remaining = Math.Max(0, MonsterGrowth.ExperienceToNextLevel(endXp) - MonsterGrowth.ExperienceIntoLevel(endXp));
                int events = journey.Stops.Count(s => s.Map == world.Id && s.Event);
                TestContext.WriteLine($"{world.Id} first-clear events {events}, coins {coins}, crystals {after.Crystals - before.Crystals}, " +
                    $"XP {gained} ({startXp} to {endXp}, levels {before.GetMonsterLevel(lead)} to {after.GetMonsterLevel(lead)}), " +
                    $"XP still needed for the next level {remaining}, supplies {string.Join(", ", supplies.Select(kv => kv.Key + " x" + kv.Value))}, " +
                    $"coin-priced supply replacement cost {retailCoins}, wallet buys {coins / regionalPrism.Price} additional native prisms");
                Assert.That(coins, Is.GreaterThan(lastCoins), world.Id + " first-clear wallet");
                Assert.That(scriptedXp[world.Id], Is.Zero, world.Id + " scripted outcomes grant no XP");
                Assert.That(gained, Is.EqualTo(battleXp[world.Id]), world.Id + " XP comes only from the played Guardian battle");
                Assert.That(supplies.Count, Is.Positive, world.Id + " supplies");
                lastCoins = coins;
            }
            Assert.That(journey.World.Progress.GetMonsterExperience(lead), Is.EqualTo(
                MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel) + battleXp.Values.Sum()));
            var settled = journey.World.Progress;
            var finale = FallingStarStory.Worlds.Last().Last;
            Assert.That(journey.World.TryResolveAdventureActivity(journey.Catalog, finale.Id, FallingStarStory.ContinueChoice,
                lead, journey.Monsters, Guid.NewGuid().ToString("N")), Is.True, journey.World.LastError);
            Assert.That(journey.World.Progress, Is.SameAs(settled), "Revisiting a finished celebration must not publish another reward.");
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
