using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator RealmJournalEvidenceNativeCancelReturnsToTheSameQuestThenClosesOnce()
        {
            _keyboard=InputSystem.AddDevice<Keyboard>();var catalog=RealmAdventureCatalog.Load();
            var quest=catalog.Quests.First(q=>q.ActivityIds.Any(id=>catalog.FindActivity(id)?.Choices.Any(c=>c.Correct&&!string.IsNullOrEmpty(c.Response))==true));
            var activity=quest.ActivityIds.Select(catalog.FindActivity).First(a=>a!=null&&a.Choices.Any(c=>c.Correct&&!string.IsNullOrEmpty(c.Response)));var choice=activity.Choices.First(c=>c.Correct&&!string.IsNullOrEmpty(c.Response));
            File.WriteAllText(WorldPath,"{\"version\":13,\"currentMapId\":\""+quest.MapId+"\",\"storyFlags\":[\""+AdventureFlags.Done(activity.Id)+"\",\""+AdventureFlags.Choice(activity.Id,choice.Id)+"\"]}");
            yield return LoadScene(HomePath);yield return Click(ActiveCommerceButton("Realm Journal Button"));
            var view=SceneComponent<AdventureJournalView>();string saved=File.ReadAllText(WorldPath);
            if(quest.Optional)yield return Click(ActiveCommerceButton("Journal Side Quest Tab"));
            yield return Click(ActiveCommerceButton("JournalEvidence_"+quest.Id));
            Assert.That(view.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t=>t.text==choice.Response),Is.True);
            Assert.That(view.GetComponentsInChildren<RealmPanel>().Length,Is.EqualTo(1));
            yield return UiAuditRecorder.Capture("realm-journal-saved-chosen-clue");
            yield return PressCollectionKey(Key.Escape);Assert.That(view.IsOpen,Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject.name,Is.EqualTo("JournalEvidence_"+quest.Id));
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
            yield return PressCollectionKey(Key.Escape);Assert.That(view.IsOpen,Is.False);Assert.That(SceneComponent<RealmAdventureHost>().IsOpen,Is.False);Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));
        }
    }
}
