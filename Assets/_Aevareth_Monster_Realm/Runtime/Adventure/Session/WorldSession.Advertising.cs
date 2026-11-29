using System;
using Aevareth.Core.Advertising;
using UnityEngine;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        // Uses the existing atomic world save, receipts and claims.
        private const string AdOfferPrefix = "ads-offer:";
        private const string RecoveryOfferPrefix = AdOfferPrefix + "recovery:";
        private const string RecoveryDayClaimPrefix = "ads-recovery-day:";
        private void AddDevelopmentAdOffer(WorldProgress updated, AdOpportunity kind)
        {
            if (!AdsSafety.DevelopmentEnvironment) return;
            var config = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            if (config == null) return;
            int coins = kind == AdOpportunity.BattleVictory ? Math.Min(100, Math.Max(1, config.BattleBonusCoins)) : Math.Min(25, Math.Max(1, config.ChestBonusCoins));
            updated.RecordCommerceReceipt(AdOfferPrefix + Guid.NewGuid().ToString("N"), ((int)kind) + ":" + coins + ":");
        }
        public string DevelopmentAdOffer(AdOpportunity kind)
        {
            if (!AdsSafety.DevelopmentEnvironment) return null;
            string recoveryToday = RecoveryOfferPrefix + new DateTime(RecoveryNow, DateTimeKind.Utc).ToString("yyyyMMdd") + ":";
            foreach (var receipt in Progress.CommerceTransactions)
                if (receipt.Key.StartsWith(AdOfferPrefix, StringComparison.Ordinal) && receipt.Value.StartsWith(((int)kind) + ":", StringComparison.Ordinal) &&
                    !Progress.HasCommerceClaim(receipt.Key) && (kind != AdOpportunity.Recovery || receipt.Key.StartsWith(recoveryToday, StringComparison.Ordinal))) return receipt.Key;
            return null;
        }
        internal bool HasDevelopmentAdOffer(string id) => !string.IsNullOrEmpty(id) && Progress.FindCommerceReceipt(id, out _);
        public bool TryPrepareDevelopmentRecovery(MonsterDefinition monster, AdsConfiguration config, out string offerId)
        {
            offerId = null;
            if (!AdsSafety.DevelopmentEnvironment || config == null || monster == null || !CanManageCommerce() ||
                !IsMonsterSleeping(monster) || !TryUpdateRecovery() || Progress.GetMonsterHp(monster) >= Progress.GetMonsterStats(monster).MaxHp) return false;
            var owned = OwnedCommerceMonster(monster.Id, _recoveryStarter, _recoveryCatalog);
            if (owned == null) return false;
            string day = new DateTime(RecoveryNow, DateTimeKind.Utc).ToString("yyyyMMdd");
            if (Progress.HasCommerceClaim(RecoveryDayClaimPrefix + day)) return false;
            string existing = DevelopmentAdOffer(AdOpportunity.Recovery);
            if (existing != null)
            {
                Progress.FindCommerceReceipt(existing, out string previous);
                if (!previous.EndsWith(":" + monster.Id, StringComparison.Ordinal)) return false;
                offerId = existing;
            }
            else
            {
                // The random suffix binds a callback to this journey, even after a same-day reset/import.
                string dailyId = RecoveryOfferPrefix + day + ":" + Guid.NewGuid().ToString("N");
                var updated = Progress.Copy();
                updated.RecordCommerceReceipt(dailyId, ((int)AdOpportunity.Recovery) + ":" + Math.Min(10, Math.Max(1, config.RecoveryPercent)) + ":" + monster.Id);
                if (!CommitCommerce(updated)) return false;
                offerId = dailyId;
            }
            return true;
        }
        internal bool TryCommitVerifiedDevelopmentAd(string offerId, string impressionId)
        {
            if (!AdsSafety.DevelopmentEnvironment || !ValidCommerceToken(impressionId) || !ValidCommerceToken(offerId) ||
                !offerId.StartsWith(AdOfferPrefix, StringComparison.Ordinal) || !Progress.FindCommerceReceipt(offerId, out string definition)) return false;
            if (Progress.HasCommerceClaim(offerId)) return true;
            string proofId = "ads-proof:" + impressionId;
            if (Progress.HasCommerceClaim(proofId)) return false;
            var parts = definition.Split(':');
            if (parts.Length != 3 || !int.TryParse(parts[0], out int kind) || !int.TryParse(parts[1], out int value) || value < 1) return false;
            var updated = Progress.Copy();
            if (kind == (int)AdOpportunity.Recovery)
            {
                if (IsTravelling || Encounter != null || HasPendingBattle) return false;
                if (!offerId.StartsWith(RecoveryOfferPrefix, StringComparison.Ordinal) || offerId.Length <= RecoveryOfferPrefix.Length + 9) return false;
                string dayClaim = RecoveryDayClaimPrefix + offerId.Substring(RecoveryOfferPrefix.Length, 8);
                if (Progress.HasCommerceClaim(dayClaim)) return false;
                var monster = OwnedCommerceMonster(parts[2], _recoveryStarter, _recoveryCatalog);
                if (monster == null || IsMonsterInBattle(monster.Id)) return false;
                updated.AdvanceRecovery(monster, RecoveryNow, false, null);
                int maximum = updated.GetMonsterStats(monster).MaxHp;
                int hp = updated.GetMonsterHp(monster);
                updated.SetMonsterHp(monster.Id, (int)Math.Min(maximum, (long)hp + Math.Max(1, (long)maximum * Math.Min(10, value) / 100)));
                updated.ReconcileRecovery(monster, RecoveryNow);
                updated.ClaimCommerce(dayClaim);
            }
            else if (kind == (int)AdOpportunity.BattleVictory || kind == (int)AdOpportunity.ExplorationChest)
            {
                updated.AddCoins(Math.Min(kind == 0 ? 100 : 25, value));
                GrantVerifiedAdSupplement(updated, (AdOpportunity)kind);
            }
            else return false;
            updated.ClaimCommerce(offerId); updated.ClaimCommerce(proofId);
            if (!CommitCommerce(updated)) return false;
            RecoveryRevision++; return true;
        }

        private void GrantVerifiedAdSupplement(WorldProgress updated, AdOpportunity kind)
        {
            bool chest = kind == AdOpportunity.ExplorationChest;
            string itemId = chest ? WayfarerDrawCatalog.DrawTicketId : ItemIds.GrowthBerry;
            if (CommerceCatalog.Load()?.FindItem(itemId) == null) return;
            var table = PeriodicRewardTable.Load();
            DateTime now = TrustedClock.Evaluate(updated.Periodic.Clock, RewardTimeSource, out bool changed);
            if (changed) return;
            long day = PeriodicRewardRules.DayNumber(now, table.ResetHourUtc);
            string claim = chest ? "ads-wayfarer-ticket:" + PeriodicRewardRules.WeekNumber(day) : "ads-wayfarer-food:" + day;
            if (updated.HasCommerceClaim(claim)) return;
            updated.GrantRewardItem(itemId, 1);
            updated.ClaimCommerce(claim);
        }
    }
}
