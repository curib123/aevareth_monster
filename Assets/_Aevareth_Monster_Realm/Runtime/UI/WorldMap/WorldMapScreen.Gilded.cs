using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        [SerializeField] private MonsterCodexView _gildedCodex;
        [SerializeField] private GildedSettingsView _gildedSettings;
        private int _gildedReturnFrame = -1;
        [SerializeField] private CommerceHost _commerceHost;
        public bool CanOpenCommerce => (_storyDialogue == null || !_storyDialogue.CoversInput) && !(TryGetComponent<RealmAdventureHost>(out var realm)&&realm.CoversInput) && !_isLoading && !IsTravelling && !IsFirstJourneyBlocking && !IsWorldUnlockOpen && (_modalRoot == null || !_modalRoot.activeSelf) && (_collectionView == null || !_collectionView.IsOpen || (_collectionView.TrainingView != null && _collectionView.TrainingView.IsOpen));
        public void CommerceNavigationReady() { _gildedReturnFrame = -1; }
        public void CommerceOpened() { CancelFocus(); SetTravelControls(false); }
        public void CommerceClosed() { _gildedReturnFrame = Time.frameCount; SetTravelControls(true); if (IsFieldOpen) _fieldView?.RestoreFocus(); else _worldSelection?.RestoreFocus(); }
        private bool IsGildedModalOpen => (_commerceHost != null && _commerceHost.CoversInput) || (_gildedCodex != null && _gildedCodex.IsOpen) ||
            (_gildedSettings != null && _gildedSettings.IsOpen) || (_collectionView!=null&&_collectionView.TrainingView!=null&&_collectionView.TrainingView.IsOpen) || _gildedReturnFrame == Time.frameCount;
        public void OpenCodex()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _session == null || _gildedCodex == null) return;
            Vector2 offset = _worldSelection.Scroll.content.anchoredPosition;
            var inspected = _worldSelection.InspectedMap;
            bool fromField=IsFieldOpen;
            SetTravelControls(false);
            _gildedCodex.Open(_session, AppRoot.Instance != null ? AppRoot.Instance.Profile.StarterId : string.Empty, () =>
            {
                if (!isActiveAndEnabled) return;
                _gildedReturnFrame = Time.frameCount; SetTravelControls(true);
                if(fromField&&_fieldView!=null&&_fieldView.IsOpen)_fieldView.RestoreFocus();
                else{_worldSelection.Inspect(inspected); _worldSelection.RestoreFocus(inspected); _worldSelection.RestoreCamera(offset);}
            },OpenMonsterTraining);
        }
        private void OpenMonsterTraining(string monsterId)
        {
            if(_isLoading||IsTravelling||_session==null||_collectionView?.TrainingView==null)return;
            SetTravelControls(false);
            _collectionView.TrainingView.Open(_session,AppRoot.Instance.Profile.StarterId,_monsterCatalog,monsterId,RefreshPresentation,()=>
            {_gildedReturnFrame=Time.frameCount;SetTravelControls(true);if(IsFieldOpen)_fieldView.RestoreFocus();else _worldSelection?.RestoreFocus();});
        }
        public void OpenGildedSettings()
        {
            if (_commerceHost != null) { _commerceHost.OpenSettings(); return; }
            if (_gildedCodex != null && _gildedCodex.IsOpen) { _gildedCodex.Close(); _gildedReturnFrame = -1; }
            if (_isLoading || IsTravelling || IsModalOpen || _gildedSettings == null) return;
            SetTravelControls(false); _gildedSettings.Open();
        }
        public void GoHomeFromGildedUi()
        {
            if (_gildedCodex != null && _gildedCodex.IsOpen) { _gildedCodex.Close(); _gildedReturnFrame = -1; }
            GoHome();
        }
        public void GildedSettingsClosed()
        {
            if (!isActiveAndEnabled) return;
            _gildedReturnFrame = Time.frameCount; SetTravelControls(true);
            if(IsFieldOpen&&_fieldView!=null)_fieldView.RestoreFocus();else _worldSelection?.RestoreFocus();
        }
    }
}
