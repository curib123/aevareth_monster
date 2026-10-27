using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Authored activity choices and recovery hints; all completion/rewards use WorldSession transactions.</summary>
    public sealed class AdventureActivityView:MonoBehaviour
    {
        private RealmPanel _panel;
        private Text _reading;
        private RectTransform _readingContent;
        private ScrollRect _readingScroll;
        private Button _storyDetails;
        private bool _fullStory;
        private string _response;
        private WorldSession _session;
        private RealmAdventureCatalog _catalog;
        private AdventureActivity _activity;
        private string _starter,_transaction;
        private MonsterDefinition[] _monsters;
        private RectTransform _choices;
        private CommerceUiTheme _theme;
        private Action _changed,_rest;
        private int _lastActionFrame=-1;
        public bool IsOpen=>_panel!=null&&_panel.IsOpen;
        public string ActivityId=>_activity?.Id;
        public void Open(WorldSession session,RealmAdventureCatalog catalog,AdventureActivity activity,string starter,MonsterDefinition[] monsters,Action changed,Action closed,Action rest)
        {
            _session=session;_catalog=catalog;_activity=activity;_starter=starter;_monsters=monsters;_changed=changed;_rest=rest;
            _transaction=Guid.NewGuid().ToString("N");_lastActionFrame=-1;_theme=CommerceUiTheme.Load();
            _fullStory=false;_response=string.Empty;
            if(_panel==null)_panel=gameObject.AddComponent<RealmPanel>();_panel.Open(AdventureFieldView.CompactStopTitle(activity.Title),_theme,closed);
            var body=_panel.Body;
            CommerceUi.Text("Activity Speaker",body,activity.Speaker,_theme,.02f,.91f,.98f,.99f,28,true);
            _readingScroll=CommerceUi.Scroll("Activity Reading",body,.015f,.52f,.985f,.91f,out var reading);
            _readingContent=reading;_reading=CommerceUi.Text("Authored Activity Prompt",reading,Opening(activity),_theme,0,0,1,1,32);_reading.alignment=TextAnchor.UpperLeft;
            reading.sizeDelta=new Vector2(0,640);Canvas.ForceUpdateCanvases();reading.sizeDelta=new Vector2(0,Mathf.Max(640,_reading.preferredHeight+24));
            _storyDetails=CommerceUi.Button("Activity Story Details",body,"Read full story",_theme,.035f,.43f,.965f,.51f,ToggleStory,false,28);
            _choices=CommerceUi.Rect("Activity Choices",body,.015f,.005f,.985f,.42f);
            BuildChoices();_panel.Ready();
        }
        private static string Opening(AdventureActivity activity)
        {
            string text=activity.Prompt??string.Empty;
            if(activity.Kind==AdventureKind.Puzzle||text.Length<=280)return text;
            int sentences=0,lastEnd=0;
            for(int i=0;i<text.Length;i++)
            {
                if(text[i]!='.'&&text[i]!='!'&&text[i]!='?')continue;
                if(i+1<text.Length&&!char.IsWhiteSpace(text[i+1]))continue;
                if(i>=280&&lastEnd>0)break;
                lastEnd=i+1;if(++sentences==2)break;
            }
            // Keep an unusually long single sentence intact; details never remove evidence.
            return lastEnd>0?text.Substring(0,lastEnd):text;
        }
        private void ToggleStory()
        {
            _fullStory=!_fullStory;AevarethUiRuntime.PlayCue("sfx_ui_page_turn");
            SetReading(_fullStory?(_activity.Prompt??string.Empty)+(string.IsNullOrEmpty(_response)?"":"\n\n"+_response)
                :string.IsNullOrEmpty(_response)?Opening(_activity):_response);
            _storyDetails.GetComponentInChildren<Text>().text=_fullStory?"Back to conversation":"Read full story";
        }
        private void SetReading(string text)
        {
            _reading.text=text;
            Canvas.ForceUpdateCanvases();_readingContent.sizeDelta=new Vector2(0,Mathf.Max(640,_reading.preferredHeight+24));
            _readingScroll.StopMovement();_readingScroll.verticalNormalizedPosition=1;
        }
        private void BuildChoices()
        {
            CommerceUi.Clear(_choices);
            if(_activity.Kind!=AdventureKind.Camp&&_session.IsAdventureComplete(_activity.Id))
            {
                CommerceUi.Button("Continue Adventure Activity",_choices,"Continue",_theme,.05f,.25f,.95f,.65f,Close);
                return;
            }
            string reason=_session.AdventureActivityError(_activity);int count=_activity.Choices?.Length??0;
            for(int i=0;i<count;i++)
            {
                var choice=_activity.Choices[i];if(choice==null)continue;int index=i;
                float h=.88f/Mathf.Max(4,count),top=.99f-i*h;
                var button=CommerceUi.Button("AdventureChoice_"+choice.Id,_choices,choice.Caption,_theme,.015f,top-h+.02f,.985f,top,()=>Choose(index),true,29);
                bool unlocked=string.IsNullOrEmpty(reason);foreach(var flag in choice.RequiredFlags)unlocked&=_session.Progress.HasStoryFlag(flag);button.interactable=unlocked;
            }

            if(!string.IsNullOrEmpty(reason))SetReading(Opening(_activity)+"\n\n"+reason);
        }
        public void Choose(int index)
        {
            if(!IsOpen||_lastActionFrame==Time.frameCount||index<0||index>=_activity.Choices.Length)return;_lastActionFrame=Time.frameCount;
            var choice=_activity.Choices[index];
            int revisionBefore=_session.RecoveryRevision;
            bool saved=_session.TryResolveAdventureActivity(_catalog,_activity.Id,choice.Id,_starter,_monsters,_transaction);
            string response=_session.LastAdventureResponse(_activity.Id);
            _response=!string.IsNullOrEmpty(response)?response:_session.LastError;
            _fullStory=false;
            SetReading(saved?_response:Opening(_activity)+"\n\n"+_response);
            _storyDetails.GetComponentInChildren<Text>().text="Read full story";
            if(saved)
            {
                if(_session.RecoveryRevision!=revisionBefore)
                {
                    string cue=_activity.Kind==AdventureKind.Puzzle?"sfx_world_puzzle_success":
                        _activity.Kind==AdventureKind.Camp?"sfx_rest_camp":
                        _activity.Kind==AdventureKind.Discovery?"sfx_codex_discovery":
                        _activity.Kind==AdventureKind.Supply?"sfx_world_treasure_open":
                        _activity.Kind==AdventureKind.Quest?"sfx_quest_claim":
                        _activity.Kind==AdventureKind.Epilogue?"sfx_epilogue_resolution":"sfx_story_choice_commit";
                    AevarethUiRuntime.PlayCue(cue);
                }
                _changed?.Invoke();BuildChoices();
            }
            else
            {
                AevarethUiRuntime.PlayCue(_activity.Kind==AdventureKind.Puzzle&&!choice.Correct?"sfx_world_puzzle_incorrect":"ui_error");
                _transaction=Guid.NewGuid().ToString("N");
            }
            _panel.Ready();
        }
        public void Close()=>_panel?.Close();
    }
}
