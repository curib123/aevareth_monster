using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Read-only authored quest progress with explicit earned postgame commands.</summary>
    public sealed class AdventureJournalView:MonoBehaviour
    {
        private RealmPanel _panel;
        private WorldSession _session;
        private RealmAdventureCatalog _catalog;
        private CommerceCatalog _commerce;
        private MonsterDefinition[] _monsters;
        private string _starter;
        private Action<RealmChallenge> _launch;
        private Action _changed;
        private RectTransform _list;
        private ScrollRect _entries;
        private string _evidenceQuestId;
        private float _questScrollPosition=1f;
        private const float QuestRowHeight=440f,ChallengeRowHeight=440f;
        private CommerceUiTheme _theme;
        private bool _challenges;
        private bool _sideQuests;
        private bool _atHome;
        private Action _goHome,_epilogue;
        private Text _status;
        private int _lastCommandFrame=-1;
        public bool IsOpen=>_panel!=null&&_panel.IsOpen;
        public void Open(WorldSession session,RealmAdventureCatalog catalog,CommerceCatalog commerce,string starter,MonsterDefinition[] monsters,Action<RealmChallenge> launch,Action changed,Action closed,bool atHome,Action goHome,Action epilogue)
        {
            _session=session;_catalog=catalog;_commerce=commerce;_starter=starter;_monsters=monsters;_launch=launch;_changed=changed;_theme=CommerceUiTheme.Load();_challenges=false;_sideQuests=false;_atHome=atHome;_goHome=goHome;_epilogue=epilogue;
            if(_panel==null)_panel=gameObject.AddComponent<RealmPanel>();_panel.Open("Journey Journal",_theme,closed);
            var body=_panel.Body;
            CommerceUi.Text("Current Quest Objective",body,_session.GetQuestObjective(),_theme,.015f,.835f,.985f,.99f,31,true);
            CommerceUi.Button("Journal Quest Tab",body,"Story",_theme,.015f,.735f,.315f,.825f,ShowStory,true,36);
            CommerceUi.Button("Journal Side Quest Tab",body,"Side quests",_theme,.34f,.735f,.66f,.825f,ShowSideQuests,false,36);
            CommerceUi.Button("Journal Challenge Tab",body,"Postgame",_theme,.685f,.735f,.985f,.825f,()=>Show(true),false,36);
            _entries=CommerceUi.Scroll("Journal Entries",body,.015f,.14f,.985f,.725f,out _list);
            _panel.SetBackHandler(BackFromEvidence);
            _status=CommerceUi.Text("Journal Status",body,"",_theme,.015f,0,.985f,.13f,27);Show(false);
        }
        private void ShowStory() { _sideQuests=false; Show(false); }
        private void ShowSideQuests() { _sideQuests=true; Show(false); }
        public void Show(bool challenges)
        {
            _challenges=challenges;_evidenceQuestId=null;if(_status!=null)_status.text=string.Empty;CommerceUi.Clear(_list);int index=0;
            if(_challenges)BuildChallenges(ref index);else
            {
                string worldId = _session.Progress.CurrentMapId;
                foreach(var quest in _catalog.Quests)
                {
                    // Reduce 95 campaign entries to the current world's main story.
                    // Optional investigations remain in the explicit Side quests tab.
                    if(quest==null||!string.IsNullOrEmpty(quest.MapId)&&quest.MapId!=worldId||quest.Optional!=_sideQuests)continue;
                    int completed=0;AdventureActivity next=null;
                    foreach(var id in quest.ActivityIds){if(_session.IsAdventureComplete(id))completed++;else if(next==null)next=_catalog.FindActivity(id);}
                    var face=Row("JournalQuest_"+quest.Id,index++,QuestRowHeight);
                    CommerceUi.Text("Quest Title",face,quest.Title+(quest.Optional?" · Optional":" · Regional"),_theme,.035f,.77f,.965f,.985f,31,true);
                    CommerceUi.Text("Quest Summary",face,quest.Summary,_theme,.035f,.50f,.965f,.77f,27);
                    CommerceUi.Text("Quest Saved Progress",face,completed+" / "+quest.ActivityIds.Length+" complete"+(next!=null?" · Next: "+next.Title:" · Complete"),_theme,.035f,.335f,.965f,.50f,26);
                    string questId=quest.Id;CommerceUi.Button("JournalEvidence_"+quest.Id,face,"Evidence",_theme,.05f,.015f,.95f,.33f,()=>ShowEvidence(questId),false,36);
                }
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(300,index*((_challenges?ChallengeRowHeight:QuestRowHeight)+16)));_panel.Ready();
        }
        /// <summary>Replays only earned dialogue choices from this save; browsing never resolves an activity.</summary>
        public void ShowEvidence(string questId)
        {
            if(!IsOpen||string.IsNullOrEmpty(questId))return;
            RealmQuest quest=null;foreach(var candidate in _catalog.Quests)if(candidate!=null&&candidate.Id==questId){quest=candidate;break;}
            if(quest==null)return;
            if(_evidenceQuestId==null)_questScrollPosition=_challenges?1:_entries.verticalNormalizedPosition;
            _evidenceQuestId=quest.Id;CommerceUi.Clear(_list);float top=0;
            var back=CommerceUi.Button("Journal Evidence Back",_list,"Back to quests",_theme,0,0,1,1,_panel.Back,false,36);
            CommerceUi.GridCell((RectTransform)back.transform,0,1,990,140,16);top=156;
            int count=0;
            foreach(var id in quest.ActivityIds)
            {
                // A choice flag on an unfinished activity is insufficient to reveal its response.
                if(!_session.IsAdventureComplete(id))continue;
                var activity=_catalog.FindActivity(id);if(activity==null)continue;
                AdventureChoice chosen=null;
                foreach(var choice in activity.Choices)if(choice!=null&&_session.Progress.HasStoryFlag(AdventureFlags.Choice(activity.Id,choice.Id))){chosen=choice;break;}
                string response=chosen!=null?chosen.Response:"Completed. This save has no recorded dialogue choice.";
                string caption=chosen!=null?chosen.Caption:"Saved discovery";
                var entry=CommerceUi.Button("JournalEvidenceEntry_"+activity.Id,_list,"",_theme,0,0,1,1,null,false);
                var rect=(RectTransform)entry.transform;CommerceUi.GridCell(rect,0,1,990,260,16);rect.anchoredPosition=new Vector2(0,-top);
                CommerceUi.Text("Evidence Activity Title",rect,activity.Title,_theme,.035f,.74f,.965f,.98f,32,true);
                var choiceLabel=CommerceUi.Text("Recorded Choice",rect,caption,_theme,.035f,.56f,.965f,.75f,26,true);
                var text=CommerceUi.Text("Saved Choice Response",rect,response??string.Empty,_theme,.035f,.035f,.965f,.56f,28);text.alignment=TextAnchor.UpperLeft;text.resizeTextForBestFit=false;
                Canvas.ForceUpdateCanvases();float responseHeight=Mathf.Max(92,text.preferredHeight+24),captionHeight=Mathf.Max(44,choiceLabel.preferredHeight+8);
                float height=104+captionHeight+responseHeight;rect.sizeDelta=new Vector2(0,height);
                PlaceEvidenceText(rect.Find("Evidence Activity Title") as RectTransform,height-80,64);
                PlaceEvidenceText(choiceLabel.rectTransform,height-88-captionHeight,captionHeight);
                PlaceEvidenceText(text.rectTransform,16,responseHeight);
                top+=height+16;count++;
            }
            if(count==0)
            {
                var empty=CommerceUi.Text("No Saved Evidence",_list,"No evidence has been recorded for this quest yet. Completed discoveries and chosen dialogue will appear here.",_theme,0,0,1,1,30);
                CommerceUi.GridCell(empty.rectTransform,0,1,990,230,16);empty.rectTransform.anchoredPosition=new Vector2(0,-top);top+=246;
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(300,top));_status.text=quest.Title+" · Saved evidence";
            Canvas.ForceUpdateCanvases();_entries.StopMovement();_entries.verticalNormalizedPosition=1;_panel.Ready();CommerceUi.Focus(back);
        }
        private static void PlaceEvidenceText(RectTransform rect,float bottom,float height)
        {
            if(rect==null)return;rect.anchorMin=new Vector2(.035f,0);rect.anchorMax=new Vector2(.965f,0);rect.pivot=new Vector2(.5f,0);
            rect.anchoredPosition=new Vector2(0,bottom);rect.sizeDelta=new Vector2(0,height);
        }
        private bool BackFromEvidence()
        {
            if(_evidenceQuestId==null)return false;
            string questId=_evidenceQuestId;Show(false);_status.text=string.Empty;
            Canvas.ForceUpdateCanvases();_entries.StopMovement();_entries.verticalNormalizedPosition=_questScrollPosition;
            foreach(var button in _list.GetComponentsInChildren<Button>())if(button.name=="JournalEvidence_"+questId){CommerceUi.Focus(button);CommerceUi.Reveal(_entries,button.gameObject);break;}
            return true;
        }
        private RectTransform Row(string name,int index,float height)
        {var face=CommerceUi.Surface(name,_list,_theme);CommerceUi.GridCell(face.rectTransform,index,1,990,height,16);return face.rectTransform;}
        private void BuildChallenges(ref int index)
        {
            if(!_session.PostgameUnlocked)
            {
                var face=Row("Postgame Earned Gate",index++,ChallengeRowHeight);
                CommerceUi.Text("Postgame Requirement",face,"Concord awaits",_theme,.04f,.67f,.96f,.96f,34,true);
                CommerceUi.Text("Postgame Gate Detail",face,"Complete all ten guardians, restore the Lanterns, return through Astral Reverie, then finish the Home epilogue to unlock champion rematches, legendary investigations and the Battle Tower.",_theme,.04f,.08f,.96f,.67f,28);
                if(_session.CanBeginEpilogue(_catalog))
                {
                    var epilogue=Row("Home Epilogue",index++,ChallengeRowHeight);
                    CommerceUi.Text("Epilogue Invitation",epilogue,"The Lanterns are restored. Your companions have a final story to share at Home.",_theme,.04f,.40f,.96f,.97f,30,true);
                    CommerceUi.Button("Complete Home Epilogue",epilogue,"Gather at Home",_theme,.05f,.04f,.95f,.37f,CompleteEpilogue,true,36);
                }
            }
            else
            {
                foreach(var challenge in _catalog.Challenges)
                {
                    if(challenge==null)continue;var current=challenge;bool done=_session.IsAdventureComplete(challenge.Id),ready=true;
                    foreach(var flag in challenge.RequiredFlags)ready&=_session.Progress.HasStoryFlag(flag);
                    var face=Row("JournalChallenge_"+challenge.Id,index++,ChallengeRowHeight);
                    CommerceUi.Text("Challenge Title",face,challenge.Title+(done?" · Completed":""),_theme,.04f,.74f,.96f,.98f,31,true);
                    CommerceUi.Text("Challenge Description",face,challenge.Description,_theme,.04f,.365f,.96f,.74f,27);
                    var begin=CommerceUi.Button("BeginChallenge_"+challenge.Id,face,done?"Rematch":ready?"Begin challenge":"Complete its investigations first",_theme,.05f,.035f,.95f,.35f,()=>_launch?.Invoke(current),true,36);begin.interactable=ready;
                }
            }
            var reward=Row("Owned Codex Milestones",index++,ChallengeRowHeight);
            CommerceUi.Text("Codex Rewards Title",reward,"Bonded Codex milestones",_theme,.04f,.72f,.96f,.96f,31,true);
            int owned=_session.GetOwnedMonsters(_starter,_monsters).Count;
            CommerceUi.Text("Codex Rewards Progress",reward,owned+" / 50 species bonded · Rewards at 10, 25 and 50",_theme,.04f,.37f,.96f,.70f,27);
            CommerceUi.Button("Claim Codex Milestones",reward,"Claim earned rewards",_theme,.05f,.025f,.95f,.35f,ClaimCodex,true,36);
        }
        private void CompleteEpilogue()
        {
            if(_lastCommandFrame==Time.frameCount)return;_lastCommandFrame=Time.frameCount;
            if(!_atHome){Close();_goHome?.Invoke();return;}
            Close();_epilogue?.Invoke();
        }
        private void ClaimCodex()
        {
            if(_lastCommandFrame==Time.frameCount)return;_lastCommandFrame=Time.frameCount;
            bool ok=_session.TryClaimCodexRewards(_commerce,_starter,_monsters,Guid.NewGuid().ToString("N"));_status.text=ok?"Earned Codex rewards are saved. Already claimed rewards cannot be awarded twice.":_session.LastError;_changed?.Invoke();
        }
        public void ShowCommandError(string error){if(_status!=null)_status.text=error;}
        public void Close()=>_panel?.Close();
    }
}
