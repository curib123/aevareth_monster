using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    /// <summary>One gift: some coins, an item, or both.</summary>
    [Serializable]
    public sealed class PeriodicReward
    {
        public int Coins;
        public string ItemId;
        public int ItemCount;

        public bool HasItem => !string.IsNullOrEmpty(ItemId) && ItemCount > 0;
        public bool IsValid => Coins >= 0 && ItemCount >= 0 && (Coins > 0 || HasItem) && (ItemCount == 0 || !string.IsNullOrEmpty(ItemId));
    }

    /// <summary>The seven-day cycle and the weekly chest. Authored as an asset; the defaults match docs/economy-balance.md.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Periodic Reward Table")]
    public sealed class PeriodicRewardTable : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Adventure/PeriodicRewards";
        public const int DailyCycleLength = 7;
        [SerializeField] private PeriodicReward[] _daily = Array.Empty<PeriodicReward>();
        [SerializeField] private PeriodicReward _weekly = new PeriodicReward();
        [Tooltip("Daily claims in one week that open the weekly chest.")]
        [SerializeField, Range(1, 7)] private int _weeklyRequiredClaims = 5;
        [Tooltip("Hour of the day (UTC) when the daily reward and the week reset.")]
        [SerializeField, Range(0, 23)] private int _resetHourUtc;

        private static PeriodicRewardTable _fallback;
        public PeriodicReward[] Daily => _daily;
        public PeriodicReward Weekly => _weekly;
        public int WeeklyRequiredClaims => _weeklyRequiredClaims;
        public int ResetHourUtc => _resetHourUtc;

        public bool IsValid
        {
            get
            {
                if (_daily == null || _daily.Length != DailyCycleLength || _weekly == null || !_weekly.IsValid) return false;
                foreach (var reward in _daily) if (reward == null || !reward.IsValid) return false;
                return _weeklyRequiredClaims >= 1 && _weeklyRequiredClaims <= 7 && _resetHourUtc >= 0 && _resetHourUtc <= 23;
            }
        }

        /// <summary>The authored table, or the shipped defaults when none is authored (never null).</summary>
        public static PeriodicRewardTable Load()
        {
            var authored = Resources.Load<PeriodicRewardTable>(ResourcePath);
            if (authored != null && authored.IsValid) return authored;
            return _fallback != null ? _fallback : (_fallback = CreateDefaults());
        }

        public static PeriodicRewardTable CreateDefaults()
        {
            var table = CreateInstance<PeriodicRewardTable>();
            table._daily = new[]
            {
                // Day 1 and day 4 also carry the Wayfarer Berry and Draw Ticket authored into the saved table.
                new PeriodicReward { Coins = 20, ItemId = ItemIds.GrowthBerry, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.VitalDraught, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.Prism(MapElement.Grass), ItemCount = 1 },
                new PeriodicReward { Coins = 30, ItemId = WayfarerDrawCatalog.DrawTicketId, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.SkillRenewalTonic, ItemCount = 1 },
                new PeriodicReward { ItemId = ItemIds.GreaterVitalDraught, ItemCount = 1 },
                new PeriodicReward { Coins = 20, ItemId = ItemIds.RevivalDraught, ItemCount = 1 }
            };
            table._weekly = new PeriodicReward { Coins = 50, ItemId = ItemIds.AegisTonic, ItemCount = 1 };
            table._weeklyRequiredClaims = 5;
            table._resetHourUtc = 0;
            return table;
        }

#if UNITY_EDITOR
        public void CopyFrom(PeriodicRewardTable other)
        {
            _daily = other._daily; _weekly = other._weekly; _weeklyRequiredClaims = other._weeklyRequiredClaims; _resetHourUtc = other._resetHourUtc;
        }
#endif
    }
}
