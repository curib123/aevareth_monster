using System;
using Aevareth.Adventure;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        /// <summary>Formats the saved condition and its remaining round countdown for the authored battle HUD.</summary>
        public static string FormatConditionLabel(ElementalCondition condition, int rounds)
        {
            if (condition == ElementalCondition.None || rounds <= 0 || !Enum.IsDefined(typeof(ElementalCondition), condition))
                return string.Empty;
            return condition.ToString().ToUpperInvariant() + " · " + rounds +
                (rounds == 1 ? " ROUND LEFT" : " ROUNDS LEFT");
        }

        private void RefreshConditionHud()
        {
            bool visible = _battle != null && !_battle.IsOver;
            SetCondition(_playerCondition, visible ? _battle.PlayerCondition : ElementalCondition.None,
                visible ? _battle.PlayerConditionTurns : 0);
            SetCondition(_enemyCondition, visible ? _battle.EnemyCondition : ElementalCondition.None,
                visible ? _battle.EnemyConditionTurns : 0);
        }

        private static void SetCondition(Text target, ElementalCondition condition, int rounds)
        {
            if (target == null) return;
            string label = FormatConditionLabel(condition, rounds);
            target.text = label;
            target.gameObject.SetActive(label.Length > 0);
        }
    }
}
