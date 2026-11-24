using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Scene-local adventure sheets, sharing the existing session and modal ownership.</summary>
    public sealed class RealmAdventureHost:MonoBehaviour
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private WorldMapScreen _worldMap;
        [SerializeField] private MonsterDefinition[] _monsters=Array.Empty<MonsterDefinition>();
        [SerializeField] private MapDefinition[] _maps=Array.Empty<MapDefinition>();
        [SerializeField] private Button[] _journalButtons=Array.Empty<Button>(),_restButtons=Array.Empty<Button>();
        [SerializeField] private Button _navigationAnchor;
        private RealmAdventureCatalog _catalog;
        private CommerceCatalog _commerce;
        [SerializeField] private AdventureActivityView _activity;
        [SerializeField] private AdventureJournalView _journal;
        [SerializeField] private RealmPanel _rest;
        [SerializeField] private Button _restAll;
        [SerializeField] private ScrollRect _restScroll;
        [SerializeField] private Button[] _resupplyButtons=Array.Empty<Button>();
        [SerializeField] private ItemDefinition[] _resupplyItems=Array.Empty<ItemDefinition>();
        private WorldSession _activityMusicSession;
        public bool MusicEpiloguePresented => _activity != null && _activity.IsOpen && _catalog?.FindActivity(_activity.ActivityId)?.Kind == AdventureKind.Epilogue && _activityMusicSession != null && !_activityMusicSession.ScenariosEnabled && _activityMusicSession.IsAdventureComplete(_activity.ActivityId);
        [SerializeField] private Text _restStatus;
        private int _closedFrame=-1,_restoreFrame=-1,_lastCommandFrame=-1;
        public bool IsOpen=>(_activity!=null&&_activity.IsOpen)||(_journal!=null&&_journal.IsOpen)||(_rest!=null&&_rest.IsOpen);
        public bool CoversInput=>IsOpen||_closedFrame==Time.frameCount;
        private WorldSession Session=>AppRoot.Instance!=null?AppRoot.Instance.World:null;
        private string Starter=>AppRoot.Instance!=null?AppRoot.Instance.Profile.StarterId:string.Empty;
        private bool CanOpen=>!IsOpen&&Session!=null&&!Session.HasPendingBattle&&(_worldMap!=null?!_worldMap.IsLoading&&!_worldMap.IsTravelling&&!_worldMap.IsModalOpen:_home!=null&&_home.CanOpenPresentationSettings);
        private void OnEnable()
        {
            foreach(var button in _journalButtons)if(button!=null)button.onClick.AddListener(OpenJournal);
            if(_home==null)foreach(var button in _restButtons)if(button!=null)button.onClick.AddListener(OpenRest);
        }
        private void Start()
        {
            _catalog=RealmAdventureCatalog.Load();_commerce=CommerceCatalog.Load();
            if(_home!=null&&Session!=null&&!Session.HasPendingBattle&&_catalog!=null&&_commerce!=null)
            {
                var session=Session;var previous=session.Progress;
                bool initialized=session.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters,_maps);
                string error=session.LastError;
                // Home may have bound before the historical Guardian rewards were committed.
                if(!ReferenceEquals(previous,session.Progress))_home.RefreshParty();
                if(!initialized)_home.ReportRecoveryError(error);
            }
        }
        private bool ResourcesReady()
        {if(_catalog==null)_catalog=RealmAdventureCatalog.Load();if(_commerce==null)_commerce=CommerceCatalog.Load();return _catalog!=null&&_commerce!=null;}
        public void OpenJournal()
        {
            if(!CanOpen||!ResourcesReady())return;
            if(_journal==null)throw new InvalidOperationException("Adventure journal has not been authored.");
            _journal.Open(Session,_catalog,_commerce,Starter,_monsters,LaunchChallenge,Changed,Closed,_home!=null,GoHomeForEpilogue,OpenEpilogue,_worldMap?.CurrentMap,GuideToNode,ShowWorlds);
            Opened();
        }
        private void GuideToNode(string id){_closedFrame=-1;_worldMap?.CommerceNavigationReady();_worldMap?.GuideTo(id);}
        private void ShowWorlds(){_closedFrame=-1;_worldMap?.CommerceNavigationReady();_worldMap?.ShowWorldMap();}
        public bool OpenActivity(AdventureActivity activity)
        {
            if(activity==null||!CanOpen||!ResourcesReady())return false;
            if(Session.ScenariosEnabled&&(activity.Id==null||!activity.Id.StartsWith("scenario:",StringComparison.Ordinal)))return false;
            if(_activity==null)return false;
            _activityMusicSession=Session;
            _activity.Open(_activityMusicSession,_catalog,activity,Starter,_monsters,Changed,Closed,OpenRest);Opened();return true;
        }
        public void OpenRest()
        {
            if(_home!=null||!CanOpen||!ResourcesReady())return;
            if(_rest==null)throw new InvalidOperationException("Camp has not been authored.");
            _rest.Open("Camp Rest",CommerceUiTheme.Load(),Closed);
            _restAll.onClick.RemoveListener(RestAll);_restAll.onClick.AddListener(RestAll);
            for(int i=0;i<_resupplyButtons.Length;i++)
            {
                var item=_resupplyItems[i];var button=_resupplyButtons[i];button.onClick.RemoveAllListeners();button.onClick.AddListener(()=>Resupply(item));
                foreach(var label in button.GetComponentsInChildren<Text>())if(label.name=="Resupply Current Stock")label.text="Owned: "+Session.Progress.GetItemCount(item.Id);
            }
            _restScroll.StopMovement();_restScroll.verticalNormalizedPosition=1;
            _restStatus.text="Choose Rest, or a Prism to resupply up to the shared emergency limit.";_rest.Ready();Opened();
        }
