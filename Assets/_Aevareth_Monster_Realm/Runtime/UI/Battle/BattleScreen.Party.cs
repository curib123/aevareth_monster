using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [SerializeField] private Button _switchButton;
        [SerializeField] private BattlePartyView _partyView;
        private bool _partyMenuOpen;

        private void BindPartyControls(bool bind)
        {
            if (_switchButton == null) return;
            if (bind) _switchButton.onClick.AddListener(OpenPartySwitch);
            else _switchButton.onClick.RemoveListener(OpenPartySwitch);
        }

        private void OpenPartySwitch()
        {
            if (_battle == null || _partyView == null || _busy || _loading || _battle.IsOver) return;
            bool required = _battle.NeedsPlayerReplacement;
            if (!required && !CanAct()) return;
            _partyMenuOpen = true;
            SetControls(false);
            _partyView.Open(_battle, required ? "Choose your next companion" : "Switch companion", required,
                index => _battle.CanSwitchPlayer(index), ChoosePartySwitch, ClosePartyMenu);
        }

        private void ChoosePartySwitch(int index)
        {
            _partyMenuOpen = false;
            if (_world == null || _battle == null) return;
            bool forced = _battle.NeedsPlayerReplacement;
            int turn = _battle.TurnNumber;
            _busy = true;
            if (!_world.TrySwitchBattleMonster(_battle, index, Guid.NewGuid().ToString("N"), turn))
            {
                _busy = false;
                Refresh();
                SetText(_message, _world.LastError);
                if (_battle.NeedsPlayerReplacement) OpenPartySwitch();
                return;
            }
            RefreshFighterPresentation();
            if (forced)
            {
                _busy = false; Refresh(); SetText(_message, _battle.LastMessage); FocusActions();
            }
            else StartCoroutine(PresentResolvedAction(BattleAction.Switch));
        }

        private void ClosePartyMenu()
        {
            _partyMenuOpen = false;
            Refresh();
            FocusActions();
        }

        public void ChooseItemTarget(ItemDefinition item)
        {
            if (!CanAct() || item == null || _partyView == null) return;
            _partyMenuOpen = true;
            SetControls(false);
            _partyView.Open(_battle, "Choose a companion", false,
                index => string.IsNullOrEmpty(_world.BattleItemUseError(_battle, item, index)),
                index => { _partyMenuOpen = false; TryUseItem(item, index); }, ClosePartyMenu);
        }

        private void RefreshFighterPresentation()
        {
            if (_battle == null) return;
            var player = _battle.PlayerMonster;
            var enemy = _battle.EnemyMonster;
            if (player == null || enemy == null) return;
            bool playerChanged = _playerMonster != player || _presentedPlayerIndex != _battle.ActivePlayerIndex || _presentedPlayerLevel != _battle.PlayerLevel;
            bool enemyChanged = _presentedEnemy != enemy || _presentedEnemyIndex != _battle.ActiveEnemyIndex || _presentedEnemyLevel != _battle.EnemyLevel;
            if (!playerChanged && !enemyChanged) return;
            _playerMonster = player; _presentedEnemy = enemy;
            _presentedPlayerIndex = _battle.ActivePlayerIndex; _presentedPlayerLevel = _battle.PlayerLevel;
            _presentedEnemyIndex = _battle.ActiveEnemyIndex; _presentedEnemyLevel = _battle.EnemyLevel;
            SetArt(_playerArt, player.GetBackForLevel(_battle.PlayerLevel));
            SetArt(_enemyArt, enemy.GetFrontForLevel(_battle.EnemyLevel));
            SetMonsterElementIcon(_playerElementIcon, player);
            SetMonsterElementIcon(_enemyElementIcon, enemy);
            if (_stageLayout != null)
            {
                _stageLayout.Configure(_encounter?.Map, enemy, player, _battle.EnemyLevel, _battle.PlayerLevel);
                if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
                if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            }
            SetText(_playerName, player.DisplayName.ToUpperInvariant() + "  LV. " + _battle.PlayerLevel);
            SetText(_enemyName, enemy.DisplayName.ToUpperInvariant() + "  LV. " + _battle.EnemyLevel);
            if (_skillPanel != null) _skillPanel.Configure(_battle, ChooseSkill, Refresh);
        }
        private MonsterDefinition _presentedEnemy;
        private int _presentedPlayerIndex = -1, _presentedPlayerLevel = -1, _presentedEnemyIndex = -1, _presentedEnemyLevel = -1;
    }
}
