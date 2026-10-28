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
        private AdventureActivityView _activity;
        private AdventureJournalView _journal;
        private RealmPanel _rest;
        private WorldSession _activityMusicSession;
        public bool MusicEpiloguePresented => _activity != null && _activity.IsOpen && _catalog?.FindActivity(_activity.ActivityId)?.Kind == AdventureKind.Epilogue && _activityMusicSession != null && _activityMusicSession.IsAdventureComplete(_activity.ActivityId);
        private Text _restStatus;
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
                if(!Session.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters))_home.ReportRecoveryError(Session.LastError);
        }
        private bool ResourcesReady()
        {if(_catalog==null)_catalog=RealmAdventureCatalog.Load();if(_commerce==null)_commerce=CommerceCatalog.Load();return _catalog!=null&&_commerce!=null;}
        public void OpenJournal()
        {
            if(!CanOpen||!ResourcesReady())return;
            if(_journal==null)_journal=new GameObject("Adventure Journal",typeof(RectTransform)).AddComponent<AdventureJournalView>();
            _journal.transform.SetParent(transform,false);PortraitResponsiveLayout.Stretch((RectTransform)_journal.transform);
            _journal.Open(Session,_catalog,_commerce,Starter,_monsters,LaunchChallenge,Changed,Closed,_home!=null,GoHomeForEpilogue,OpenEpilogue,_worldMap?.CurrentMap,GuideToNode,ShowWorlds);
            Opened();
        }
        private void GuideToNode(string id){_closedFrame=-1;_worldMap?.CommerceNavigationReady();_worldMap?.GuideTo(id);}
        private void ShowWorlds(){_closedFrame=-1;_worldMap?.CommerceNavigationReady();_worldMap?.ShowWorldMap();}
        public bool OpenActivity(AdventureActivity activity)
        {
            if(activity==null||!CanOpen||!ResourcesReady())return false;
            if(_activity==null)_activity=new GameObject("Adventure Activity",typeof(RectTransform)).AddComponent<AdventureActivityView>();
            _activity.transform.SetParent(transform,false);PortraitResponsiveLayout.Stretch((RectTransform)_activity.transform);
            _activityMusicSession=Session;
            _activity.Open(_activityMusicSession,_catalog,activity,Starter,_monsters,Changed,Closed,OpenRest);Opened();return true;
        }
        public void OpenRest()
        {
            if(_home!=null||!CanOpen||!ResourcesReady())return;
            if(_rest==null)_rest=new GameObject("Camp Rest and Prism Resupply",typeof(RectTransform)).AddComponent<RealmPanel>();_rest.transform.SetParent(transform,false);PortraitResponsiveLayout.Stretch((RectTransform)_rest.transform);
            var theme=CommerceUiTheme.Load();_rest.Open("Camp Rest",theme,Closed);var body=_rest.Body;
            CommerceUi.Text("Rest Guidance",body,"Rest restores every bonded companion's HP and learned move uses for free. Rest also trains earlier companions for your unlocked realms. Choose one Prism for the shared emergency supply. No coins or waiting.",theme,.02f,.79f,.98f,.98f,30);
            CommerceUi.Button("Rest All Companions",body,"Rest all companions",theme,.035f,.68f,.965f,.79f,RestAll,true,33);
            var scroll=CommerceUi.Scroll("Free Prism Resupply",body,.02f,.16f,.98f,.66f,out var items);int index=0;
            foreach(var element in Elements.All)
            {
                var item=_commerce.PrismFor(element);if(item==null)continue;var selected=item;
                var button=CommerceUi.Button("Resupply_"+item.Id,items,"",theme,0,0,1,1,()=>Resupply(selected),false);
                CommerceUi.GridCell((RectTransform)button.transform,index++,2,480,172,16);
                PrismIconGraphic.Create(button.transform,item,.02f,.10f,.33f,.95f);
                CommerceUi.Text("Resupply Prism Name",button.transform,item.DisplayName,theme,.34f,.46f,.98f,.96f,28,true);
                CommerceUi.Text("Resupply Current Stock",button.transform,"Owned: "+Session.Progress.GetItemCount(item.Id),theme,.34f,.05f,.98f,.46f,27);
            }
            items.sizeDelta=new Vector2(0,Mathf.CeilToInt(index/2f)*188-16);
            _restStatus=CommerceUi.Text("Rest and Resupply Status",body,"Choose Rest, or a Prism to resupply up to the shared emergency limit.",theme,.02f,.005f,.98f,.15f,27);_rest.Ready();Opened();
        }
        private void RestAll()
        {
            if(_lastCommandFrame==Time.frameCount)return;_lastCommandFrame=Time.frameCount;
            bool saved=Session.TryRecoverCompanions(Starter,_monsters);_restStatus.text=saved?"HP and all learned skill uses restored. Any earned training is saved. Your companions are ready.":Session.LastError;if(saved){AevarethUiRuntime.PlayCue("sfx_rest_camp");Changed();}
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
            if(Session==null||Session.HasPendingBattle){_journal?.ShowCommandError("Resume your saved battle before starting a challenge.");return;}
            if(!Session.TryBeginAdventureChallenge(_catalog,challenge.Id,_maps,_monsters,Starter)){_journal?.ShowCommandError(Session.LastError);return;}
            _journal.Close();_closedFrame=-1;
            if(_worldMap!=null)_worldMap.BeginAdventureBattle();
            else GildedLoadingScreen.LoadSceneAsync("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity",LoadSceneMode.Single);
        }
        private void OpenEpilogue()
        {
            if(_home==null||!ResourcesReady())return;_closedFrame=-1;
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
            if(_restoreFrame>=0&&Time.frameCount>=_restoreFrame){_restoreFrame=-1;_home?.RefreshPresentationModalState();}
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