#if UNITY_EDITOR
        public void Author(CommerceUiTheme theme,CommerceCatalog catalog)
        {
            if(_journal==null)
            {
                var rect=CommerceUi.Rect("Adventure Journal",transform);_journal=rect.gameObject.AddComponent<AdventureJournalView>();_journal.Author(theme);
            }
            if(_rest!=null||_home!=null)return;
            var root=CommerceUi.Rect("Camp Rest and Prism Resupply",transform);_rest=root.gameObject.AddComponent<RealmPanel>();_rest.Author(theme);var body=_rest.Body;
            CommerceUi.Text("Rest Guidance",body,"Rest restores every bonded companion's HP and learned move uses for free. Choose one Prism for the shared emergency supply.",theme,.02f,.79f,.98f,.98f,30);
            _restAll=CommerceUi.Button("Rest All Companions",body,"Rest all companions",theme,.035f,.68f,.965f,.79f,null,true,33);
            _restScroll=CommerceUi.Scroll("Free Prism Resupply",body,.02f,.16f,.98f,.66f,out var items);
            var buttons=new System.Collections.Generic.List<Button>();var definitions=new System.Collections.Generic.List<ItemDefinition>();
            foreach(var element in Elements.All)
            {
                var item=catalog.PrismFor(element);if(item==null)continue;
                var button=CommerceUi.Button("Resupply_"+item.Id,items,"",theme,0,0,1,1,null,false);
                CommerceUi.GridCell((RectTransform)button.transform,buttons.Count,2,480,172,16);
                CommerceUi.Art("Resupply Prism Artwork",button.transform,item.Icon,.02f,.10f,.33f,.95f);
                CommerceUi.Text("Resupply Prism Name",button.transform,item.DisplayName,theme,.34f,.46f,.98f,.96f,28,true);
                CommerceUi.Text("Resupply Current Stock",button.transform,"Owned: 0",theme,.34f,.05f,.98f,.46f,27);
                buttons.Add(button);definitions.Add(item);
            }
            items.sizeDelta=new Vector2(0,Mathf.CeilToInt(buttons.Count/2f)*188-16);_resupplyButtons=buttons.ToArray();_resupplyItems=definitions.ToArray();
            _restStatus=CommerceUi.Text("Rest and Resupply Status",body,"",theme,.02f,.005f,.98f,.15f,27);
        }
