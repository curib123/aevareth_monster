using System;

namespace Aevareth.Adventure
{
    public enum MonsterStat { Offence, Defence, Hp, Critical }
    public enum PassiveKind { None = 0, Renewal = 1, Siphon = 2, Momentum = 3, Stonehide = 4, Precision = 5, LastStand = 6 }

    [Serializable]
    public struct StatAllocation
    {
        public int Offence;
        public int Defence;
        public int Hp;
        public int Critical;
        public int Total => Offence + Defence + Hp + Critical;
    }

    public readonly struct MonsterStats
    {
        public int MaxHp { get; }
        public int Offence { get; }
        public int Defence { get; }
        public float CriticalChance { get; }

        public MonsterStats(int maxHp, int offence, int defence, float criticalChance)
        {
            MaxHp = Math.Max(1, maxHp);
            Offence = Math.Max(1, offence);
            Defence = Math.Max(0, defence);
            CriticalChance = Math.Max(0f, Math.Min(.5f, criticalChance));
        }

        public static MonsterStats For(MonsterDefinition definition, int level, StatAllocation allocation = default, int stage = 0) =>
            For(definition, level, allocation, stage, applyTrainingSpecialization: true);

        internal static MonsterStats For(MonsterDefinition definition, int level, StatAllocation allocation, int stage, bool applyTrainingSpecialization)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            int form = definition.ResolveEvolutionStage(level, stage);
            int hp = MonsterGrowth.ScaleMaxHp(definition.MaxHp, level);
            int offence = MonsterGrowth.ScaleAttack(definition.Attack, level);
            int defence = definition.Defence <= 0 ? 0 : MonsterGrowth.ScaleAttack(definition.Defence, level);
            var familyBonus = definition.GetFamilyEvolutionBonus(form);
            int inheritedDefence = form >= 2 ? (form - 1) * FormBonus(defence, 6) : 0;
            int trainedDefence = applyTrainingSpecialization ? GameBalance.Current.SpecializationDefenceBonus(allocation.Defence) : 0;
            float trainedCritical = applyTrainingSpecialization ? GameBalance.Current.SpecializationCriticalBonus(allocation.Critical) : 0f;
            return new MonsterStats(AddPoints(hp, allocation.Hp, 5, PercentOf(hp, familyBonus.HpPercent)),
                AddPoints(offence, allocation.Offence, 1, form >= 3 ? FormBonus(offence, 8) : 0),
                AddPoints(defence, allocation.Defence, 1, inheritedDefence + PercentOf(defence, familyBonus.DefencePercent) + trainedDefence),
                definition.CritPercent * .01f + familyBonus.CriticalPoints * .01f + .005f * Math.Max(0, allocation.Critical) + trainedCritical);
        }

        internal static MonsterStats LegacyFor(MonsterDefinition definition,int level,StatAllocation allocation)
        {
            int hp=LegacyScale(definition.MaxHp,level,4),attack=LegacyScale(definition.Attack,level,3),defence=definition.Defence<=0?0:LegacyScale(definition.Defence,level,3);
            return new MonsterStats(AddPoints(hp,allocation.Hp,5),AddPoints(attack,allocation.Offence,2),AddPoints(defence,allocation.Defence,2),definition.CritPercent*.01f+.005f*allocation.Critical);
        }
        private static int LegacyScale(int stat,int level,int percent)=>(int)Math.Min(int.MaxValue,(Math.Max(1L,stat)*(100+percent*(MonsterGrowth.ClampLevel(level)-1))+50)/100);
        private static int PercentOf(int value, int percent) => (int)(((long)value * percent + 50) / 100);
        private static int FormBonus(int value, int percent) => Math.Max(1, PercentOf(value, percent));
        private static int AddPoints(int value,int points,int gain,int bonus=0)=>(int)Math.Min(int.MaxValue,Math.Max(0L,(long)value+(long)Math.Max(0,points)*gain+bonus));
    }

    public static class PassiveRules
    {
        public static string Description(PassiveKind passive)
        {
            switch (passive)
            {
                case PassiveKind.Renewal: return "Renewal · Each damaging hit restores up to 15% maximum HP and 30 HP, bounded by 30% of actual damage dealt.";
                case PassiveKind.Siphon: return "Siphon · Restore 20% of damage dealt as HP.";
                case PassiveKind.Momentum: return "Momentum / Gain 10% offence while above half HP.";
                case PassiveKind.Stonehide: return "Stonehide · Take 10% less incoming damage.";
                case PassiveKind.Precision: return "Precision · Gain 10 percentage points of critical chance.";
                case PassiveKind.LastStand: return "Last Stand · Gain 20% offence while below 35% HP.";
                default: return "Steady bond · Train this companion and discover new skills.";
            }
        }
    }
}
