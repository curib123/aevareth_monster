using Aevareth.Core;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        private FirstJourneyFlow _firstJourney;
        public JourneyIntroductionView MusicIntroduction => _firstJourney != null ? _firstJourney.Introduction : null;
        public bool MusicTutorialVisible => _firstJourney != null && _firstJourney.IsTutorialVisible;
        public WorldSession MusicSession => _session;
        private bool IsFirstJourneyBlocking=>(_firstJourney!=null&&_firstJourney.IsBlocking)||
            (_session!=null&&AppRoot.Instance!=null&&AppRoot.Instance.SavedProfile.OnboardingStage>=JourneyOnboardingStage.Introduction&&AppRoot.Instance.SavedProfile.OnboardingStage<JourneyOnboardingStage.Complete);
        internal void PrepareFirstJourneyPresentation()
        {CancelFocus();HideLegacyMap();_worldSelection?.Close();if(_fieldView!=null)_fieldView.gameObject.SetActive(false);_hud?.SetExplorationActive(false);}
        internal bool TryInitializeFirstJourneyWorld()
        {
            if(_session==null||AppRoot.Instance==null)return false;
            var starter=AppRoot.Instance.SavedProfile.StarterId;
            _realmCatalog=RealmAdventureCatalog.Load();
            if(!_session.TryInitializeAdventure(_realmCatalog,CommerceCatalog.Load(),starter,_monsterCatalog))return false;
            if(!_session.TryUpdateRecovery(starter,_monsterCatalog)||!_session.InitializeCompanionSkills(starter,_monsterCatalog))return false;
            if(!_session.EnsurePlayableWorld(_maps))return false;
            _fieldView?.ConfigureSession(_session);return true;
        }
        internal bool TryOpenFirstJourneyField()
        {
            if(_session==null||_maps==null||_maps.Length==0||_fieldView==null)return false;
            if(string.IsNullOrEmpty(_session.Progress.CurrentMapId))
            {_session.SelectMap(_maps[0]);if(_session.Progress.CurrentMapId!=_maps[0].Id)return false;}
            for(int i=0;i<_maps.Length;i++)if(_maps[i]!=null&&_maps[i].Id==_session.Progress.CurrentMapId){_mapIndex=i;_currentMap=_maps[i];break;}
            if(_currentMap==null)return false;RefreshPresentation();OpenExploration();return IsFieldOpen;
        }
        internal string FirstJourneyStarterName
        {get{foreach(var monster in _monsterCatalog)if(monster!=null&&monster.Id==AppRoot.Instance.SavedProfile.StarterId)return monster.DisplayName;return "your first monster";}}
        internal Sprite FirstJourneyGuidePortrait
        {get{if(_maps!=null&&_maps.Length>0&&_maps[0]!=null)foreach(var node in _maps[0].Nodes)if(node!=null&&node.Id=="keeper")return node.Portrait;return null;}}
        internal void FinishFirstJourneyPresentation(){SetTravelControls(true);_fieldView?.RestoreFocus();}
    }
}
