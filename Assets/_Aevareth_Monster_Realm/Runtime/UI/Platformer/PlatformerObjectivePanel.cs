using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shows the current world's name and the existing journey objective.</summary>
    public sealed class PlatformerObjectivePanel : MonoBehaviour
    {
        [SerializeField] private Text _worldName;
        [SerializeField] private Text _objective;
        private WorldMapScreen _owner;

        public void Bind(WorldMapScreen owner)
        {
            _owner = owner;
            Refresh();
        }

        public void Refresh()
        {
            if (_worldName != null) _worldName.text = _owner != null && _owner.CurrentMap != null
                ? _owner.CurrentMap.DisplayName : string.Empty;
            if (_objective != null) _objective.text = ActionText(_owner != null ? _owner.PlatformerObjective : null);
        }

        private static string ActionText(string objective)
        {
            if (string.IsNullOrWhiteSpace(objective)) return string.Empty;
            int divider = objective.IndexOf(" — ", StringComparison.Ordinal);
            if (divider < 0) divider = objective.IndexOf(" · ", StringComparison.Ordinal);
            string action = (divider >= 0 ? objective.Substring(divider + 3) : objective).Trim();
            const string journalClue = ". Follow its clue in the Journey Journal.";
            if (action.EndsWith(journalClue, StringComparison.Ordinal))
                action = action.Substring(0, action.Length - journalClue.Length) + " · check the Journal.";
            return action;
        }
    }
}
