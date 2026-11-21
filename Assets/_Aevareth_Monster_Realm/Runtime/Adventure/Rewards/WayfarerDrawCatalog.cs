using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum DrawMode { Item, Monster, Mixed, DailySpin, WeeklySpecial }
    public enum DrawPayment { Crystals, Ticket, Free }
    public enum DrawRewardKind { Item, Coins, Crystals, Tickets, Common, Rare }

    [Serializable]
    public sealed class DrawEntry
    {
        public string Label;
        public int Weight;
        public DrawRewardKind Kind;
        public string ItemId;
        public int Amount;
    }

    [Serializable]
    public sealed class DrawPool
    {
        public DrawMode Mode;
        public int CrystalCost, TicketCost;
        public string MinimumReward;
        public DrawEntry[] Entries;

        public bool IsPeriodic => Mode == DrawMode.DailySpin || Mode == DrawMode.WeeklySpecial;
    }

    public readonly struct DrawOdds
    {
        public string Label { get; }
        public double WeightPercent { get; }
        public DrawRewardKind Kind { get; }
        /// <summary>The grant for a non-monster outcome, including overflow compensation; no reward is awarded by a quote.</summary>
        public DrawResult Preview { get; }
        /// <summary>Each eligible companion shares this row's probability equally. Empty when the row grants Coins instead.</summary>
        public IReadOnlyList<MonsterDefinition> EligibleMonsters { get; }

        internal DrawOdds(string label, int weight, DrawRewardKind kind, DrawResult preview,
            IReadOnlyList<MonsterDefinition> eligibleMonsters)
        {
            Label = label;
            WeightPercent = weight;
            Kind = kind;
            Preview = preview;
            EligibleMonsters = eligibleMonsters ?? Array.Empty<MonsterDefinition>();
        }
    }

    public readonly struct DrawQuote
    {
        public bool Available => Error == string.Empty;
        public string Error { get; }
        public int Cost { get; }
        public IReadOnlyList<DrawOdds> Odds { get; }
        public string MinimumReward { get; }
        public TimeSpan AvailableIn { get; }
        public int WeeklyProgress { get; }
        public int WeeklyRequired { get; }

        internal DrawQuote(string error, int cost, IReadOnlyList<DrawOdds> odds, string minimum, TimeSpan availableIn,
            int weeklyProgress, int weeklyRequired)
        {
            Error = error;
            Cost = cost;
            Odds = odds;
            MinimumReward = minimum;
            AvailableIn = availableIn;
            WeeklyProgress = weeklyProgress;
            WeeklyRequired = weeklyRequired;
        }
    }

    /// <summary>How strongly a committed draw reward is celebrated. Presentation only; it never changes the reward.</summary>
    public enum DrawRevealTier { Common, Notable, Rare }

    public static class DrawReveal
    {
        /// <summary>Rare companions, Feasts, Tomes and Ticket bundles are rare; Commons, Nectar, Seeds, a Ticket and Crystals are notable.</summary>
        public static DrawRevealTier TierOf(DrawResult result, MonsterDefinition monster)
        {
            if (monster != null && !string.IsNullOrEmpty(result.MonsterId))
                return monster.Type == MonsterType.Rare ? DrawRevealTier.Rare : DrawRevealTier.Notable;
            if (result.ItemCount > 0 && (result.ItemId == ItemIds.AstralFeast || result.ItemId == ItemIds.LearnSkillItem))
                return DrawRevealTier.Rare;
            if (result.Tickets >= 2) return DrawRevealTier.Rare;
            if ((result.ItemCount > 0 && (result.ItemId == ItemIds.ElderNectar || result.ItemId == ItemIds.TrainingResetSeed)) ||
                result.Tickets == 1 || result.Crystals > 0)
                return DrawRevealTier.Notable;
            return DrawRevealTier.Common;
        }
    }

    public readonly struct DrawResult
    {
        public DrawMode Mode { get; }
        public string ItemId { get; }
        public int ItemCount { get; }
        public string MonsterId { get; }
        public int MonsterLevel { get; }
        public int Coins { get; }
        public int Crystals { get; }
        public int Tickets { get; }

        internal DrawResult(DrawMode mode, string itemId = null, int itemCount = 0, string monsterId = null,
            int monsterLevel = 0, int coins = 0, int crystals = 0, int tickets = 0)
        {
            Mode = mode;
            ItemId = itemId ?? string.Empty;
            ItemCount = itemCount;
            MonsterId = monsterId ?? string.Empty;
            MonsterLevel = monsterLevel;
            Coins = coins;
            Crystals = crystals;
            Tickets = tickets;
        }
    }

    [CreateAssetMenu(menuName = "Aevareth/Wayfarer Draw Catalog")]
    public sealed class WayfarerDrawCatalog : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Adventure/WayfarerDraws";
        public const string DrawTicketId = "draw-ticket";
        public const int WeeklyRequiredClaims = 5;

        private const string GrowthBerry = "growth-berry", SpiritFruit = "spirit-fruit";
        private const string ElderNectar = "elder-nectar", AstralFeast = "astral-feast";
        private const string SkillMemoryTome = "learn-skill-item";

        [SerializeField] private DrawPool[] _pools = Array.Empty<DrawPool>();
        private static WayfarerDrawCatalog _fallback;
        public IReadOnlyList<DrawPool> Pools => _pools;

        public static WayfarerDrawCatalog Load()
        {
            var authored = Resources.Load<WayfarerDrawCatalog>(ResourcePath);
            if (authored != null) return authored;
            return _fallback != null ? _fallback : (_fallback = CreateDefaults());
        }

        public DrawPool Find(DrawMode mode)
        {
            if (_pools != null) foreach (var pool in _pools) if (pool != null && pool.Mode == mode) return pool;
            return null;
        }

        public bool IsValid
        {
            get
            {
                if (_pools == null || _pools.Length != 5) return false;
                var modes = new HashSet<DrawMode>();
                foreach (var pool in _pools)
                {
                    if (pool == null || !Enum.IsDefined(typeof(DrawMode), pool.Mode) || !modes.Add(pool.Mode) ||
                        string.IsNullOrWhiteSpace(pool.MinimumReward) || pool.Entries == null || pool.Entries.Length == 0 ||
                        (pool.IsPeriodic ? pool.CrystalCost != 0 || pool.TicketCost != 0 : pool.CrystalCost <= 0 || pool.TicketCost <= 0))
                        return false;
                    long total = 0;
                    foreach (var entry in pool.Entries)
                    {
                        if (entry == null || !Enum.IsDefined(typeof(DrawRewardKind), entry.Kind) || entry.Weight <= 0 ||
                            entry.Amount <= 0 || string.IsNullOrWhiteSpace(entry.Label) ||
                            (entry.Kind == DrawRewardKind.Item && (string.IsNullOrWhiteSpace(entry.ItemId) || entry.ItemId == DrawTicketId)))
                            return false;
                        total += entry.Weight;
                    }
                    if (total != 100) return false;
                }
                return true;
            }
        }

        public static WayfarerDrawCatalog CreateDefaults()
        {
            const string common = "Common companion", rare = "Rare companion";
            var item = DrawRewardKind.Item;
            var tickets = DrawRewardKind.Tickets;
            var catalog = CreateInstance<WayfarerDrawCatalog>();
            catalog._pools = new[]
            {
                Pool(DrawMode.Item, 8, 1, "A growth item or Draw Ticket, with Coins for any bag overflow.",
                    Entry("Growth Berry ×2", 50, item, 2, GrowthBerry), Entry("Spirit Fruit", 25, item, 1, SpiritFruit),
                    Entry("Draw Ticket", 15, tickets, 1), Entry("Elder Nectar", 8, item, 1, ElderNectar),
                    Entry("Astral Feast", 2, item, 1, AstralFeast)),
                Pool(DrawMode.Monster, 12, 1, "One eligible companion or at least 90 Coins.",
                    Entry(common, 80, DrawRewardKind.Common, 90), Entry(rare, 20, DrawRewardKind.Rare, 160)),
                Pool(DrawMode.Mixed, 10, 1, "A growth item, an eligible companion, or Coins in its place.",
                    Entry("Growth Berry ×2", 42, item, 2, GrowthBerry), Entry("Spirit Fruit", 24, item, 1, SpiritFruit),
                    Entry("Elder Nectar", 12, item, 1, ElderNectar), Entry("Astral Feast", 3, item, 1, AstralFeast),
                    Entry(common, 15, DrawRewardKind.Common, 90), Entry(rare, 4, DrawRewardKind.Rare, 160)),
                Pool(DrawMode.DailySpin, 0, 0, "A growth item, a Draw Ticket, or Coins.",
                    Entry("12 Coins", 55, DrawRewardKind.Coins, 12), Entry("Growth Berry", 30, item, 1, GrowthBerry),
                    Entry("Spirit Fruit", 12, item, 1, SpiritFruit), Entry("Draw Ticket", 3, tickets, 1)),
                Pool(DrawMode.WeeklySpecial, 0, 0, "An item, Draw Tickets, an eligible Rare companion, or Coins in its place.",
                    Entry("Elder Nectar", 35, item, 1, ElderNectar), Entry("Astral Feast", 25, item, 1, AstralFeast),
                    Entry("Draw Ticket ×2", 20, tickets, 2), Entry(rare, 15, DrawRewardKind.Rare, 160),
                    Entry("Skill Memory Tome ×2", 5, item, 2, SkillMemoryTome))
            };
            return catalog;
        }

        private static DrawPool Pool(DrawMode mode, int crystals, int tickets, string minimum, params DrawEntry[] entries)
            => new DrawPool { Mode = mode, CrystalCost = crystals, TicketCost = tickets, MinimumReward = minimum, Entries = entries };

        private static DrawEntry Entry(string label, int weight, DrawRewardKind kind, int amount, string item = null)
            => new DrawEntry { Label = label, Weight = weight, Kind = kind, Amount = amount, ItemId = item };
    }
}
