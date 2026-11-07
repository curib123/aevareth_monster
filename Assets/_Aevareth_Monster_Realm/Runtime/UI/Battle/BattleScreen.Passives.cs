using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [SerializeField] private SkillPassivePresentation _playerPassive, _enemyPassive;
        private void RefreshPassiveIndicators()
        {
            if (_battle == null || _battle.IsOver)
            { if (_playerPassive != null) _playerPassive.Clear(); if (_enemyPassive != null) _enemyPassive.Clear(); return; }
            if (_playerPassive != null) _playerPassive.Bind(_battle.PlayerMonster,_battle.PlayerHp,_battle.PlayerMaxHp,_playerArt,_stageLayout,_battle.ActivePlayerIndex);
            if (_enemyPassive != null) _enemyPassive.Bind(_battle.EnemyMonster,_battle.EnemyHp,_battle.EnemyMaxHp,_enemyArt,_stageLayout,_battle.ActiveEnemyIndex);
        }
    }
}
