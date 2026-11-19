using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    internal readonly struct MonsterRecoveryRecord
    {
        public readonly string MonsterId;
        public readonly long UtcTicks;
        public readonly double Fraction;
        public readonly bool InBattle;
        public readonly bool RequiresFullRecovery;
        public MonsterRecoveryRecord(string id, long ticks, double fraction, bool inBattle, bool requiresFullRecovery = false)
        { MonsterId = id; UtcTicks = ticks; Fraction = fraction; InBattle = inBattle; RequiresFullRecovery = requiresFullRecovery; }
    }

    public sealed partial class WorldProgress
    {
        internal const long EarliestRecoveryUtcTicks = 621355968000000000L; // 1970-01-01 UTC
        private readonly Dictionary<string, MonsterRecoveryRecord> _monsterRecovery =
            new Dictionary<string, MonsterRecoveryRecord>(StringComparer.Ordinal);
        internal IEnumerable<MonsterRecoveryRecord> MonsterRecovery => _monsterRecovery.Values;
        internal double RecoveryFraction(string id) => _monsterRecovery.TryGetValue(id, out var record) ? record.Fraction : 0;
        // The saved inBattle flag also means recovery is paused while awake. This retains the existing save shape.
        internal bool IsRecovering(string id) => _monsterRecovery.TryGetValue(id, out var record) && !record.InBattle;

        public static double HpRegenPerMinute(int maximumHp, int level) =>
            Math.Max(0, maximumHp) * (.10 + Math.Min(MonsterGrowth.ClampLevel(level) * .0015, .10));

        internal bool RequiresFullRecovery(string id) =>
            _monsterRecovery.TryGetValue(id, out var record) && record.RequiresFullRecovery;

        internal void SetRecovery(string id, long ticks, double fraction, bool inBattle, bool requiresFullRecovery = false) =>
            _monsterRecovery[id] = new MonsterRecoveryRecord(id, ticks, fraction, inBattle, requiresFullRecovery);

        internal void ReconcileRecovery(MonsterDefinition monster, long now)
        {
            int hp = GetMonsterHp(monster);
            bool injured = hp < GetMonsterStats(monster).MaxHp;
            bool requiresFullRecovery = injured && (hp == 0 || RequiresFullRecovery(monster.Id));
            bool sleeping = injured && (requiresFullRecovery || IsRecovering(monster.Id));
            SetRecovery(monster.Id, now, injured ? RecoveryFraction(monster.Id) : 0, !sleeping, requiresFullRecovery);
        }

        internal bool AdvanceRecovery(MonsterDefinition monster, long now, bool inBattle, int? battleHp)
        {
            int maximum = GetMonsterStats(monster).MaxHp;
            int savedHp = GetMonsterHp(monster);
            int hp = battleHp ?? savedHp;
            bool requiresFullRecovery = !inBattle && (hp == 0 || RequiresFullRecovery(monster.Id));
            bool exists = _monsterRecovery.TryGetValue(monster.Id, out var previous);
            double fraction = exists ? previous.Fraction : 0;
            // A missing/invalid checkpoint or an interrupted battle starts a new recovery interval.
            bool validInterval = exists && previous.UtcTicks >= EarliestRecoveryUtcTicks && previous.UtcTicks <= now && !previous.InBattle && !inBattle;
            if (validInterval && hp < maximum)
            {
                double healing = fraction + HpRegenPerMinute(maximum, GetMonsterLevel(monster.Id)) *
                    ((now - previous.UtcTicks) / (double)TimeSpan.TicksPerMinute);
                double bounded = Math.Min(maximum - hp, healing);
                int whole = (int)Math.Floor(bounded + 1e-9);
                hp = Math.Min(maximum, hp + whole);
                fraction = Math.Max(0, bounded - whole);
            }
            if (hp >= maximum)
            {
                fraction = 0;
                requiresFullRecovery = false;
            }
            bool paused = inBattle || hp >= maximum || (!requiresFullRecovery && (!exists || previous.InBattle));
            // Awake monsters need no recurring writes. Repeated timestamps never award HP twice.
            if (exists && hp == savedHp && fraction == previous.Fraction && paused == previous.InBattle &&
                requiresFullRecovery == previous.RequiresFullRecovery && (paused || previous.UtcTicks == now)) return false;
            if (hp != savedHp) SetMonsterHp(monster.Id, hp);
            SetRecovery(monster.Id, now, fraction, paused, requiresFullRecovery);
            return true;
        }

        internal void PreserveEvolvedHealth(MonsterDefinition monster, int hp, int oldMaximum, long now)
        {
            int maximum = GetMonsterStats(monster).MaxHp;
            double exact = hp <= 0 ? 0 : Math.Min(maximum,
                (hp + RecoveryFraction(monster.Id)) * maximum / Math.Max(1, oldMaximum));
            int whole = (int)Math.Floor(exact);
            SetMonsterHp(monster.Id, whole);
            SetRecovery(monster.Id, now, exact - whole, !IsRecovering(monster.Id), RequiresFullRecovery(monster.Id));
            ReconcileRecovery(monster, now);
        }
    }
}
