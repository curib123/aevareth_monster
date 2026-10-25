using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator RealmHomeEpilogueChoiceUnlocksSavedPostgameAndLaunchesTowerThroughJournal()
        {
            // A legitimate migrated completed campaign has all original milestones, but has not
            // accepted a Concord epilogue. Browsing the Journal must never grant that acceptance.
            string completed=string.Join(",",PostgameRules.WorldIds.Select(id=>"\""+id+"/guardian\""));
            string flags=string.Join(",",PostgameRules.FinalStoryFlags.Select(flag=>"\""+flag+"\""));
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"completedNodes\":["+completed+"],\"storyFlags\":["+flags+"]}");
            yield return LoadScene(HomePath);
            var world=AppRoot.Instance.World;var catalog=RealmAdventureCatalog.Load();
            Assert.That(world.CanBeginEpilogue(catalog),Is.True);Assert.That(world.PostgameUnlocked,Is.False);
            yield return Click(ActiveCommerceButton("Realm Journal Button"));
            yield return Click(ActiveCommerceButton("Journal Challenge Tab"));
            Assert.That(world.PostgameUnlocked,Is.False);
            Assert.That(SceneComponent<AdventureJournalView>().GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("BeginChallenge_")),Is.False,
                "Legendary and Tower launch actions stay unavailable until the earned epilogue is accepted.");
            var journal=SceneComponent<AdventureJournalView>();var entries=journal.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Journal Entries");
            var gather=ActiveCommerceButton("Complete Home Epilogue");CommerceUi.Reveal(entries,gather.gameObject);yield return null;
            yield return Click(gather);
            var activity=SceneComponent<AdventureActivityView>();var authored=catalog.Activities.Single(a=>a.Kind==AdventureKind.Epilogue);
            Assert.That(activity.IsOpen,Is.True);Assert.That(activity.ActivityId,Is.EqualTo(authored.Id));
            Assert.That(SceneComponent<AdventureJournalView>().IsOpen,Is.False);Assert.That(world.PostgameUnlocked,Is.False);
            Assert.That(activity.GetComponentsInChildren<Button>().Count(b=>b.name.StartsWith("AdventureChoice_")),Is.EqualTo(authored.Choices.Length));
            yield return UiAuditRecorder.Capture("realm-home-authored-epilogue-choice");
            var choice=authored.Choices.First(c=>c.Correct);
            yield return Click(ActiveCommerceButton("AdventureChoice_"+choice.Id));
            Assert.That(world.PostgameUnlocked,Is.True);Assert.That(new WorldSession(WorldPath).PostgameUnlocked,Is.True);
            Assert.That(world.Progress.HasStoryFlag(AdventureFlags.Choice(authored.Id,choice.Id)),Is.True);
            Assert.That(activity.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(choice.Response)),Is.True);
            yield return Click(ActiveCommerceButton("Continue Adventure Activity"));
            Assert.That(activity.IsOpen,Is.False,"Continue closes the actual epilogue modal immediately.");
            yield return WaitFor(()=>!SceneComponent<HomeScreen>().IsCollectionOpen&&FindButton("Realm Journal Button",false).interactable,"Epilogue close guard releases Home input and Journal after the closing frame.");
            Assert.That(SceneComponent<HomeScreen>().IsCollectionOpen,Is.False);
            yield return Click(ActiveCommerceButton("Realm Journal Button"));yield return Click(ActiveCommerceButton("Journal Challenge Tab"));
            journal=SceneComponent<AdventureJournalView>();entries=journal.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Journal Entries");
            foreach(var legend in catalog.Challenges.Where(c=>c.Legendary))
                Assert.That(journal.GetComponentsInChildren<Button>().Single(b=>b.name=="BeginChallenge_"+legend.Id).interactable,Is.False,"A saved epilogue does not invent the legendary investigation evidence.");
            var tower=catalog.Challenges.Single(c=>c.TowerFloor==1);var begin=ActiveCommerceButton("BeginChallenge_"+tower.Id);
            CommerceUi.Reveal(entries,begin.gameObject);yield return null;
            yield return UiAuditRecorder.Capture("realm-journal-earned-tower-first-floor");
            yield return Click(begin);yield return WaitForScene(BattlePath);
            Assert.That(AppRoot.Instance.World.Encounter.Node.Id,Is.EqualTo(tower.NodeId));
            Assert.That(CurrentBattleScreen().State,Is.Not.Null);Assert.That(AppRoot.Instance.World.Encounter.Node.Trigger,Is.EqualTo(NodeTrigger.Trainer));Assert.That(FindButton("BattleCaptureButton",false).interactable,Is.False);
            Assert.That(new WorldSession(WorldPath).PostgameUnlocked,Is.True);
        }
    }
}