#endif
        private void RestAll()
        {
            if(_lastCommandFrame==Time.frameCount)return;_lastCommandFrame=Time.frameCount;
            bool saved=Session.TryRecoverCompanions(Starter,_monsters);_restStatus.text=saved?"HP and all learned skill uses restored. Your companions are ready.":Session.LastError;if(saved){AevarethUiRuntime.PlayCue("sfx_rest_camp");Changed();}
        }
        private void Resupply(ItemDefinition item)
        {
            if(_lastCommandFrame==Time.frameCount)return;_lastCommandFrame=Time.frameCount;
            int ownedBefore=Session.Progress.GetItemCount(item.Id);
            bool saved=Session.TryResupplyPrisms(_commerce,item.Id,Guid.NewGuid().ToString("N"));
            _restStatus.text=saved?item.DisplayName+" · "+Session.Progress.GetItemCount(item.Id)+" owned. Emergency supply saved.":Session.LastError;
            if(saved)
            {
                foreach(var button in _rest.Body.GetComponentsInChildren<Button>())if(button.name=="Resupply_"+item.Id)foreach(var label in button.GetComponentsInChildren<Text>())if(label.name=="Resupply Current Stock")label.text="Owned: "+Session.Progress.GetItemCount(item.Id);
                if(Session.Progress.GetItemCount(item.Id)>ownedBefore)AevarethUiRuntime.PlayCue("sfx_inventory_pickup");Changed();
            }
        }
        private void LaunchChallenge(RealmChallenge challenge)
        {
            if(Session!=null&&Session.ScenariosEnabled){_journal?.ShowCommandError("Use this quest's encounter in its world.");return;}
            if(Session==null||Session.HasPendingBattle){_journal?.ShowCommandError("Resume your saved battle before starting a challenge.");return;}
            if(!Session.TryBeginAdventureChallenge(_catalog,challenge.Id,_maps,_monsters,Starter)){_journal?.ShowCommandError(Session.LastError);return;}
            _journal.Close();_closedFrame=-1;
            if(_worldMap!=null)_worldMap.BeginAdventureBattle();
            else GildedLoadingScreen.LoadSceneAsync("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity",LoadSceneMode.Single);
        }
        private void OpenEpilogue()
        {
            if(_home==null||!ResourcesReady()||Session!=null&&Session.ScenariosEnabled)return;_closedFrame=-1;
            foreach(var activity in _catalog.Activities)if(activity!=null&&activity.Kind==AdventureKind.Epilogue){OpenActivity(activity);return;}
            _home.ReportRecoveryError("The Home epilogue is unavailable. Your progress is preserved.");
        }
        private void GoHomeForEpilogue()
        {_closedFrame=-1;_worldMap?.CommerceNavigationReady();_worldMap?.GoHomeFromGildedUi();}
        private void Opened(){_worldMap?.RealmModalChanged(true);_home?.RefreshPresentationModalState();}
        private void Closed(){_closedFrame=Time.frameCount;_restoreFrame=Time.frameCount+1;_worldMap?.RealmModalChanged(false);_home?.RefreshPresentationModalState();}
        private void Changed(){_home?.RefreshParty();_worldMap?.RefreshAdventurePresentation();}
        private void LateUpdate()
        {
            if (_restoreFrame >= 0 && Time.frameCount >= _restoreFrame)
            {
                _restoreFrame = -1;
                _home?.RefreshPresentationModalState();
                // The final conversation can earn an Atlas reveal while the dialogue still owns input.
                _worldMap?.RefreshAdventurePresentation();
            }
            bool allowed=CanOpen;
            foreach(var b in _journalButtons)if(b!=null)b.interactable=allowed;
            if(_home==null)foreach(var b in _restButtons)if(b!=null)b.interactable=allowed;
            if(_home!=null&&_navigationAnchor!=null&&_journalButtons.Length>0)
            {
                var journal=_journalButtons[0];var n=_navigationAnchor.navigation;n.mode=Navigation.Mode.Explicit;n.selectOnLeft=n.selectOnRight=journal;_navigationAnchor.navigation=n;
                journal.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnDown=_navigationAnchor,selectOnLeft=_navigationAnchor,selectOnRight=_navigationAnchor};
            }
        }
        private void OnDisable()
        {
            foreach(var b in _journalButtons)if(b!=null)b.onClick.RemoveListener(OpenJournal);
            foreach(var b in _restButtons)if(b!=null)b.onClick.RemoveListener(OpenRest);
            _activity?.Close();_journal?.Close();_rest?.Close();
        }
    }
}
