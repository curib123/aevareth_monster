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
            if(_panel==null)_panel=gameObject.AddComponent<RealmPanel>();_panel.Open(activity.Title,_theme,closed);
            var body=_panel.Body;
            CommerceUi.Text("Activity Speaker",body,activity.Speaker+" · "+activity.Kind,_theme,.02f,.91f,.98f,.99f,28,true);
            var scroll=CommerceUi.Scroll("Activity Reading",body,.015f,.47f,.985f,.91f,out var reading);
            _readingContent=reading;_reading=CommerceUi.Text("Authored Activity Prompt",reading,activity.Prompt,_theme,0,0,1,1,32);_reading.alignment=TextAnchor.UpperLeft;
            reading.sizeDelta=new Vector2(0,640);Canvas.ForceUpdateCanvases();reading.sizeDelta=new Vector2(0,Mathf.Max(640,_reading.preferredHeight+24));
            _choices=CommerceUi.Rect("Activity Choices",body,.015f,.005f,.985f,.45f);
            BuildChoices();_panel.Ready();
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

            if(!string.IsNullOrEmpty(reason))_reading.text=_activity.Prompt+"\n\n"+reason;
        }
        public void Choose(int index)
        {
            if(!IsOpen||_lastActionFrame==Time.frameCount||index<0||index>=_activity.Choices.Length)return;_lastActionFrame=Time.frameCount;
            var choice=_activity.Choices[index];
            bool saved=_session.TryResolveAdventureActivity(_catalog,_activity.Id,choice.Id,_starter,_monsters,_transaction);
            string response=_session.LastAdventureResponse(_activity.Id);
            _reading.text=_activity.Prompt+"\n\n"+(!string.IsNullOrEmpty(response)?response:_session.LastError);
            Canvas.ForceUpdateCanvases();_readingContent.sizeDelta=new Vector2(0,Mathf.Max(640,_reading.preferredHeight+24));
            if(saved){_changed?.Invoke();BuildChoices();}
            else _transaction=Guid.NewGuid().ToString("N");
            _panel.Ready();
        }
        public void Close()=>_panel?.Close();
    }
}
