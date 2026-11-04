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
        public MonsterRecoveryRecord(string id, long ticks, double fraction, bool inBattle)
        { MonsterId = id; UtcTicks = ticks; Fraction = fraction; InBattle = inBattle; }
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

        internal void SetRecovery(string id, long ticks, double fraction, bool inBattle) =>
            _monsterRecovery[id] = new MonsterRecoveryRecord(id, ticks, fraction, inBattle);

        internal bool AdvanceRecovery(MonsterDefinition monster, long now, bool inBattle, int? battleHp)
        {
            int maximum = GetMonsterStats(monster).MaxHp;
            int hp = battleHp ?? GetMonsterHp(monster);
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
            if (hp >= maximum) fraction = 0;
            bool paused = inBattle || !exists || previous.InBattle;
            // Healthy monsters need no recurring writes. Repeated timestamps never award HP twice.
            if (exists && hp == GetMonsterHp(monster) && fraction == previous.Fraction && paused == previous.InBattle &&
                (paused || (hp >= maximum && previous.UtcTicks >= EarliestRecoveryUtcTicks && previous.UtcTicks <= now) || previous.UtcTicks == now)) return false;
            SetMonsterHp(monster.Id, hp);
            SetRecovery(monster.Id, now, fraction, paused);
            return true;
        }

        internal void PreserveEvolvedHealth(MonsterDefinition monster, int hp, int oldMaximum, long now)
        {
            int maximum = GetMonsterStats(monster).MaxHp;
            double exact = hp <= 0 ? 0 : Math.Min(maximum,
                (hp + RecoveryFraction(monster.Id)) * maximum / Math.Max(1, oldMaximum));
            int whole = (int)Math.Floor(exact);
            SetMonsterHp(monster.Id, whole);
            SetRecovery(monster.Id, now, exact - whole, !IsRecovering(monster.Id));
        }
    }
}
