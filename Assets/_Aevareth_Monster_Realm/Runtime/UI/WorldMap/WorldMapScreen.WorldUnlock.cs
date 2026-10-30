using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        [SerializeField] private WorldUnlockReveal _worldUnlock;
        private MapDefinition _unlockTarget, _unlockInspected;
        private bool _unlockReturnField, _unlockReturnPlatformer;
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
            _unlockReturnField = IsFieldOpen;
            _unlockReturnPlatformer = _platformerView != null;
            _unlockInspected = _worldSelection.InspectedMap;
            _unlockFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _unlockCamera = _unlockReturnField && _fieldView.Scroll != null ? _fieldView.Scroll.content.anchoredPosition :
                _worldSelection.Scroll.content.anchoredPosition;
            // Leave the exploration view alive underneath. Reopening it would reset its camera.
            _worldSelection.Open(this, _session, _currentMap, target, CharacterSprite());
            _worldSelection.SetCinematic(true);
            _worldSelection.FocusRealm(target);
            _worldSelection.SetInteraction(false);
            _worldUnlock.Begin(target, _worldSelection.GetNode(target), ReturnFromWorldUnlock);
        }

        private void ReturnFromWorldUnlock(bool acknowledged)
        {
            MapDefinition target = _unlockTarget;
            if (target == null) return;
            _unlockTarget = null;
            // The shared UI cancel action remains performed for this whole frame. Keep the field
            // modal-gated until the next frame so one Escape cannot also close exploration.
            _unlockReturnFrame = Time.frameCount;
            _worldSelection.SetCinematic(false);
            bool saved = !acknowledged || _session.TryAcknowledgeWorldUnlock(target);
            if (_unlockReturnField || _unlockReturnPlatformer)
            {
                _worldSelection.Close();
                // No OpenExploration or scene load: the exact live field state remains in place.
                if (_unlockReturnField) _fieldView.RestoreFocus();
                if (_unlockReturnField && _fieldView.Scroll != null)
                {
                    _fieldView.Scroll.StopMovement();
                    _fieldView.Scroll.content.anchoredPosition = _unlockCamera;
                }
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
