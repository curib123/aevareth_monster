using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Authored confirmation for spending a Learn Skill Item in companion management.</summary>
    public sealed class SkillLearningConfirmation : MonoBehaviour
    {
        [SerializeField] private Text _title, _prompt, _cost;
        [SerializeField] private Button _confirm, _cancel;
        private Action _confirmed, _canceled;

        internal const string ItemName = "Skill Memory Tome";
        public bool IsOpen => gameObject.activeInHierarchy;

        internal static string UnlockRequirement(MonsterDefinition monster, BattleSkill skill, bool capitalized = false) =>
            (capitalized ? "Level " : "level ") + SkillLearning.UnlockLevel(monster, skill) + (skill.IsDivineSignature
            ? " \u00b7 Stage " + GameBalance.Current.DivineSignatureMinimumStage : string.Empty);

        public void Show(BattleSkill skill, BattleSkill previous, int slot, int items, Action confirmed, Action canceled)
        {
            _title.text = previous == null ? "Learn skill" : "Replace skill";
            _prompt.text = previous == null
                ? "Learn " + skill.DisplayName + " in slot " + (slot + 1) + "?"
                : "Replace " + previous.DisplayName + " with " + skill.DisplayName + " in slot " + (slot + 1) + "?\n" +
                    previous.DisplayName + " stays unlocked.";
            _cost.text = "1 " + ItemName + " required \u00b7 " + items + " owned";
            _confirm.interactable = items > 0;
            _confirmed = confirmed;
            _canceled = canceled;
            gameObject.SetActive(true);
            FocusCancel();
        }

        public void Confirm()
        {
            if (!IsOpen || !_confirm.interactable) return;
            Action confirmed = _confirmed;
            Dismiss();
            confirmed?.Invoke();
        }

        public void Cancel()
        {
            if (!IsOpen) return;
            Action canceled = _canceled;
            Dismiss();
            canceled?.Invoke();
        }

        public void Dismiss()
        {
            _confirmed = _canceled = null;
            gameObject.SetActive(false);
        }

        private void OnDisable() => _confirmed = _canceled = null;

        public void KeepFocus(GameObject selection)
        {
            if (selection != null && selection.activeInHierarchy && selection.transform.IsChildOf(transform)) return;
            FocusCancel();
        }

        private void FocusCancel() => CommerceUi.Focus(_cancel);
    }
}
