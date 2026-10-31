using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public readonly struct PlatformerRewardAmounts
    {
        public readonly int Coins, VitalDraughts, GreaterVitalDraughts;
        public PlatformerRewardAmounts(int coins, int vitalDraughts, int greaterVitalDraughts)
        { Coins = coins; VitalDraughts = vitalDraughts; GreaterVitalDraughts = greaterVitalDraughts; }
    }

    /// <summary>Binds saved treasure rewards to the authored course overlay.</summary>
    public sealed class PlatformerRewardPanel : MonoBehaviour
    {
        [Serializable] private sealed class RewardSlot
        {
            public GameObject Root;
            public Text Amount;
            public void Bind(int amount, string prefix)
            {
                if (Root != null) Root.SetActive(amount > 0);
                if (Amount != null) Amount.text = prefix + amount;
            }
        }

        [SerializeField] private Text _title, _rewards;
        [SerializeField] private Button _continue;
        [SerializeField] private Animator _cardAnimator;
        [SerializeField] private RewardSlot _coins, _vitalDraught, _greaterVitalDraught;
        public bool IsOpen => gameObject.activeInHierarchy;

        private void OnEnable() { if (_continue != null) _continue.onClick.AddListener(Close); }
        private void OnDisable() { if (_continue != null) _continue.onClick.RemoveListener(Close); }

        public void Show(string title, string rewards)
        {
            Show(title, rewards, default);
        }

        public void Show(string title, string rewards, PlatformerRewardAmounts amounts)
        {
            if (_title != null) _title.text = title;
            if (_rewards != null) _rewards.text = rewards;
            bool hasSlots = _coins?.Root != null && _vitalDraught?.Root != null && _greaterVitalDraught?.Root != null;
            bool hasRewards = amounts.Coins > 0 || amounts.VitalDraughts > 0 || amounts.GreaterVitalDraughts > 0;
            _coins?.Bind(amounts.Coins, "+");
            _vitalDraught?.Bind(amounts.VitalDraughts, "×");
            _greaterVitalDraught?.Bind(amounts.GreaterVitalDraughts, "×");
            if (_rewards != null) _rewards.gameObject.SetActive(!hasSlots || !hasRewards);
            gameObject.SetActive(true);
            if (_cardAnimator != null) _cardAnimator.Play("RewardAppear", 0, 0f);
        }

        public void Close() => gameObject.SetActive(false);
    }
}
