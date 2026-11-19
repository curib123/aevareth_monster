using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class HomeHubScreen
    {
        [SerializeField] private Button _sleepButton;
        [SerializeField] private Text _sleepAction;

        private void BindSleepControl()
        {
            if (_sleepButton == null) return;
            _sleepButton.onClick.RemoveListener(ToggleSleep);
            _sleepButton.onClick.AddListener(ToggleSleep);
        }

        private void UnbindSleepControl()
        {
            if (_sleepButton != null) _sleepButton.onClick.RemoveListener(ToggleSleep);
        }

        private void RefreshSleepControl()
        {
            if (_sleepButton == null) return;
            bool available = _world != null && _active != null && !_world.IsMonsterInBattle(_active.Id);
            bool recoveringFromFaint = available && _world.IsMonsterRecoveringFromFaint(_active);
            bool injured = available && _world.Progress.GetMonsterHp(_active) < _world.Progress.GetMonsterStats(_active).MaxHp;
            _sleepButton.interactable = _allowed && injured && !recoveringFromFaint;
            if (_sleepAction != null)
                _sleepAction.text = recoveringFromFaint ? "Recovering" : available && _world.IsMonsterSleeping(_active) ? "Wake" : "Sleep";
        }

        private void ToggleSleep()
        {
            if (_sleepButton == null || !_sleepButton.interactable || _world == null || _active == null) return;
            if (!_world.TrySetMonsterSleeping(_active, !_heroSleeping))
            {
                _home?.ReportRecoveryError(_world.LastError);
                return;
            }
            if (Application.isPlaying && _home != null) _home.RefreshParty();
            else RefreshParty(_world, _active);
        }
    }
}
