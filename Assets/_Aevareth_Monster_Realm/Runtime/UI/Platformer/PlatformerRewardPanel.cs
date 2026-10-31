using System;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public readonly struct PlatformerRewardItem
    {
        public readonly string ItemId;
        public readonly int Count;
        public PlatformerRewardItem(string itemId, int count) { ItemId = itemId; Count = count; }
    }

    public readonly struct PlatformerRewardAmounts
    {
        public readonly int Coins;
        public readonly PlatformerRewardItem FirstItem, SecondItem;
        public PlatformerRewardAmounts(int coins, int vitalDraughts, int greaterVitalDraughts)
            : this(coins, new PlatformerRewardItem(Adventure.ItemIds.VitalDraught, vitalDraughts),
                new PlatformerRewardItem(Adventure.ItemIds.GreaterVitalDraught, greaterVitalDraughts)) { }
        public PlatformerRewardAmounts(int coins, PlatformerRewardItem firstItem, PlatformerRewardItem secondItem)
        { Coins = coins; FirstItem = firstItem; SecondItem = secondItem; }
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
            public void BindItem(PlatformerRewardItem reward, Adventure.CommerceCatalog catalog)
            {
                Bind(reward.Count, "\u00d7");
                if (Root == null || reward.Count <= 0) return;
                var icon = Root.transform.Find("Icon")?.GetComponent<Image>();
                if (icon != null) icon.sprite = catalog?.FindItem(reward.ItemId)?.Icon;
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
            _coins?.Bind(amounts.Coins, "+");
            var catalog = Adventure.CommerceCatalog.Load();
            _vitalDraught?.BindItem(amounts.FirstItem, catalog);
            _greaterVitalDraught?.BindItem(amounts.SecondItem, catalog);
            if (_rewards != null) _rewards.gameObject.SetActive(!hasSlots);
            gameObject.SetActive(true);
            if (_cardAnimator != null) _cardAnimator.Play("RewardAppear", 0, 0f);
        }

        public void Close() => gameObject.SetActive(false);
    }
}
