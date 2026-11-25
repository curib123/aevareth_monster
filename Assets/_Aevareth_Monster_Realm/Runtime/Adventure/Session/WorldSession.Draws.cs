using System;
using System.Collections.Generic;
using System.Globalization;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private const string PaidDrawReceipt = "draw:v1:paid:";
        private const string FreeDrawReceipt = "draw:v1:free:";

        public DrawQuote GetDrawQuote(DrawMode mode, DrawPayment payment, string starterId, MapDefinition[] maps, MonsterDefinition[] monsters)
        {
            var catalog = WayfarerDrawCatalog.Load();
            var pool = catalog.IsValid ? catalog.Find(mode) : null;
            return InspectDraw(Progress, pool, payment, starterId, maps, monsters, out _, out _);
        }

        public bool TryDraw(DrawMode mode, DrawPayment payment, string starterId, MapDefinition[] maps, MonsterDefinition[] monsters,
            string transactionId, out DrawResult result)
        {
            result = default;
            if (!Enum.IsDefined(typeof(DrawMode), mode) || !Enum.IsDefined(typeof(DrawPayment), payment) || !ValidCommerceToken(transactionId))
                return CommerceFail("Choose a draw and use a valid confirmation.");
            string prefix = (mode == DrawMode.DailySpin || mode == DrawMode.WeeklySpecial ? FreeDrawReceipt : PaidDrawReceipt) +
                ((int)mode).ToString(CultureInfo.InvariantCulture) + ":" + ((int)payment).ToString(CultureInfo.InvariantCulture) + ":";
            if (Progress.FindCommerceReceipt(transactionId, out string previous))
            {
                if (!previous.StartsWith(prefix, StringComparison.Ordinal) || !TryReadDrawResult(mode, previous.Substring(prefix.Length), out result))
                    return CommerceFail("This confirmation belongs to another transaction.");
                LastError = string.Empty;
                return true;
            }

            var catalog = WayfarerDrawCatalog.Load();
            var pool = catalog.IsValid ? catalog.Find(mode) : null;
            var updated = Progress.Copy();
            var quote = InspectDraw(updated, pool, payment, starterId, maps, monsters, out string claim, out var eligible);
            if (!quote.Available) return CommerceFail(quote.Error);
            if (payment == DrawPayment.Ticket && !updated.ChangeItem(WayfarerDrawCatalog.DrawTicketId, -quote.Cost))
                return CommerceFail("You do not have enough Draw Tickets.");
            if (payment == DrawPayment.Crystals && !updated.SpendCrystals(quote.Cost))
                return CommerceFail("You do not have enough Crystals.");

            // Neither a fresh confirmation token nor a failed save can advance the paid sequence or change a free period's result.
            string rollKey = pool.IsPeriodic ? claim : PaidDrawReceipt + CountPaidDraws().ToString(CultureInfo.InvariantCulture);
            var random = new Random(SkillLearning.Seed(updated.SkillSeed, rollKey));
            int roll = random.Next(100);
            DrawEntry prize = pool.Entries[0];
            foreach (var entry in pool.Entries)
            {
                roll -= entry.Weight;
                if (roll < 0) { prize = entry; break; }
            }

            DrawResult reward = AwardDraw(updated, mode, prize, eligible, random);
            if (reward.Coins == 0 && reward.Crystals == 0 && reward.ItemCount == 0 && reward.Tickets == 0 && reward.MonsterId.Length == 0)
                return CommerceFail("Make room for this draw reward before trying again.");
            if (pool.IsPeriodic) updated.ClaimCommerce(claim);
            string receipt = prefix + WriteDrawResult(reward);
            if (receipt.Length > 512) return CommerceFail("This draw reward needs a shorter configured identity.");
            updated.RecordCommerceReceipt(transactionId, receipt);
            if (!CommitCommerce(updated)) return false;
            result = reward;
            return true;
        }

        private DrawQuote InspectDraw(WorldProgress state, DrawPool pool, DrawPayment payment, string starterId,
            MapDefinition[] maps, MonsterDefinition[] monsters, out string claim, out List<MonsterDefinition> eligible)
        {
            claim = null;
            eligible = new List<MonsterDefinition>();
            if (pool == null)
                return new DrawQuote("This draw is unavailable.", 0, Array.Empty<DrawOdds>(), string.Empty, TimeSpan.Zero, 0, 0);

            string error = _loadError ?? string.Empty;
            if (error.Length == 0 && (IsTravelling || Encounter != null || HasPendingBattle))
                error = "Finish the current journey action first.";

            int cost = 0, weekClaims = 0, weekRequired = 0;
            TimeSpan until = TimeSpan.Zero;
            if (pool.IsPeriodic)
            {
                var rewards = PeriodicRewardTable.Load();
                var now = TrustedClock.Evaluate(state.Periodic.Clock, RewardTimeSource, out bool changed);
                var status = PeriodicRewardRules.Evaluate(state.Periodic, rewards, now, changed);
                bool weekly = pool.Mode == DrawMode.WeeklySpecial;
                claim = weekly ? "draw-weekly:" + status.Week.ToString(CultureInfo.InvariantCulture) :
                    "draw-daily:" + status.Today.ToString(CultureInfo.InvariantCulture);
                until = weekly ? status.UntilWeekReset : status.UntilDailyReset;
                if (weekly) { weekClaims = status.WeekClaims; weekRequired = WayfarerDrawCatalog.WeeklyRequiredClaims; }
                if (error.Length == 0)
                {
                    if (payment != DrawPayment.Free) error = "This draw is free.";
                    else if (state.HasCommerceClaim(claim)) error = weekly ? "This week's Special Draw is already claimed." : "Today's free spin is already claimed.";
                    else if (weekly && weekClaims < weekRequired) error = "Claim five daily rewards this week to earn the Weekly Special Draw.";
                }
            }
            else
            {
                cost = payment == DrawPayment.Crystals ? pool.CrystalCost : payment == DrawPayment.Ticket ? pool.TicketCost : 0;
                if (error.Length == 0)
                {
                    if (payment == DrawPayment.Crystals && state.Crystals < cost) error = "You do not have enough Crystals.";
                    else if (payment == DrawPayment.Ticket && state.GetItemCount(WayfarerDrawCatalog.DrawTicketId) < cost) error = "You do not have enough Draw Tickets.";
                    else if (cost == 0) error = "Choose Crystals or a Draw Ticket.";
                }
            }

            bool includesMonsters = Array.Exists(pool.Entries, entry => entry.Kind == DrawRewardKind.Common || entry.Kind == DrawRewardKind.Rare);
            if (includesMonsters) eligible = EligibleDrawMonsters(starterId, maps, monsters);
            var commerce = CommerceCatalog.Load();
            if (commerce != null && !commerce.IsValid) commerce = null;
            var odds = new List<DrawOdds>(pool.Entries.Length);
            foreach (var entry in pool.Entries)
            {
                string label = entry.Label;
                var preview = new DrawResult(pool.Mode);
                IReadOnlyList<MonsterDefinition> candidates = Array.Empty<MonsterDefinition>();
                int coinRoom = int.MaxValue - state.Coins;
                if (entry.Kind == DrawRewardKind.Common || entry.Kind == DrawRewardKind.Rare)
                {
                    MonsterType type = entry.Kind == DrawRewardKind.Common ? MonsterType.Common : MonsterType.Rare;
                    candidates = eligible.FindAll(monster => monster.Type == type).AsReadOnly();
                    if (candidates.Count > 0) label += " (" + candidates.Count + " available)";
                    else
                    {
                        preview = new DrawResult(pool.Mode, coins: Math.Min(entry.Amount, coinRoom));
                        label = preview.Coins + " Coins (no eligible " + label + ")";
                    }
                }
                else if (entry.Kind == DrawRewardKind.Item || entry.Kind == DrawRewardKind.Tickets)
                {
                    bool ticket = entry.Kind == DrawRewardKind.Tickets;
                    string id = ticket ? WayfarerDrawCatalog.DrawTicketId : entry.ItemId;
                    var item = commerce?.FindItem(id);
                    if (item == null || !item.IsValid)
                    {
                        if (error.Length == 0) error = "A reward in this draw is unavailable.";
                    }
                    else
                    {
                        int stock = state.GetItemCount(id);
                        if (payment == DrawPayment.Ticket && ticket) stock = Math.Max(0, stock - cost);
                        int room = Math.Max(0, GameBalance.Current.MaxItemStack - stock);
                        int granted = Math.Min(entry.Amount, room);
                        int compensation = (int)Math.Min(coinRoom, (long)(entry.Amount - granted) * item.Price);
                        preview = new DrawResult(pool.Mode, itemId: !ticket && granted > 0 ? id : null,
                            itemCount: ticket ? 0 : granted, coins: compensation, tickets: ticket ? granted : 0);
                        if (room < entry.Amount)
                        {
                            label = room == 0 ? compensation + " Coins (bag full)" : item.DisplayName + " ×" + room + " + " + compensation + " Coins";
                        }
                    }
                }
                else if (entry.Kind == DrawRewardKind.Coins)
                {
                    preview = new DrawResult(pool.Mode, coins: Math.Min(entry.Amount, coinRoom));
                    label = preview.Coins + " Coins";
                }
                else if (entry.Kind == DrawRewardKind.Crystals)
                {
                    int balance = Math.Max(0, state.Crystals - (payment == DrawPayment.Crystals ? cost : 0));
                    preview = new DrawResult(pool.Mode, crystals: Math.Min(entry.Amount, int.MaxValue - balance));
                    label = preview.Crystals + " Crystals";
                }
                odds.Add(new DrawOdds(label, entry.Weight, entry.Kind, preview, candidates));
            }
            return new DrawQuote(error, cost, odds.AsReadOnly(), pool.MinimumReward, until, weekClaims, weekRequired);
        }

        private List<MonsterDefinition> EligibleDrawMonsters(string starterId, MapDefinition[] maps, MonsterDefinition[] monsters)
        {
            var eligible = new List<MonsterDefinition>();
            if (maps == null || monsters == null) return eligible;

            var habitats = new HashSet<string>(StringComparer.Ordinal);
            foreach (var map in maps)
            {
                if (map == null || !IsWorldUnlocked(map)) continue;
                AddDrawHabitat(habitats, map.EncounterPool);
                if (map.Nodes == null) continue;
                foreach (var node in map.Nodes)
                    if (node != null && node.Trigger == NodeTrigger.Wild) AddDrawHabitat(habitats, node.WildPool);
            }

            foreach (var monster in monsters)
            {
                if (monster == null || monster.IsRetired || (monster.Type != MonsterType.Common && monster.Type != MonsterType.Rare) ||
                    !habitats.Remove(monster.Id) || monster.Id == starterId || WasCaptured(monster.Id) ||
                    (monster.AcquisitionMethods & (MonsterAcquisitionMethods.SecretEncounter | MonsterAcquisitionMethods.GuardianVictory)) != 0 ||
                    CollectionCapacityError(monster, starterId, monsters).Length > 0) continue;
                eligible.Add(monster);
            }
            eligible.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return eligible;
        }

        private static void AddDrawHabitat(HashSet<string> habitats, MonsterDefinition[] pool)
        {
            if (pool == null) return;
            foreach (var monster in pool)
                if (monster != null && ValidMonsterId(monster.Id)) habitats.Add(monster.Id);
        }

        private DrawResult AwardDraw(WorldProgress state, DrawMode mode, DrawEntry prize, List<MonsterDefinition> eligible, Random random)
        {
            int coinsBefore = state.Coins;
            if (prize.Kind == DrawRewardKind.Coins)
            {
                state.AddCoins(prize.Amount);
                return new DrawResult(mode, coins: state.Coins - coinsBefore);
            }
            if (prize.Kind == DrawRewardKind.Crystals)
            {
                int before = state.Crystals;
                state.AddCrystals(prize.Amount);
                return new DrawResult(mode, crystals: state.Crystals - before);
            }
            if (prize.Kind == DrawRewardKind.Item || prize.Kind == DrawRewardKind.Tickets)
            {
                bool ticket = prize.Kind == DrawRewardKind.Tickets;
                string id = ticket ? WayfarerDrawCatalog.DrawTicketId : prize.ItemId;
                int before = state.GetItemCount(id);
                state.GrantRewardItem(id, prize.Amount);
                int granted = state.GetItemCount(id) - before;
                return new DrawResult(mode, itemId: !ticket && granted > 0 ? id : null, itemCount: ticket ? 0 : granted,
                    coins: state.Coins - coinsBefore, tickets: ticket ? granted : 0);
            }

            MonsterType type = prize.Kind == DrawRewardKind.Common ? MonsterType.Common : MonsterType.Rare;
            var available = eligible.FindAll(monster => monster.Type == type);
            if (available.Count == 0)
            {
                state.AddCoins(prize.Amount);
                return new DrawResult(mode, coins: state.Coins - coinsBefore);
            }
            var companion = available[random.Next(available.Count)];
            bool returning = state.MonsterExperience.ContainsKey(companion.Id);
            state.Capture(companion.Id);
            if (!returning)
            {
                state.InitializeMonsterExperience(companion.Id, MonsterGrowth.ClampLevel(companion.AcquiredLevelOverride));
                if (!state.HasRandomSkills(companion.Id)) state.SetSkillSeed(companion.Id, SkillLearning.Seed(state.SkillSeed, companion.Id));
                state.MaterializeSkills(companion);
                state.SetMonsterHp(companion.Id, state.GetMonsterStats(companion).MaxHp);
                state.ReconcileRecovery(companion, RecoveryNow);
            }
            return new DrawResult(mode, monsterId: companion.Id, monsterLevel: state.GetMonsterLevel(companion.Id));
        }

        private int CountPaidDraws()
        {
            int count = 0;
            foreach (var entry in Progress.CommerceTransactions)
                if (entry.Value.StartsWith(PaidDrawReceipt, StringComparison.Ordinal)) count++;
            return count;
        }

        private static string WriteDrawResult(DrawResult result) => string.Join("|", new[]
        {
            Uri.EscapeDataString(result.ItemId), result.ItemCount.ToString(CultureInfo.InvariantCulture),
            Uri.EscapeDataString(result.MonsterId), result.MonsterLevel.ToString(CultureInfo.InvariantCulture),
            result.Coins.ToString(CultureInfo.InvariantCulture), result.Crystals.ToString(CultureInfo.InvariantCulture),
            result.Tickets.ToString(CultureInfo.InvariantCulture)
        });

        private static bool TryReadDrawResult(DrawMode mode, string serialized, out DrawResult result)
        {
            result = default;
            string[] parts = serialized.Split('|');
            if (parts.Length != 7 || !TryDrawCount(parts[1], out int items) || !TryDrawCount(parts[3], out int level) ||
                !TryDrawCount(parts[4], out int coins) || !TryDrawCount(parts[5], out int crystals) || !TryDrawCount(parts[6], out int tickets))
                return false;
            string item = Uri.UnescapeDataString(parts[0]), monster = Uri.UnescapeDataString(parts[2]);
            if ((items > 0) != ValidMonsterId(item) || (level > 0) != ValidMonsterId(monster) || level > MonsterGrowth.MaxLevel) return false;
            result = new DrawResult(mode, item, items, monster, level, coins, crystals, tickets);
            return true;
        }

        private static bool TryDrawCount(string text, out int count) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out count);
    }
}
