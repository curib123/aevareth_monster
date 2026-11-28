using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        [SerializeField] private WorldUnlockReveal _worldUnlock;
        private MapDefinition _unlockTarget, _unlockInspected;
        private bool _unlockReturnPlatformer;
        private bool _unlockPausedTime;
        private float _unlockPreviousTimeScale;
        private Vector2 _unlockCamera;
        private GameObject _unlockFocus;
        private int _unlockReturnFrame = -1;
        public bool IsWorldUnlockOpen => _worldUnlock != null && _worldUnlock.IsOpen;

        private void TryPresentPendingWorldUnlock()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _session == null || _worldUnlock == null ||
                _worldSelection == null || IsTravelling || IsModalOpen || _isLoading) return;
            MapDefinition target = _session.PendingWorldUnlock(_maps);
            if (target == null) return;
            if (TryPlayCampaignEnding(target)) return;
            _unlockTarget = target;
            _unlockReturnPlatformer = IsPlatformerOpen;
            _unlockFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (_unlockReturnPlatformer)
            {
                // Fade over the actual course. Its camera and atlas stay where the player left them.
                _unlockPreviousTimeScale = Time.timeScale;
                _unlockPausedTime = true;
                Time.timeScale = 0f;
            }
            else
            {
                _unlockInspected = _worldSelection.InspectedMap;
                _unlockCamera = _worldSelection.Scroll.content.anchoredPosition;
                _worldSelection.Open(this, _session, _currentMap, target, CharacterSprite());
                _worldSelection.SetCinematic(true);
                _worldSelection.FocusRealm(target);
                _worldSelection.SetInteraction(false);
            }
            try
            {
                var node = _unlockReturnPlatformer ? null : _worldSelection.GetNode(target);
                System.Action<float> revealAtlasContinent = _unlockReturnPlatformer ? null :
                    progress => _worldSelection.SetContinentUnlockProgress(target, progress);
                _worldUnlock.Begin(target, node, ReturnFromWorldUnlock, revealAtlasContinent, _worldSelection.GetContinentArtwork(target));
            }
            catch
            {
                RestoreUnlockTime();
                _unlockTarget = null;
                if (!_unlockReturnPlatformer) RestoreUnlockAtlas();
                throw;
            }
        }

        private void RestoreUnlockTime()
        {
            if (!_unlockPausedTime) return;
            Time.timeScale = _unlockPreviousTimeScale;
            _unlockPausedTime = false;
        }

        private void ReturnFromWorldUnlock(bool acknowledged)
        {
            MapDefinition target = _unlockTarget;
            if (target == null) return;
            _unlockTarget = null;
            RestoreUnlockTime();
            // The shared UI cancel action remains performed for this whole frame. Keep the field
            // modal-gated until the next frame so one Escape cannot also close exploration.
            _unlockReturnFrame = Time.frameCount;
            bool saved = !acknowledged || _session.TryAcknowledgeWorldUnlock(target);
            if (_unlockReturnPlatformer) _platformerView?.RestoreFocus();
            else RestoreUnlockAtlas();
            if (EventSystem.current != null && _unlockFocus != null && _unlockFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(_unlockFocus);
            _unlockFocus = null;
            if (!saved) ShowFeedback("Realm unlocked. The reveal could not be marked as seen and will be available again. " + _session.LastError);
        }

        private void RestoreUnlockAtlas()
        {
            _worldSelection.SetCinematic(false);
            _worldSelection.SetInteraction(true);
            _worldSelection.Inspect(_unlockInspected != null ? _unlockInspected : _currentMap);
            _worldSelection.RestoreFocus();
            _worldSelection.RestoreCamera(_unlockCamera);
        }
    }
}
