using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmJournalEvidenceTests
    {
        [Test] public void JournalExposesReadOnlySavedQuestEvidence()
        {Assert.That(typeof(AdventureJournalView).GetMethod("ShowEvidence",new[]{typeof(string)}),Is.Not.Null,"Returning players need a saved-clue route.");}

        [Test] public void ModernPostgameJournalShowsTheActualCampaignGate()
        {
            string path = Path.Combine(Path.GetTempPath(), "godmon-journal-" + Guid.NewGuid().ToString("N") + ".json");
            var canvas = new GameObject("Campaign Journal Canvas", typeof(RectTransform), typeof(Canvas));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, 1920);
            try
            {
                var catalog = RealmAdventureCatalog.Load();
                var view = canvas.AddComponent<AdventureJournalView>();
                string ReadGate()
                {
                    var session = new WorldSession(path) { ExplorationContent = false };
                    view.Open(session, catalog, CommerceCatalog.Load(), "leafkit", Array.Empty<MonsterDefinition>(),
                        null, null, null, true, null, null);
                    view.GetComponentsInChildren<Button>().Single(button => button.name == "Journal Challenge Tab").onClick.Invoke();
                    return view.GetComponentsInChildren<Text>().Single(label => label.name == "Postgame Gate Detail").text;
                }
                Assert.That(ReadGate(), Does.Contain("Eclipse Eternum").And.Contain("main objectives").And.Not.Contain("Falling Star"));
                Assert.That(File.Exists(path), Is.False, "Viewing the gate is read only.");
                view.Close();
                var completions = catalog.Worlds.Where(map => !map.IsEndless)
                    .Select(map => "\"" + map.Id + "/" + map.CampaignCompletionNodeId + "\"");
                string save = "{\"version\":22,\"currentMapId\":\"eclipse-eternum\",\"completedNodes\":[" +
                    string.Join(",", completions) + "]}";
                File.WriteAllText(path, save);
                Assert.That(ReadGate(), Does.Contain("Enter Origin Realm").And.Contain("Adventure Atlas"));
                Assert.That(File.ReadAllText(path), Is.EqualTo(save));
            }
            finally
            {
                Object.DestroyImmediate(canvas);
                File.Delete(path);
            }
        }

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
        [Test] public void CompactQuestRowsKeepFullLoreInDetailsAndReopenTheSelectedTabWithoutWriting()
        {
            string folder=Path.Combine(Path.GetTempPath(),"journal-layout-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);string path=Path.Combine(folder,"world.json");
            // The Journal only tells what has been done, so each investigation needs one finished step to appear in the list.
            File.WriteAllText(path,"{\"version\":13,\"storyFlags\":["+string.Join(",",Enumerable.Range(0,12).Select(i=>"\""+AdventureFlags.Done("optional-step-"+i)+"\""))+"]}");string saved=File.ReadAllText(path);
            var canvas=new GameObject("Journal Layout Canvas",typeof(RectTransform),typeof(Canvas));canvas.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)canvas.transform).sizeDelta=new Vector2(1080,1280);
            var catalog=ScriptableObject.CreateInstance<RealmAdventureCatalog>();var commerce=CommerceCatalog.CreateDefaults();
            GameObject temporaryEvents=null;
            if(EventSystem.current==null)
            {
                temporaryEvents=new GameObject("Journal Focus Events",typeof(EventSystem));
                typeof(EventSystem).GetMethod("OnEnable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(temporaryEvents.GetComponent<EventSystem>(),null);
            }
            string lore=string.Join(" ",Enumerable.Repeat("The remembered lantern illuminates the complete history of this realm.",60));
            catalog.Quests=Enumerable.Range(0,12).Select(i=>new RealmQuest{Id="optional-"+i,Title="Optional investigation "+i,Optional=true,Summary=lore,ActivityIds=new[]{"optional-step-"+i}}).ToArray();
            var session=new WorldSession(path);var view=canvas.AddComponent<AdventureJournalView>();
            try
            {
                Action open=()=>view.Open(session,catalog,commerce,"leafkit",Array.Empty<MonsterDefinition>(),null,null,null,true,null,null);
                open();view.GetComponentsInChildren<Button>().Single(b=>b.name=="Journal Side Quest Tab").onClick.Invoke();
                var scroll=view.GetComponentsInChildren<ScrollRect>().Single();Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=0;
                var final=(RectTransform)scroll.content.Find("JournalQuest_optional-11");
                Assert.That(scroll.content.rect.height,Is.GreaterThanOrEqualTo(-final.anchoredPosition.y+final.rect.height));
                Assert.That(view.GetComponentsInChildren<Text>().Any(t=>t.text==lore),Is.False,"The list reserves long lore for quest details.");
                view.Close();open();scroll=view.GetComponentsInChildren<ScrollRect>().Single();
                Assert.That(view.GetComponentsInChildren<Button>().Any(b=>b.name=="JournalEvidence_optional-11"),Is.True);
                Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.02f),"Reopening retains the optional quest list position.");
                view.ShowEvidence("optional-11");
                var description=view.GetComponentsInChildren<Text>().Single(t=>t.name=="Full Quest Summary");
                Assert.That(description.text,Is.EqualTo(lore));
                Assert.That(description.rectTransform.rect.height,Is.GreaterThanOrEqualTo(description.preferredHeight));
                scroll.verticalNormalizedPosition=.45f;
                EventSystem.current.SetSelectedGameObject(view.GetComponentsInChildren<Button>().Single(b=>b.name=="Journal Evidence Back").gameObject);
                view.Close();open();Assert.That(view.GetComponentsInChildren<Text>().Any(t=>t.name=="Full Quest Summary"&&t.text==lore),Is.True,"Reopening retains the selected quest details.");
                scroll=view.GetComponentsInChildren<ScrollRect>().Single();
                typeof(RealmPanel).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view.GetComponent<RealmPanel>(),null);
                Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(.45f).Within(.02f),"The first update preserves restored detail scroll even when Back has focus.");
                view.GetComponentsInChildren<Button>().Single(b=>b.name=="Journal Evidence Back").onClick.Invoke();
                scroll=view.GetComponentsInChildren<ScrollRect>().Single();
                Assert.That(scroll.verticalNormalizedPosition,Is.EqualTo(0).Within(.02f),"Returning from reopened details retains the originating quest list position.");
                Assert.That(view.GetComponentsInChildren<Button>().Any(b=>b.name=="JournalEvidence_optional-11"),Is.True,"The originating optional tab is retained.");
                float fullHeight=view.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Realm Safe Portrait").rect.height;
                view.Show(true);view.ApplyLayout();
                var compactFrame=view.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Realm Safe Portrait");
                Assert.That(compactFrame.rect.height,Is.LessThan(fullHeight),"Locked postgame uses a compact sheet.");
                var close=(RectTransform)view.GetComponentsInChildren<Button>().Single(b=>b.name=="Close Realm Panel").transform;
                Assert.That(close.rect.height,Is.GreaterThanOrEqualTo(144));
                var closeCorners=new Vector3[4];close.GetWorldCorners(closeCorners);
                Assert.That(compactFrame.InverseTransformPoint(closeCorners[0]).y,Is.GreaterThanOrEqualTo(compactFrame.rect.yMin));
                Assert.That(compactFrame.InverseTransformPoint(closeCorners[2]).y,Is.LessThanOrEqualTo(compactFrame.rect.yMax));
                var claim=view.GetComponentsInChildren<Button>().Single(b=>b.name=="Claim Codex Milestones");
                Assert.That(claim.interactable,Is.False,"No unearned claim should be offered.");
                Assert.That(claim.GetComponentInChildren<Text>().text,Does.Contain("Next reward"));
                ((RectTransform)canvas.transform).sizeDelta=new Vector2(720,1280);view.ApplyLayout();
                foreach(var label in view.GetComponentsInChildren<Text>().Where(t=>t.name=="Postgame Gate Detail"||t.name=="Codex Rewards Progress"))
                    Assert.That(label.rectTransform.rect.height,Is.GreaterThanOrEqualTo(label.preferredHeight),"Current-width reflow retains every line.");
                scroll=view.GetComponentsInChildren<ScrollRect>().Single();scroll.verticalNormalizedPosition=0;
                var last=(RectTransform)scroll.content.GetChild(scroll.content.childCount-1);
                Assert.That(scroll.content.rect.height,Is.GreaterThanOrEqualTo(-last.anchoredPosition.y+last.rect.height));
                Assert.That(File.ReadAllText(path),Is.EqualTo(saved));
            }
            finally{if(temporaryEvents!=null){typeof(EventSystem).GetMethod("OnDisable",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(temporaryEvents.GetComponent<EventSystem>(),null);Object.DestroyImmediate(temporaryEvents);}Object.DestroyImmediate(canvas);Object.DestroyImmediate(catalog);Object.DestroyImmediate(commerce);foreach(var file in Directory.GetFiles(folder))File.Delete(file);Directory.Delete(folder);}
        }
        [Test] public void SharedRealmPanelFitsTheActualCanvasUnderAnOffsetScaledOwner()
        {
            var canvasObject=new GameObject("Nested Modal Canvas",typeof(RectTransform),typeof(Canvas));
            var canvas=canvasObject.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            var canvasRect=(RectTransform)canvas.transform;canvasRect.sizeDelta=new Vector2(1080,1920);
            var cameraObject=new GameObject("Nested Modal Camera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();
            var target=new RenderTexture(720,1280,0);camera.targetTexture=target;canvas.worldCamera=camera;
            var owner=CommerceUi.Rect("Offset scaled owner",canvasRect);owner.anchorMin=owner.anchorMax=Vector2.one*.5f;owner.sizeDelta=new Vector2(400,500);owner.anchoredPosition=new Vector2(170,260);owner.localScale=Vector3.one*.7f;
            try
            {
                var panel=owner.gameObject.AddComponent<RealmPanel>();panel.Open("Nested Journal",CommerceUiTheme.Load(),null);
                foreach(var size in new[]{new Vector2(1080,1920),new Vector2(900,1600)})
                {
                    canvasRect.sizeDelta=size;panel.ApplyLayout();
                    foreach(string name in new[]{"Realm Modal Overlay","Realm Safe Portrait"})
                    {
                        var rect=owner.GetComponentsInChildren<RectTransform>().Single(r=>r.name==name);var corners=new Vector3[4];rect.GetWorldCorners(corners);
                        Vector2 min=canvasRect.InverseTransformPoint(corners[0]),max=canvasRect.InverseTransformPoint(corners[2]);
                        Assert.That(Vector2.Distance(min,canvasRect.rect.min),Is.LessThan(.1f),name+" covers the actual lower canvas corner.");
                        Assert.That(Vector2.Distance(max,canvasRect.rect.max),Is.LessThan(.1f),name+" covers the actual upper canvas corner.");
                    }
                }
            }
            finally{camera.targetTexture=null;Object.DestroyImmediate(canvasObject);Object.DestroyImmediate(cameraObject);Object.DestroyImmediate(target);}
        }
    }
}
