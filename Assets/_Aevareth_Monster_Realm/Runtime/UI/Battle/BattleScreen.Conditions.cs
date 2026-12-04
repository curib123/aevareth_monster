using System;
using Aevareth.Adventure;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        /// <summary>Formats the saved condition and its remaining round countdown for the authored battle HUD.</summary>
        public static string FormatConditionLabel(ElementalCondition condition, int rounds, int hits = 0)
        {
            if (condition == ElementalCondition.None || rounds <= 0 || !Enum.IsDefined(typeof(ElementalCondition), condition))
                return string.Empty;
            if (hits > 0) return condition.ToString().ToUpperInvariant() + " · " + hits + (hits == 1 ? " HIT LEFT" : " HITS LEFT");
            return condition.ToString().ToUpperInvariant() + " · " + rounds +
                (rounds == 1 ? " ROUND LEFT" : " ROUNDS LEFT");
        }

        private void RefreshConditionHud(bool playerPhase)
        {
            // Single-contact turns are committed together. The player's reveal uses
            // the combat snapshot that precedes the enemy's response.
            if (playerPhase && _battle != null)
            {
                var player = _battle.StatusAfterPlayerAction(false);
                var enemy = _battle.StatusAfterPlayerAction(true);
                SetCondition(_playerCondition, _battle.PlayerHpAfterPlayerAction > 0 ? player.Condition : ElementalCondition.None,
                    player.ConditionTurns, player.ConditionHits);
                SetCondition(_enemyCondition, _battle.EnemyHpAfterPlayerAction > 0 ? enemy.Condition : ElementalCondition.None,
                    enemy.ConditionTurns, enemy.ConditionHits);
                return;
            }
            bool visible = _battle != null && !_battle.IsOver;
            SetCondition(_playerCondition, visible ? _battle.PlayerCondition : ElementalCondition.None,
                visible ? _battle.PlayerConditionTurns : 0, visible ? _battle.PlayerConditionHits : 0);
            SetCondition(_enemyCondition, visible ? _battle.EnemyCondition : ElementalCondition.None,
                visible ? _battle.EnemyConditionTurns : 0, visible ? _battle.EnemyConditionHits : 0);
        }

        private static void SetCondition(Text target, ElementalCondition condition, int rounds, int hits = 0)
        {
            if (target == null) return;
            string label = FormatConditionLabel(condition, rounds, hits);
            target.text = label;
            target.gameObject.SetActive(label.Length > 0);
        }
    }
}
