using System;
using System.Collections.Generic;
using System.Globalization;
using Aevareth.Core.Advertising;
using UnityEngine;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public event Action AdBattleCompleted;
        public event Action<AdOpportunity, AdRewardOffer> AdRewardGranted;
        public MonsterDefinition AdActiveMonster => GetActiveMonster(_recoveryStarter, _recoveryCatalog);
        private const string AdGrantPrefix = "ads-grant:";
        private WorldProgress _adIndexedProgress;
        private int _adIndexedReceipts = -1, _adIndexedClaims = -1, _adDailyTotal;
        private long _adIndexedDay = -1, _adIndexedWeek = -1;
        private readonly int[] _adDaily = new int[12], _adWeekly = new int[12];
        private readonly long[] _adLastGrantTicks = new long[12];
        private readonly string[] _adOpenOffers = new string[12];
        private void IndexAdRewards(WorldProgress state, long day, long week)
        {
            if (ReferenceEquals(state, _adIndexedProgress) && state.CommerceTransactionCount == _adIndexedReceipts &&
                state.CommerceClaimCount == _adIndexedClaims && day == _adIndexedDay && week == _adIndexedWeek) return;
            _adIndexedProgress = state; _adIndexedReceipts = state.CommerceTransactionCount; _adIndexedClaims = state.CommerceClaimCount;
            _adIndexedDay = day; _adIndexedWeek = week; _adDailyTotal = 0;
            Array.Clear(_adDaily, 0, 12); Array.Clear(_adWeekly, 0, 12); Array.Clear(_adLastGrantTicks, 0, 12); Array.Clear(_adOpenOffers, 0, 12);
            foreach (string claim in state.CommerceClaims)
            {
                if (!claim.StartsWith(AdGrantPrefix, StringComparison.Ordinal)) continue;
                var fields = claim.Substring(AdGrantPrefix.Length).Split(':');
                if (fields.Length != 4 || !long.TryParse(fields[0], out long savedDay) || !long.TryParse(fields[1], out long savedWeek) ||
                    !int.TryParse(fields[2], out int kind) || kind < 0 || kind >= 12) continue;
                if (savedDay == day) { _adDailyTotal++; _adDaily[kind]++; }
                if (savedWeek == week) _adWeekly[kind]++;
            }
            foreach (var receipt in state.CommerceTransactions)
            {
                if (!receipt.Key.StartsWith(AdOfferPrefix, StringComparison.Ordinal)) continue;
                var offer = AdRewardOffer.Decode(receipt.Value);
                if (offer == null || offer.kind < 0 || offer.kind >= 12) continue;
                if (state.HasCommerceClaim(receipt.Key)) _adLastGrantTicks[offer.kind] = Math.Max(_adLastGrantTicks[offer.kind], offer.ticks);
                else if (offer.day == day && offer.week == week && _adOpenOffers[offer.kind] == null) _adOpenOffers[offer.kind] = receipt.Key;
            }
        }

        private bool AdPeriod(WorldProgress state, out DateTime now, out long day, out long week)
        {
            now = TrustedClock.Evaluate(state.Periodic.Clock, RewardTimeSource, out bool changed);
            day = PeriodicRewardRules.DayNumber(now, PeriodicRewardTable.Load().ResetHourUtc);
            week = PeriodicRewardRules.WeekNumber(day);
            return !changed;
        }
        private bool AdLimits(WorldProgress state, AdOpportunity kind, AdsConfiguration config, long day, long week, long nowTicks)
        {
            var rule = AdPlacementRegistry.Find(config, kind);
            if (rule == null || !AdPeriod(state, out _, out long today, out long thisWeek) || day != today || week != thisWeek) return false;
            int index = (int)kind;
            if (index < 0 || index >= 12) return false;
            IndexAdRewards(state, day, week);
            return _adDailyTotal < Math.Min(12, Math.Max(1, config.RewardedDailyLimit)) && _adDaily[index] < Math.Min(8, Math.Max(1, rule.DailyLimit)) &&
                (rule.WeeklyLimit <= 0 || _adWeekly[index] < Math.Min(7, rule.WeeklyLimit)) &&
                nowTicks - _adLastGrantTicks[index] >= Math.Max(120, rule.CooldownSeconds) * TimeSpan.TicksPerSecond;
        }
        public string AdRewardOfferId(AdOpportunity kind, AdsConfiguration config)
        {
            if (!AdsSafety.DevelopmentEnvironment || !AdPeriod(Progress, out var now, out long day, out long week) ||
                !AdLimits(Progress, kind, config, day, week, now.Ticks)) return null;
            return _adOpenOffers[(int)kind];
        }
        public AdRewardOffer GetAdRewardOffer(string id)
        { return id != null && Progress.FindCommerceReceipt(id, out string value) ? AdRewardOffer.Decode(value) : null; }

        private void AddEarnedAdOffer(WorldProgress state, AdOpportunity kind, int earnedCoins = 0, BattleState battle = null)
        {
            if (!AdsSafety.DevelopmentEnvironment) return;
            var config = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            var rule = AdPlacementRegistry.Find(config, kind);
            if (rule == null || !AdPeriod(state, out var now, out long day, out long week) || !AdLimits(state, kind, config, day, week, now.Ticks)) return;
            if (_adOpenOffers[(int)kind] != null) return;
            var offer = new AdRewardOffer { kind = (int)kind, day = day, week = week, ticks = now.Ticks,
                coins = Math.Min(Math.Min(100, Math.Max(0, rule.CoinCap)), Math.Max(0, rule.Coins) + (int)Math.Min(100, Math.Max(0, earnedCoins) * Math.Max(0f, Math.Min(1f, rule.BattleCoinBonus)))),
                item = rule.ItemId ?? "", count = Math.Min(1, Math.Max(0, rule.ItemCount)) };
            if (battle != null && rule.ExperiencePercent > 0)
            {
                var xp = new List<AdExperienceGrant>();
                for (int i = 0; i < battle.PlayerPartyCount; i++)
                {
                    var member = battle.GetPartyMember(i);
                    int before = Progress.GetMonsterExperience(member.Id), after = state.GetMonsterExperience(member.Id);
                    int level = state.GetMonsterLevel(member.Id);
                    int span = level >= MonsterGrowth.MaxLevel ? 0 : MonsterGrowth.ExperienceForLevel(level + 1) - MonsterGrowth.ExperienceForLevel(level);
                    int bonus = (int)Math.Min((long)span / 4, (long)Math.Max(0, after - before) * Math.Min(25, rule.ExperiencePercent) / 100);
                    if (bonus > 0) xp.Add(new AdExperienceGrant { id = member.Id, amount = bonus });
                }
                offer.xp = xp.ToArray();
            }
            StoreAdOffer(state, offer);
        }
        private static string StoreAdOffer(WorldProgress state, AdRewardOffer offer)
        {
            string value = offer.Encode();
            if (value.Length > 512 || offer.coins == 0 && offer.count == 0 && offer.hp == 0 && offer.Experience == 0) return null;
            string id = AdOfferPrefix + Guid.NewGuid().ToString("N"); state.RecordCommerceReceipt(id, value); return id;
        }
        public bool TryPrepareAdReward(AdOpportunity kind, AdsConfiguration config, MonsterDefinition monster, out string id)
        {
            id = null;
            if (!AdsSafety.DevelopmentEnvironment || config == null || Encounter != null || HasPendingBattle || IsTravelling || !CanReadPersistedProgress) return false;
            id = AdRewardOfferId(kind, config);
            if (id != null)
            {
                if (CanPrepareAdReward(kind, config, monster)) return true;
                id = null; return false;
            }
            if (kind != AdOpportunity.ShopBonus && kind != AdOpportunity.DrawTicket && kind != AdOpportunity.CaptureBonus && kind != AdOpportunity.Recovery) return false;
            var rule = AdPlacementRegistry.Find(config, kind);
            var updated = Progress.Copy();
            if (rule == null || !AdPeriod(updated, out var now, out long day, out long week) || !AdLimits(updated, kind, config, day, week, now.Ticks)) return false;
            var offer = new AdRewardOffer { kind = (int)kind, day = day, week = week, ticks = now.Ticks,
                coins = Math.Min(25, Math.Max(0, rule.Coins)), item = rule.ItemId ?? "", count = Math.Min(1, Math.Max(0, rule.ItemCount)) };
            if (kind == AdOpportunity.Recovery || kind == AdOpportunity.CaptureBonus)
            {
                if (monster == null || OwnedCommerceMonster(monster.Id, _recoveryStarter, _recoveryCatalog) == null) return false;
                if (kind == AdOpportunity.CaptureBonus) { offer.item = ItemIds.Prism(monster.Element); offer.count = 1; }
                else
                {
                    if (!IsMonsterSleeping(monster) || Progress.HasCommerceClaim(RecoveryDayClaimPrefix + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture))) return false;
                    offer.monster = monster.Id; offer.hp = Math.Min(10, Math.Max(1, rule.RecoveryPercent));
                }
            }
            if (offer.count > 0 && CommerceCatalog.Load()?.FindItem(offer.item) == null) return false;
            id = StoreAdOffer(updated, offer);
            return id != null && CommitCommerce(updated);
        }
        public bool CanPrepareAdReward(AdOpportunity kind, AdsConfiguration config, MonsterDefinition monster)
        {
            if (!AdsSafety.DevelopmentEnvironment || config == null || Encounter != null || HasPendingBattle || IsTravelling || !CanReadPersistedProgress ||
                !AdPeriod(Progress, out var now, out long day, out long week) || !AdLimits(Progress, kind, config, day, week, now.Ticks)) return false;
            if (kind == AdOpportunity.Recovery && (monster == null || OwnedCommerceMonster(monster.Id, _recoveryStarter, _recoveryCatalog) == null ||
                !IsMonsterSleeping(monster) || Progress.HasCommerceClaim(RecoveryDayClaimPrefix + now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)))) return false;
            string existing = AdRewardOfferId(kind, config);
            if (existing != null) return kind != AdOpportunity.Recovery || GetAdRewardOffer(existing)?.monster == monster.Id;
            if (kind == AdOpportunity.ShopBonus || kind == AdOpportunity.DrawTicket || kind == AdOpportunity.Recovery) return true;
            return kind == AdOpportunity.CaptureBonus && monster != null && OwnedCommerceMonster(monster.Id, _recoveryStarter, _recoveryCatalog) != null;
        }
        private bool CommitAdReward(string offerId, string impressionId, AdRewardOffer offer)
        {
            if (offer == null || !Enum.IsDefined(typeof(AdOpportunity), offer.kind) || offer.coins < 0 || offer.coins > 100 ||
                offer.count < 0 || offer.count > 1 || offer.hp < 0 || offer.hp > 10 || offer.ticks <= 0 ||
                offer.xp == null || offer.xp.Length > 6 || offer.Experience < 0) return false;
            // A verified callback may settle after midnight or a restart; its earned period remains attached to the receipt.
            if (IsTravelling || Encounter != null || HasPendingBattle) return false;
            var updated = Progress.Copy();
            if (offer.count > 0 && CommerceCatalog.Load()?.FindItem(offer.item) == null) return false;
            if (offer.hp > 0)
            {
                var monster = OwnedCommerceMonster(offer.monster, _recoveryStarter, _recoveryCatalog);
                if (monster == null || IsMonsterInBattle(monster.Id)) return false;
                updated.AdvanceRecovery(monster, RecoveryNow, false, null);
                int maximum = updated.GetMonsterStats(monster).MaxHp;
                updated.SetMonsterHp(monster.Id, (int)Math.Min(maximum, (long)updated.GetMonsterHp(monster) + Math.Max(1, (long)maximum * offer.hp / 100)));
                updated.ReconcileRecovery(monster, RecoveryNow);
                updated.ClaimCommerce(RecoveryDayClaimPrefix + new DateTime(offer.ticks, DateTimeKind.Utc).ToString("yyyyMMdd", CultureInfo.InvariantCulture));
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var grant in offer.xp)
            {
                var monster = grant == null ? null : OwnedCommerceMonster(grant.id, _recoveryStarter, _recoveryCatalog);
                if (monster == null || grant.amount < 1 || !seen.Add(grant.id)) return false;
                int level = updated.GetMonsterLevel(monster.Id);
                int span = level >= MonsterGrowth.MaxLevel ? 0 : MonsterGrowth.ExperienceForLevel(level + 1) - MonsterGrowth.ExperienceForLevel(level);
                updated.AddMonsterExperience(monster, Math.Min(grant.amount, span / 4));
                updated.MaterializeSkills(monster);
                updated.ReconcileRecovery(monster, RecoveryNow);
            }
            updated.AddCoins(offer.coins);
            if (offer.count > 0) updated.GrantRewardItem(offer.item, offer.count);
            updated.ClaimCommerce(offerId); updated.ClaimCommerce("ads-proof:" + impressionId);
            updated.ClaimCommerce(AdGrantPrefix + offer.day + ":" + offer.week + ":" + offer.kind + ":" + Guid.NewGuid().ToString("N"));
            if (!CommitCommerce(updated)) return false;
            RecoveryRevision++;
            AdRewardGranted?.Invoke((AdOpportunity)offer.kind, offer);
            return true;
        }
    }
}
