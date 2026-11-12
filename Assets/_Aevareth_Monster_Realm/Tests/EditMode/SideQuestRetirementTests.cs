using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Side quests are out of play but every id, flag and saved location is preserved.</summary>
    public sealed class SideQuestRetirementTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void EveryOptionalSideQuestIsRetiredAndHiddenGuardiansStay()
        {
            var catalog = RealmAdventureCatalog.Load();
            var optional = catalog.Quests.Where(q => q.Optional).ToList();
            Assert.That(optional.Count, Is.EqualTo(55), "The 45 side quests and 10 hidden-guardian trails stay in the data.");
            foreach (var quest in optional)
            {
                bool hiddenGuardian = quest.Id.EndsWith(SideQuestRetirement.HiddenGuardianSuffix);
                Assert.That(quest.Retired, Is.EqualTo(!hiddenGuardian), quest.Id);
            }
            Assert.That(optional.Count(q => q.Retired), Is.EqualTo(45));
            Assert.That(catalog.Quests.Where(q => !q.Optional).All(q => !q.Retired), Is.True, "Main quests are never retired.");
        }

        [Test]
        public void RetiredActivitiesKeepTheirIdsFlagsAndNodesButNeverOpen()
        {
            var catalog = RealmAdventureCatalog.Load();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            var session = new WorldSession();
            var retired = catalog.Activities.Where(a => catalog.IsRetired(a)).ToList();
            Assert.That(retired.Count, Is.EqualTo(135), "45 side quests of three steps each remain in the saved data.");
            foreach (var activity in retired.Where(a => a.MapId == "verdant-reach"))
            {
                var node = map.Nodes.Single(n => n.Id == activity.NodeId);
                Assert.That(session.GetAdventureActivity(map, node), Is.Null, activity.Id + " must not open.");
                Assert.That(ExplorationGuidance.HasUnfinishedInteraction(session, map, node), Is.False, activity.Id);
                Assert.That(activity.Choices.Length, Is.GreaterThan(0), "The saved choices stay.");
            }
            var main = catalog.FindActivity("verdant-reach-main-1");
            Assert.That(session.GetAdventureActivity(map, map.Nodes.Single(n => n.Id == main.NodeId)), Is.Not.Null, "Main stops still open.");
        }

        [Test]
        public void TheGuidedStoryNeverStopsAtARetiredLocationAndStillFinishes()
        {
            var catalog = RealmAdventureCatalog.Load();
            var retiredNodes = catalog.Activities.Where(a => catalog.IsRetired(a)).Select(a => a.MapId + "/" + a.NodeId).ToHashSet();
            var stops = GuidedCampaignWalk.Walk("route-a");
            Assert.That(stops.Count, Is.GreaterThan(1500));
            foreach (var stop in stops.Where(s => retiredNodes.Contains(s.Map + "/" + s.Node)))
                Assert.That(stop.Event, Is.False, stop.Map + "/" + stop.Node + " was only walked through, never an event.");
            Assert.That(stops.Any(s => s.Event && s.Activity != null && catalog.IsRetired(catalog.FindActivity(s.Activity))), Is.False);
        }
    }
}
