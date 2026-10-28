using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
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
        private readonly float[] _tabScroll={1f,1f,1f};
        private Button[] _tabs;
        private string _resumeFocusName,_resumeEvidence,_worldId;
        private float _evidenceScroll=1f,_rowTop;
        private int TabIndex=>_challenges?2:_sideQuests?1:0;
        private CommerceUiTheme _theme;
        private bool _challenges;
        private bool _sideQuests;
        private bool _atHome;
        private Action _goHome,_epilogue,_worlds;
        private MapDefinition _map;
        private Action<string> _guide;
        private Text _status;
        private int _lastCommandFrame=-1;
        private bool _building,_measuring,_fontMetricsDirty;
        private Vector2 _measuredViewport;
        private float _measuredWidth;
        private int _settlePasses;
        private void OnEnable(){Canvas.willRenderCanvases+=CheckLayout;Font.textureRebuilt+=FontRebuilt;}
        private void OnDisable(){Canvas.willRenderCanvases-=CheckLayout;Font.textureRebuilt-=FontRebuilt;}
        private void FontRebuilt(Font font){if(IsOpen&&!_measuring)_fontMetricsDirty=true;}
        public void ApplyLayout(){_panel?.ApplyLayout();ReflowRows(true);}
        private void CheckLayout()=>ReflowRows(false);
        public bool IsOpen=>_panel!=null&&_panel.IsOpen;
        public void Open(WorldSession session,RealmAdventureCatalog catalog,CommerceCatalog commerce,string starter,MonsterDefinition[] monsters,Action<RealmChallenge> launch,Action changed,Action closed,bool atHome,Action goHome,Action epilogue,MapDefinition map=null,Action<string> guide=null,Action worlds=null)
        {
            _map=map;_guide=guide;_worlds=worlds;
            _session=session;_catalog=catalog;_commerce=commerce;_starter=starter;_monsters=monsters;_launch=launch;_changed=changed;_theme=CommerceUiTheme.Load();_atHome=atHome;_goHome=goHome;_epilogue=epilogue;
            if(_worldId!=session.Progress.CurrentMapId){_challenges=false;_sideQuests=false;_resumeEvidence=null;_resumeFocusName=null;_worldId=session.Progress.CurrentMapId;for(int i=0;i<3;i++)_tabScroll[i]=1f;}
            if(_panel==null)_panel=gameObject.AddComponent<RealmPanel>();
            _panel.Open("Journey Journal",_theme,()=>{RememberNavigation();closed?.Invoke();});
            var body=_panel.Body;
            var objective=CommerceUi.Text("Current Quest Objective",body,Brief(_session.GetQuestObjective()),_theme,.015f,.90f,.985f,.995f,38);
            objective.rectTransform.anchorMin=new Vector2(.015f,1);objective.rectTransform.anchorMax=new Vector2(.985f,1);
            objective.rectTransform.pivot=new Vector2(.5f,1);objective.rectTransform.anchoredPosition=Vector2.zero;objective.rectTransform.sizeDelta=new Vector2(0,140);
            _tabs=new[]{
                CommerceUi.Button("Journal Quest Tab",body,"Story",_theme,.015f,.825f,.315f,.89f,ShowStory,false,38),
                CommerceUi.Button("Journal Side Quest Tab",body,"Side quests",_theme,.34f,.825f,.66f,.89f,ShowSideQuests,false,38),
                CommerceUi.Button("Journal Challenge Tab",body,"Postgame",_theme,.685f,.825f,.985f,.89f,()=>SwitchTab(2),false,38)};
            foreach(var tab in _tabs)
            {
                var rect=(RectTransform)tab.transform;rect.anchorMin=new Vector2(rect.anchorMin.x,1);rect.anchorMax=new Vector2(rect.anchorMax.x,1);
                rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-148);rect.sizeDelta=new Vector2(0,144);
            }
            _entries=CommerceUi.Scroll("Journal Entries",body,.015f,.015f,.985f,.81f,out _list);
            var entriesRect=(RectTransform)_entries.transform;entriesRect.anchorMax=new Vector2(.985f,1);entriesRect.offsetMax=new Vector2(0,-308);
            _panel.SetBackHandler(BackFromEvidence);
            _status=CommerceUi.Text("Journal Status",body,"",_theme,.015f,0,.985f,.06f,36);
            string evidence=_resumeEvidence;Show(_challenges);
            if(!string.IsNullOrEmpty(evidence)){ShowEvidence(evidence);_entries.verticalNormalizedPosition=_evidenceScroll;}
            RestoreFocus(_resumeFocusName);_panel.PreserveRestoredScroll();
        }
        private static string Brief(string value)
        {
            if(string.IsNullOrEmpty(value))return string.Empty;
            int end=value.IndexOfAny(new[]{'\n','.'});
            if(end>=0&&end<140)return value.Substring(0,end+(value[end]=='.'?1:0));
            if(value.Length<=140)return value;
            int space=value.LastIndexOf(' ',135);return value.Substring(0,space>0?space:135)+"\u2026";
        }
        private void ShowStory()=>SwitchTab(0);
        private void ShowSideQuests()=>SwitchTab(1);
        private void RememberNavigation()
        {
            if(_entries==null)return;
            if(_evidenceQuestId!=null){_resumeEvidence=_evidenceQuestId;_evidenceScroll=_entries.verticalNormalizedPosition;}
            else{_resumeEvidence=null;_tabScroll[TabIndex]=_entries.verticalNormalizedPosition;}
            var selected=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            if(selected!=null&&selected.transform.IsChildOf(_panel.Body))_resumeFocusName=selected.name;
        }
        private void SwitchTab(int tab)
        {
            RememberNavigation();_challenges=tab==2;_sideQuests=tab==1;_resumeEvidence=null;
            Show(_challenges);CommerceUi.Focus(_tabs[TabIndex]);
        }
        private void RestoreFocus(string name)
        {
            if(string.IsNullOrEmpty(name))return;
            foreach(var button in _panel.Body.GetComponentsInChildren<Button>())if(button.name==name){CommerceUi.Focus(button);break;}
        }
        public void Show(bool challenges)
        {
            _building=true;_challenges=challenges;_evidenceQuestId=null;SetStatus(string.Empty);
            _panel.SetMaximumLogicalHeight(challenges&&!_session.PostgameUnlocked?1300:0);
            CommerceUi.Clear(_list);Canvas.ForceUpdateCanvases();int index=0;_rowTop=0;
            for(int i=0;i<_tabs.Length;i++)
            {
                bool selected=i==TabIndex;var face=_tabs[i].GetComponent<Image>();
                face.color=selected?CommerceUi.Ink:CommerceUi.Paper;
                _tabs[i].GetComponentInChildren<Text>().color=selected?CommerceUi.Paper:CommerceUi.Ink;
            }
            if(!_atHome&&_map!=null)
            {
                var navigation=Row("Journal Travel",index++,1);float top=18;
                var home=CommerceUi.Button("Journal Return Home",navigation,"Return Home",_theme,0,0,1,1,()=>{Close();_goHome?.Invoke();},false,38);
                PlaceRow((RectTransform)home.transform,top,144);top+=162;
                var worlds=CommerceUi.Button("Journal World Map",navigation,"World Map",_theme,0,0,1,1,()=>{Close();_worlds?.Invoke();},false,38);
                PlaceRow((RectTransform)worlds.transform,top,144);FinishRow(navigation,top+162);
            }
            if(_challenges)BuildChallenges(ref index);else
            {
                string worldId = _session.Progress.CurrentMapId;
                foreach(var quest in _catalog.Quests)
                {
                    if(quest==null||!string.IsNullOrEmpty(quest.MapId)&&quest.MapId!=worldId||quest.Optional!=_sideQuests)continue;
                    int completed=0;AdventureActivity next=null;
                    foreach(var id in quest.ActivityIds){if(_session.IsAdventureComplete(id))completed++;else if(next==null)next=_catalog.FindActivity(id);}
                    var face=Row("JournalQuest_"+quest.Id,index++,1);float top=18;
                    RowText("Quest Title",face,quest.Title,ref top,42,true);
                    RowText("Quest Saved Progress",face,(quest.Optional?"Optional":"Story")+" \u00b7 "+completed+" / "+quest.ActivityIds.Length+" complete",ref top,34);
                    RowText("Quest Summary",face,next!=null?"Next: "+next.Title:"Quest complete",ref top,38);
                    string questId=quest.Id;
                    var action=CommerceUi.Button("JournalEvidence_"+quest.Id,face,"View quest",_theme,0,0,1,1,()=>ShowEvidence(questId),false,42);
                    PlaceRow((RectTransform)action.transform,top,144);top+=162;FinishRow(face,top);
                }
                if(_sideQuests&&_map!=null&&_guide!=null)
                    foreach(var node in _map.Nodes)
                    {
                        if(node==null)continue;
                        bool habitat=node.Trigger==NodeTrigger.Wild&&node.AllowReplay;
                        if(node.IsStory&&!habitat||!_session.IsNodeVisible(_map,node)||!_session.IsUnlocked(_map,node)||!habitat&&!_session.HasNodeEvent(_map,node))continue;
                        var activity=_session.GetAdventureActivity(_map,node);
                        if(node.Trigger==NodeTrigger.None&&activity==null||node.Trigger==NodeTrigger.Portal)continue;
                        bool canon=false;foreach(var chapter in _catalog.Chapters)if(chapter!=null&&chapter.MapId==_map.Id&&chapter.MainActivityIds!=null&&Array.IndexOf(chapter.MainActivityIds,activity?.Id)>=0){canon=true;break;}
                        if(canon)continue;
                        var face=Row("JournalVisit_"+node.Id,index++,1);float top=18;
                        RowText("Place Title",face,node.Title,ref top,40,true);
                        string id=node.Id;var visit=CommerceUi.Button("Visit_"+id,face,"Visit",_theme,0,0,1,1,()=>{Close();_guide(id);},false,38);
                        PlaceRow((RectTransform)visit.transform,top,144);FinishRow(face,top+162);
                    }
            }
            if(index==0)
            {
                var empty=Row("Journal Empty",0,1);float top=18;
                RowText("No Current Quests",empty,_sideQuests?"No side quests in this realm.":"No story quests in this realm.",ref top,38);FinishRow(empty,top+18);
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(1,_rowTop));_panel.Ready();
            Canvas.ForceUpdateCanvases();_entries.StopMovement();_entries.verticalNormalizedPosition=_tabScroll[TabIndex];
            _building=false;_settlePasses=2;ReflowRows(true);
        }
        private void RowText(string name,RectTransform parent,string value,ref float top,int size,bool heading=false)
        {
            var text=CommerceUi.Text(name,parent,value,_theme,.035f,0,.965f,1,size,heading);
            text.alignment=TextAnchor.UpperLeft;text.resizeTextForBestFit=false;
            Canvas.ForceUpdateCanvases();float height=Mathf.Max(size*1.3f,text.preferredHeight+8);
            PlaceRow(text.rectTransform,top,height);top+=height+8;
        }
        private static void PlaceRow(RectTransform rect,float top,float height)
        {
            rect.anchorMin=new Vector2(.035f,1);rect.anchorMax=new Vector2(.965f,1);rect.pivot=new Vector2(.5f,1);
            rect.anchoredPosition=new Vector2(0,-top);rect.sizeDelta=new Vector2(0,height);
        }
        private void FinishRow(RectTransform rect,float height){rect.sizeDelta=new Vector2(0,height);_rowTop+=height+14;}
        /// <summary>Replays only earned dialogue choices from this save; browsing never resolves an activity.</summary>
        public void ShowEvidence(string questId)
        {
            if(!IsOpen||string.IsNullOrEmpty(questId))return;
            RealmQuest quest=null;foreach(var candidate in _catalog.Quests)if(candidate!=null&&candidate.Id==questId){quest=candidate;break;}
            if(quest==null)return;
            _building=true;_panel.SetMaximumLogicalHeight(0);
            if(_evidenceQuestId==null)
            {
                _questScrollPosition=_challenges?1:_entries.verticalNormalizedPosition;
                _tabScroll[TabIndex]=_questScrollPosition;
            }
            _evidenceQuestId=quest.Id;CommerceUi.Clear(_list);float top=0;
            var back=CommerceUi.Button("Journal Evidence Back",_list,"Back to quests",_theme,0,0,1,1,_panel.Back,false,42);
            CommerceUi.GridCell((RectTransform)back.transform,0,1,990,144,16);top=160;
            var summary=CommerceUi.Surface("Journal Quest Details",_list,_theme).rectTransform;
            CommerceUi.GridCell(summary,0,1,990,1,16);summary.anchoredPosition=new Vector2(0,-top);float summaryTop=18;
            RowText("Full Quest Title",summary,quest.Title,ref summaryTop,42,true);
            RowText("Full Quest Summary",summary,quest.Summary,ref summaryTop,40);
            RowText("Full Current Objective",summary,_session.GetQuestObjective(),ref summaryTop,38);
            summary.sizeDelta=new Vector2(0,summaryTop+18);top+=summaryTop+34;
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
                var rect=CommerceUi.Surface("JournalEvidenceEntry_"+activity.Id,_list,_theme).rectTransform;CommerceUi.GridCell(rect,0,1,990,260,16);rect.anchoredPosition=new Vector2(0,-top);
                float entryTop=18;
                RowText("Evidence Activity Title",rect,activity.Title,ref entryTop,42,true);
                RowText("Recorded Choice",rect,caption,ref entryTop,36,true);
                RowText("Saved Choice Response",rect,response??string.Empty,ref entryTop,40);
                float height=entryTop+18;rect.sizeDelta=new Vector2(0,height);
                top+=height+16;count++;
            }
            if(count==0)
            {
                var empty=CommerceUi.Text("No Saved Evidence",_list,"No evidence has been recorded for this quest yet. Completed discoveries and chosen dialogue will appear here.",_theme,0,0,1,1,38);
                CommerceUi.GridCell(empty.rectTransform,0,1,990,230,16);empty.rectTransform.anchoredPosition=new Vector2(0,-top);top+=246;
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(1,top));SetStatus(string.Empty);
            Canvas.ForceUpdateCanvases();_entries.StopMovement();_entries.verticalNormalizedPosition=1;_panel.Ready();CommerceUi.Focus(back);
            _building=false;_settlePasses=2;ReflowRows(true);
        }
        private bool BackFromEvidence()
        {
            if(_evidenceQuestId==null)return false;
            string questId=_evidenceQuestId;Show(false);SetStatus(string.Empty);
            Canvas.ForceUpdateCanvases();_entries.StopMovement();_entries.verticalNormalizedPosition=_questScrollPosition;
            foreach(var button in _list.GetComponentsInChildren<Button>())if(button.name=="JournalEvidence_"+questId){CommerceUi.Focus(button);CommerceUi.Reveal(_entries,button.gameObject);break;}
            return true;
        }
        private RectTransform Row(string name,int index,float height)
        {
            var face=CommerceUi.Surface(name,_list,_theme);CommerceUi.GridCell(face.rectTransform,0,1,990,height,16);
            face.rectTransform.anchoredPosition=new Vector2(0,-_rowTop);
            if(height>1)_rowTop+=height+14;return face.rectTransform;
        }
        private void BuildChallenges(ref int index)
        {
            if(!_session.PostgameUnlocked)
            {
                var face=Row("Postgame Earned Gate",index++,1);float top=18;
                RowText("Postgame Requirement",face,"Concord awaits",ref top,42,true);
                RowText("Postgame Gate Detail",face,"Complete all ten guardians, restore the Lanterns, return through Astral Reverie, then finish the Home epilogue to unlock champion rematches, legendary investigations and the Battle Tower.",ref top,38);
                FinishRow(face,top+18);
                if(_session.CanBeginEpilogue(_catalog))
                {
                    var epilogue=Row("Home Epilogue",index++,1);top=18;
                    RowText("Epilogue Invitation",epilogue,"The Lanterns are restored. Your companions have a final story to share at Home.",ref top,40,true);
                    var action=CommerceUi.Button("Complete Home Epilogue",epilogue,"Gather at Home",_theme,0,0,1,1,CompleteEpilogue,true,42);
                    PlaceRow((RectTransform)action.transform,top,144);FinishRow(epilogue,top+162);
                }
            }
            else
            {
                foreach(var challenge in _catalog.Challenges)
                {
                    if(challenge==null)continue;var current=challenge;bool done=_session.IsAdventureComplete(challenge.Id),ready=true;
                    foreach(var flag in challenge.RequiredFlags)ready&=_session.Progress.HasStoryFlag(flag);
                    var face=Row("JournalChallenge_"+challenge.Id,index++,1);float top=18;
                    RowText("Challenge Title",face,challenge.Title+(done?" \u00b7 Completed":""),ref top,42,true);
                    RowText("Challenge Description",face,challenge.Description,ref top,38);
                    var begin=CommerceUi.Button("BeginChallenge_"+challenge.Id,face,done?"Rematch":ready?"Begin challenge":"Complete its investigations first",_theme,0,0,1,1,()=>_launch?.Invoke(current),true,42);begin.interactable=ready;
                    PlaceRow((RectTransform)begin.transform,top,144);FinishRow(face,top+162);
                }
            }
            var reward=Row("Owned Codex Milestones",index++,1);float rewardTop=18;
            RowText("Codex Rewards Title",reward,"Bonded Codex milestones",ref rewardTop,42,true);
            int owned=_session.GetOwnedMonsters(_starter,_monsters).Count;
            RowText("Codex Rewards Progress",reward,owned+" species bonded \u00b7 Milestones: 10, 25, 50",ref rewardTop,36);
            bool claimable=false;int nextMilestone=0;foreach(int threshold in new[]{10,25,50})
                if(!_session.Progress.HasCommerceClaim("codex-owned-"+threshold)){if(owned>=threshold)claimable=true;else if(nextMilestone==0)nextMilestone=threshold;}
            var claim=CommerceUi.Button("Claim Codex Milestones",reward,claimable?"Claim rewards":nextMilestone>0?"Next reward: "+nextMilestone+" bonded":"All rewards claimed",_theme,0,0,1,1,ClaimCodex,true,42);
            claim.interactable=claimable;PlaceRow((RectTransform)claim.transform,rewardTop,144);FinishRow(reward,rewardTop+162);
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
            bool ok=_session.TryClaimCodexRewards(_commerce,_starter,_monsters,Guid.NewGuid().ToString("N"));
            if(ok){float position=_entries.verticalNormalizedPosition;Show(true);_entries.verticalNormalizedPosition=position;SetStatus("Codex rewards claimed.");}else SetStatus(_session.LastError);
            _changed?.Invoke();
        }
        private void SetStatus(string message)
        {
            if(_status==null)return;_status.text=message??string.Empty;
            bool visible=!string.IsNullOrEmpty(message);_status.gameObject.SetActive(visible);
            float height=0;
            if(visible)
            {
                _status.resizeTextForBestFit=false;Canvas.ForceUpdateCanvases();height=_status.preferredHeight+12;
                _status.rectTransform.anchorMin=new Vector2(.015f,0);_status.rectTransform.anchorMax=new Vector2(.985f,0);
                _status.rectTransform.pivot=new Vector2(.5f,0);_status.rectTransform.anchoredPosition=Vector2.zero;_status.rectTransform.sizeDelta=new Vector2(0,height);
            }
            if(_entries!=null){var rect=(RectTransform)_entries.transform;rect.offsetMin=new Vector2(rect.offsetMin.x,height);}
        }
        private static float MeasuredHeight(Text text,float width)
        {
            var settings=text.GetGenerationSettings(new Vector2(Mathf.Max(1,width),0));
            return Mathf.Max(text.fontSize*1.35f,text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text,settings)/text.pixelsPerUnit+12);
        }
        private void ReflowRows(bool force)
        {
            if(!IsOpen||_list==null||_entries==null||_building||_measuring)return;
            float width=_list.rect.width;Vector2 viewport=_entries.viewport.rect.size;
            if(width<=1)return;
            if(!force&&!_fontMetricsDirty&&_settlePasses<=0&&Mathf.Abs(width-_measuredWidth)<.1f&&viewport==_measuredViewport)return;
            _measuring=true;float position=_entries.verticalNormalizedPosition;
            try
            {
                Canvas.ForceUpdateCanvases();float top=0;
                foreach(RectTransform row in _list)
                {
                    if(!row.gameObject.activeSelf)continue;
                    float height;
                    if(row.GetComponent<Button>()!=null)height=144;
                    else if(row.TryGetComponent<Text>(out var standalone))height=MeasuredHeight(standalone,width);
                    else
                    {
                        float rowTop=18;
                        foreach(Transform child in row)
                        {
                            if(!child.gameObject.activeSelf)continue;
                            if(child.TryGetComponent<Text>(out var text))
                            {
                                float textHeight=MeasuredHeight(text,width*.93f);
                                PlaceRow(text.rectTransform,rowTop,textHeight);rowTop+=textHeight+8;
                            }
                            else if(child.TryGetComponent<Button>(out var action)){PlaceRow((RectTransform)action.transform,rowTop,144);rowTop+=162;}
                        }
                        height=rowTop+18;
                    }
                    row.anchoredPosition=new Vector2(0,-top);row.sizeDelta=new Vector2(0,height);top+=height+14;
                }
                _list.sizeDelta=new Vector2(0,Mathf.Max(1,top));Canvas.ForceUpdateCanvases();
                _entries.StopMovement();_entries.verticalNormalizedPosition=position;
                _measuredWidth=_list.rect.width;_measuredViewport=_entries.viewport.rect.size;_fontMetricsDirty=false;
                if(_settlePasses>0)_settlePasses--;_panel.PreserveRestoredScroll();
            }
            finally{_measuring=false;}
        }
        private void LateUpdate()
        {
            if(!IsOpen)return;ReflowRows(false);if(EventSystem.current==null)return;
            var selected=EventSystem.current.currentSelectedGameObject;
            if(selected!=null&&selected.transform.IsChildOf(_panel.Body))_resumeFocusName=selected.name;
        }
        public void ShowCommandError(string error)=>SetStatus(error);
        public void Close()=>_panel?.Close();
    }
}
