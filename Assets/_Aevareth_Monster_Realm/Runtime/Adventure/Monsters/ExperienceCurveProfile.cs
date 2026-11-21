using System;

namespace Aevareth.Adventure
{
    /// <summary>Saved with earned EXP so later tuning can preserve the level and progress within it.</summary>
    [Serializable]
    public sealed class ExperienceCurveProfile
    {
        public int Version = 1;
        public int BaseSpan = 34;
        public int LinearTerm = 7;
        public int CubicNumerator = 1;
        public int CubicDenominator = 168;

        public static ExperienceCurveProfile Default => new ExperienceCurveProfile();
        public bool IsValid => Version >= 1 && BaseSpan > 0 && LinearTerm >= 0 && CubicNumerator >= 0 &&
            CubicDenominator > 0 && (Version != 1 || BaseSpan == 34 && LinearTerm == 7 &&
                CubicNumerator == 1 && CubicDenominator == 168) &&
            Threshold(MonsterGrowth.MaxLevel) <= int.MaxValue;
        public int MaxExperience => ExperienceForLevel(MonsterGrowth.MaxLevel);

        public int ExperienceForLevel(int level)
        {
            Validate();
            return (int)Threshold(MonsterGrowth.ClampLevel(level));
        }

        public int ExperienceSpanForLevel(int level)
        {
            Validate();
            int value = MonsterGrowth.ClampLevel(level);
            return value == MonsterGrowth.MaxLevel ? 0 : (int)(Threshold(value + 1) - Threshold(value));
        }

        public int LevelFromExperience(int experience)
        {
            Validate();
            int first = 1, last = MonsterGrowth.MaxLevel;
            while (first < last)
            {
                int middle = (first + last + 1) / 2;
                if (experience >= Threshold(middle)) first = middle;
                else last = middle - 1;
            }
            return first;
        }

        public ExperienceCurveProfile Copy() => (ExperienceCurveProfile)MemberwiseClone();

        public bool SameCurve(ExperienceCurveProfile other) => other != null && Version == other.Version &&
            BaseSpan == other.BaseSpan && LinearTerm == other.LinearTerm &&
            CubicNumerator == other.CubicNumerator && CubicDenominator == other.CubicDenominator;

        private long Threshold(int level)
        {
            long steps = level - 1;
            return BaseSpan * steps + LinearTerm * steps * (steps - 1) +
                CubicNumerator * steps * (steps - 1) * (2 * steps - 1) / CubicDenominator;
        }

        private void Validate()
        {
            if (!IsValid) throw new InvalidOperationException("The EXP curve needs valid coefficients and an explicit version.");
        }
    }
}
