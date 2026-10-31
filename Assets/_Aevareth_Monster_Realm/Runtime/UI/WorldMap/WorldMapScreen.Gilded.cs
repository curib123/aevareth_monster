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
        public bool CanOpenCommerce => (_storyDialogue == null || !_storyDialogue.CoversInput) && !(TryGetComponent<RealmAdventureHost>(out var realm)&&realm.CoversInput) && !_isLoading && !IsTravelling && !IsFirstJourneyBlocking && !IsWorldUnlockOpen && (_modalRoot == null || !_modalRoot.activeSelf) && (_collectionView == null || !_collectionView.IsOpen || (_gildedCodex != null && _gildedCodex.IsOpen));
        public void CommerceNavigationReady() { _gildedReturnFrame = -1; }
        public void CommerceOpened() { SetTravelControls(false); }
        public void CommerceClosed() { _gildedReturnFrame = Time.frameCount; SetTravelControls(true); RestoreMapFocus(); }
        private bool IsGildedModalOpen => (_commerceHost != null && _commerceHost.CoversInput) || (_gildedCodex != null && _gildedCodex.IsOpen) ||
            (_gildedSettings != null && _gildedSettings.IsOpen) || _gildedReturnFrame == Time.frameCount;
        public void OpenCodex()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _session == null || _gildedCodex == null) return;
            bool fromPlatformer=IsPlatformerOpen;
            Vector2 offset = _worldSelection != null && _worldSelection.Scroll != null && _worldSelection.Scroll.content != null
                ? _worldSelection.Scroll.content.anchoredPosition : Vector2.zero;
            var inspected = _worldSelection != null ? _worldSelection.InspectedMap : null;
            SetTravelControls(false);
            _gildedCodex.Open(_session, AppRoot.Instance != null ? AppRoot.Instance.Profile.StarterId : string.Empty, () =>
            {
                if (!isActiveAndEnabled) return;
                _gildedReturnFrame = Time.frameCount; SetTravelControls(true);
                if(fromPlatformer&&IsPlatformerOpen)_platformerView.RestoreFocus();
                else if (_worldSelection != null) {_worldSelection.Inspect(inspected); _worldSelection.RestoreFocus(inspected); _worldSelection.RestoreCamera(offset);}
            },OpenMonsterTraining);
        }
        private void OpenMonsterTraining(string monsterId)
        {
            if(_isLoading||IsTravelling||_session==null||_gildedCodex==null)return;
            SetTravelControls(false);
            string starter=AppRoot.Instance!=null?AppRoot.Instance.Profile.StarterId:string.Empty;
            if(_gildedCodex.OpenDetail(_session,starter,monsterId,()=>
            {_gildedReturnFrame=Time.frameCount;SetTravelControls(true);RestoreMapFocus();}))
                _gildedCodex.SetTab(true);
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
            RestoreMapFocus();
        }
    }
}
