using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmJournalEvidenceTests
    {
        [Test] public void JournalExposesReadOnlySavedQuestEvidence()
        {Assert.That(typeof(AdventureJournalView).GetMethod("ShowEvidence",new[]{typeof(string)}),Is.Not.Null,"Returning players need a saved-clue route.");}

        [Test] public void EvidenceShowsOnlyCompletedChosenResponseAndBackKeepsTheSameModalWithoutWriting()
        {
            var show=typeof(AdventureJournalView).GetMethod("ShowEvidence",new[]{typeof(string)});Assert.That(show,Is.Not.Null);
            string folder=Path.Combine(Path.GetTempPath(),"realm-journal-evidence-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);string path=Path.Combine(folder,"world.json");
            var canvas=new GameObject("Journal Evidence Canvas",typeof(RectTransform),typeof(Canvas));canvas.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)canvas.transform).sizeDelta=new Vector2(1080,1920);
            var catalog=ScriptableObject.CreateInstance<RealmAdventureCatalog>();var commerce=CommerceCatalog.CreateDefaults();
            const string chosen="The saved bridge clue says the third bell opens the arch.",alternate="UNSELECTED ROOT CHANNEL SPOILER",future="UNEARNED LAST GATE SPOILER";
            catalog.Quests=new[]{new RealmQuest{Id="clue-quest",Title="Bridge Notes",Summary="Follow remembered evidence.",ActivityIds=new[]{"bridge-clue","future-clue","legacy-clue"}}};
            catalog.Activities=new[]{
                new AdventureActivity{Id="bridge-clue",QuestId="clue-quest",Title="Remembered Bell",Prompt="PROMPT IS NOT REPLAYED",Choices=new[]{new AdventureChoice{Id="bridge",Caption="Ask about the bridge",Response=chosen},new AdventureChoice{Id="root",Response=alternate}}},
                new AdventureActivity{Id="future-clue",QuestId="clue-quest",Title="UNFINISHED TITLE SPOILER",Choices=new[]{new AdventureChoice{Id="future",Response=future}}},
                new AdventureActivity{Id="legacy-clue",QuestId="clue-quest",Title="Legacy discovery",Choices=new[]{new AdventureChoice{Id="unrecorded",Response="UNRECORDED CHOICE SPOILER"}}}
            };
            try
            {
                string[] flags={AdventureFlags.Done("bridge-clue"),AdventureFlags.Choice("bridge-clue","bridge"),AdventureFlags.Choice("future-clue","future"),AdventureFlags.Done("legacy-clue")};
                File.WriteAllText(path,"{\"version\":13,\"storyFlags\":["+string.Join(",",flags.Select(f=>"\""+f+"\""))+"]}");var session=new WorldSession(path);string saved=File.ReadAllText(path);int closes=0;
                var view=canvas.AddComponent<AdventureJournalView>();view.Open(session,catalog,commerce,"leafkit",Array.Empty<MonsterDefinition>(),null,null,()=>closes++,true,null,null);
                show.Invoke(view,new object[]{"clue-quest"});
                string text=string.Join("\n",view.GetComponentsInChildren<Text>().Select(t=>t.text));
                Assert.That(text,Does.Contain(chosen).And.Contain("Remembered Bell").And.Contain("Legacy discovery"));
                Assert.That(text,Does.Not.Contain(alternate).And.Not.Contain(future).And.Not.Contain("UNFINISHED TITLE SPOILER").And.Not.Contain("UNRECORDED CHOICE SPOILER").And.Not.Contain("PROMPT IS NOT REPLAYED"));
                Assert.That(view.GetComponentsInChildren<RealmPanel>().Length,Is.EqualTo(1));
                view.GetComponentsInChildren<Button>().Single(b=>b.name=="Journal Evidence Back").onClick.Invoke();
                Assert.That(view.IsOpen,Is.True);Assert.That(closes,Is.Zero);Assert.That(view.GetComponentsInChildren<Button>().Any(b=>b.name=="JournalEvidence_clue-quest"),Is.True);
                Assert.That(File.ReadAllText(path),Is.EqualTo(saved));
            }
            finally{Object.DestroyImmediate(canvas);Object.DestroyImmediate(catalog);Object.DestroyImmediate(commerce);foreach(var f in Directory.GetFiles(folder))File.Delete(f);Directory.Delete(folder);}
        }
    }
}
