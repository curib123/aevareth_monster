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
            _unlockTarget = target;
            _unlockReturnPlatformer = IsPlatformerOpen;
            _unlockInspected = _worldSelection.InspectedMap;
            _unlockFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _unlockCamera = _worldSelection.Scroll.content.anchoredPosition;
            // Leave the exploration view alive underneath. Reopening it would reset its camera.
            _worldSelection.Open(this, _session, _currentMap, target, CharacterSprite());
            _worldSelection.SetCinematic(true);
            _worldSelection.FocusRealm(target);
            _worldSelection.SetInteraction(false);
            if (_unlockReturnPlatformer)
            {
                _unlockPreviousTimeScale = Time.timeScale;
                _unlockPausedTime = true;
                Time.timeScale = 0f;
            }
            try
            {
                _worldUnlock.Begin(target, _worldSelection.GetNode(target), ReturnFromWorldUnlock,
                    progress => _worldSelection.SetContinentUnlockProgress(target, progress),
                    _worldSelection.GetContinentArtwork(target));
            }
            catch
            {
                RestoreUnlockTime();
                _unlockTarget = null;
                _worldSelection.SetCinematic(false);
                if (_unlockReturnPlatformer) _worldSelection.Close();
                else _worldSelection.SetInteraction(true);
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
            _worldSelection.SetCinematic(false);
            bool saved = !acknowledged || _session.TryAcknowledgeWorldUnlock(target);
            if (_unlockReturnPlatformer)
            {
                _worldSelection.Close();
                _platformerView?.RestoreFocus();
            }
            else
            {
                _worldSelection.SetInteraction(true);
                _worldSelection.Inspect(_unlockInspected != null ? _unlockInspected : _currentMap);
                _worldSelection.RestoreFocus();
                _worldSelection.RestoreCamera(_unlockCamera);
            }
            if (EventSystem.current != null && _unlockFocus != null && _unlockFocus.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(_unlockFocus);
            _unlockFocus = null;
            if (!saved) ShowFeedback("Realm unlocked. The reveal could not be marked as seen and will be available again. " + _session.LastError);
        }
    }
}
