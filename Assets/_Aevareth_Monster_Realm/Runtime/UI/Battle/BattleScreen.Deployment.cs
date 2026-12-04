using System.Collections;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [SerializeField] private BattlePrismDeployment _playerDeployment, _enemyDeployment;

        private IEnumerator PresentInitialDeployment()
        {
            _busy = true;
            SetControls(false);
            _playerDeployment?.HideMonster();
            if (_encounter.IsTrainer) _enemyDeployment?.HideMonster();
            while (GildedLoadingScreen.IsVisible) yield return null;
            if (_encounter.IsTrainer && _enemyDeployment != null)
                yield return _enemyDeployment.Play(_battle.EnemyElement, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            if (_playerDeployment != null)
                yield return _playerDeployment.Play(_battle.PlayerElement, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            _busy = false;
            Refresh();
            FocusActions();
        }

        private IEnumerator PresentPlayerSwitch(bool forced)
        {
            if (_battle.HasPendingHitPlayback) PublishCinematicHit(false, 0);
            _statusPresentation?.ClearPlayerBuffForSwitch();
            RefreshFighterPresentation();
            SetControls(false);
            if (_playerDeployment != null)
                yield return _playerDeployment.Play(_battle.PlayerElement, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            _statusPresentation?.PresentPlayerBuffAfterDeployment(_battle, playerPhase: !forced);
            UpdateStatusLabel(_playerStatus, false);
            RefreshHealthEffectIcons();
            if (!forced) yield return PresentResolvedAction(BattleAction.Switch);
            else
            {
                _busy = false; Refresh(); SetText(_message, _battle.LastMessage); FocusActions();
            }
        }
    }
}
