using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Side quests and the retired main acts are out of play, but every id, flag and saved choice is preserved.</summary>
    public sealed class SideQuestRetirementTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void EveryRetiredQuestIsPreservedAndHiddenGuardiansStay()
        {
            var catalog = RealmAdventureCatalog.Load();
            var optional = catalog.Quests.Where(q => q.Optional).ToList();
            var falling = FallingStarStory.Worlds.Select(world => FallingStarStory.QuestId(world.Id)).ToHashSet();
            Assert.That(catalog.Quests.Count(q => falling.Contains(q.Id)), Is.EqualTo(10), "The Falling Star has one quest per world.");
            Assert.That(catalog.Quests.Where(q => falling.Contains(q.Id)).All(q => !q.Retired && !q.Optional), Is.True,
                "The Falling Star quests are the only required, active quests.");
            foreach (var quest in optional)
            {
                bool hiddenGuardian = quest.Id.EndsWith(SideQuestRetirement.HiddenGuardianSuffix);
                Assert.That(quest.Retired, Is.EqualTo(!hiddenGuardian && !quest.IsLocalJob), quest.Id);
            }
            Assert.That(optional.Count(q => q.Id.EndsWith(SideQuestRetirement.HiddenGuardianSuffix)), Is.EqualTo(10), "The ten hidden-guardian trails stay playable.");
            Assert.That(catalog.Quests.Where(q => !q.Optional).All(q => !q.Retired), Is.True, "Only optional (retired) quests are retired; required ones never are.");
            Assert.That(catalog.Quests.Length, Is.EqualTo(135), "105 earlier quests, 22 local jobs and eight connected investigations.");
        }

        [Test]
        public void RetiredActivitiesKeepTheirIdsFlagsAndChoicesButNeverOpen()
        {
            var catalog = RealmAdventureCatalog.Load();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            var session = new WorldSession();
            var retired = catalog.Activities.Where(a => catalog.IsRetired(a)).ToList();
            Assert.That(retired.Count, Is.EqualTo(580), "Every earlier side-quest and main-act step remains in the saved data.");
            foreach (var activity in retired.Where(a => a.MapId == "verdant-reach"))
            {
                Assert.That(activity.Choices.Length, Is.GreaterThan(0), "The saved choices stay: " + activity.Id);
                // A place that now holds a Falling Star step opens that step instead; only places still bound to the retired one must stay shut.
                var node = map.Nodes.Single(n => n.Id == activity.NodeId);
                if (node.AdventureId != activity.Id) continue;
                Assert.That(session.GetAdventureActivity(map, node), Is.Null, activity.Id + " must not open.");
                Assert.That(ExplorationGuidance.HasUnfinishedInteraction(session, map, node), Is.False, activity.Id);
            }
            var first = FallingStarStory.Find("verdant-reach").Beats[0];
            Assert.That(session.GetAdventureActivity(map, map.Nodes.Single(n => n.Id == first.NodeId)), Is.Not.Null, "The first Falling Star step opens.");
            Assert.That(catalog.IsRetired(catalog.FindActivity("verdant-reach-main-1")), Is.True, "The earlier first main step is kept, retired.");
        }

        [Test]
        public void TheGuidedStoryNeverStopsAtARetiredLocationAndStillFinishes()
        {
            var catalog = RealmAdventureCatalog.Load();
            var maps = RealmAdventureContent.WorldIds.ToDictionary(id => id, id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset"));
            // A place is retired only while it is still bound to a retired activity.
            var retiredNodes = maps.SelectMany(pair => pair.Value.Nodes.Where(n => n != null && !string.IsNullOrEmpty(n.AdventureId) &&
                catalog.IsRetired(catalog.FindActivity(n.AdventureId))).Select(n => pair.Key + "/" + n.Id)).ToHashSet();
            var stops = GuidedCampaignWalk.Walk("route-a");
            Assert.That(stops.Count, Is.GreaterThanOrEqualTo(FallingStarStory.Worlds.Length * FallingStarStory.BeatsPerWorld));
            foreach (var stop in stops.Where(s => retiredNodes.Contains(s.Map + "/" + s.Node)))
                Assert.That(stop.Event, Is.False, stop.Map + "/" + stop.Node + " was only walked through, never an event.");
            Assert.That(stops.Any(s => s.Event && s.Activity != null && catalog.IsRetired(catalog.FindActivity(s.Activity))), Is.False);
        }
    }
}
