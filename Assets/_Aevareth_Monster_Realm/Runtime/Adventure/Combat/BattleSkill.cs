using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    // Retained serialized presentation values; never reorder to match gameplay types.
    public enum SkillKind { Ranged = 0, Direct = 1, Buff = 2, Shield = 3, Debuff = 4 }
    public enum SkillType { Attack = 0, Buff = 1, Debuff = 2, Shield = 3, Passive = 4 }
    public enum StatusKind { None, Empower, Guard, Focus, Weaken, Poison, Sunder }
    public enum SkillRole { Ranged, Direct, Buff, Shield, Debuff, Ultimate }
    public enum SkillTier { Beginner, Intermediate, Advanced, Ultimate }
    public enum SkillBehavior { Standard, Piercing, Drain, Stance, Cleanse, Sunder, Shatter }

    /// <summary>Immutable shared rules. Each definition has a reusable presentation prefab.</summary>
    public sealed class BattleSkill
    {
        public string Id { get; }
        public string DisplayName { get; }
        public MapElement Element { get; }
        public int EnergyCost { get; }
        public int MaxUses => UnlockLevel >= 40 ? 5 : Kind == SkillKind.Direct ? 15 : Kind == SkillKind.Ranged ? 25 : 10;
        public int PowerPercent { get; }
        public SkillKind Kind { get; }
        /// <summary>
        /// Uses the same resolved-hit classification in combat and the battle HUD.
        /// Self-support and status-only moves have no elemental damage matchup.
        /// </summary>
        public bool DealsDamage => Kind == SkillKind.Ranged || Kind == SkillKind.Direct ||
            Kind == SkillKind.Debuff && PowerPercent > 0;
        public SkillType Type => Kind == SkillKind.Buff ? SkillType.Buff : Kind == SkillKind.Debuff ? SkillType.Debuff :
            Kind == SkillKind.Shield ? SkillType.Shield : SkillType.Attack;
        public StatusKind Status { get; }
        public int DurationTurns { get; }
        /// <summary>Qualifying-hit budget, independent of the move's remaining casting uses.</summary>
        public int DurationHits { get; }
        public int CooldownTurns { get; }
        public int UnlockLevel { get; }
        public string Description { get; }
        public SkillBehavior Behavior { get; }
        public SkillRole Role => UnlockLevel >= 40 ? SkillRole.Ultimate : (SkillRole)Kind;
        public SkillTier Tier => UnlockLevel >= 40 ? SkillTier.Ultimate : UnlockLevel >= 20 ? SkillTier.Advanced :
            UnlockLevel >= 10 ? SkillTier.Intermediate : SkillTier.Beginner;
        public int MinimumOffence { get; }
        public int MinimumDefence { get; }
        public int MinimumEvolutionStage { get; }
        public string Requirements => "level " + UnlockLevel +
            (MinimumOffence > 0 ? " / offence " + MinimumOffence : string.Empty) +
            (MinimumDefence > 0 ? " / defence " + MinimumDefence : string.Empty) +
            (MinimumEvolutionStage > 1 ? " / form " + MinimumEvolutionStage + " when available" : string.Empty);

        internal BattleSkill(string id, string displayName, MapElement element, int energyCost, int powerPercent,
            SkillKind kind = SkillKind.Ranged, StatusKind status = StatusKind.None, int durationTurns = 0,
            int cooldownTurns = 0, int unlockLevel = 1, SkillBehavior behavior = SkillBehavior.Standard,
            int minimumOffence = 0, int minimumDefence = 0, int minimumEvolutionStage = 1, int durationHits = 0)
        {
            if (durationHits < 0 || durationHits > 100 || (durationHits > 0 && kind != SkillKind.Buff && kind != SkillKind.Shield && kind != SkillKind.Debuff))
                throw new ArgumentOutOfRangeException(nameof(durationHits));
            Id = id;
            DisplayName = displayName;
            Element = element;
            // Keep the old constructor readable; casts spend uses only.
            EnergyCost = 0;
            PowerPercent = powerPercent;
            Kind = kind;
            Status = status;
            DurationTurns = durationTurns;
            DurationHits = durationHits > 0 ? durationHits :
                kind == SkillKind.Buff || kind == SkillKind.Shield || kind == SkillKind.Debuff ? durationTurns : 0;
            CooldownTurns = cooldownTurns;
            UnlockLevel = unlockLevel;
            Behavior = behavior;
            MinimumOffence = minimumOffence;
            MinimumDefence = minimumDefence;
            MinimumEvolutionStage = minimumEvolutionStage;
            string duration = DurationHits > 0 ? DurationHits + (kind == SkillKind.Shield ? " absorbed hits" :
                status == StatusKind.Empower || status == StatusKind.Focus || status == StatusKind.Weaken ?
                    " attacks made by the affected monster" : " hits received by the affected monster") : durationTurns + " turns";
            Description = behavior == SkillBehavior.Cleanse ? "Remove poison, weaken and sunder; shield 20% maximum HP for " + duration + "." :
                Describe(kind, status, powerPercent, duration) + (behavior == SkillBehavior.Piercing ? " Ignore half enemy defence." :
                behavior == SkillBehavior.Drain ? " Restore 20% of damage dealt as HP." :
                behavior == SkillBehavior.Shatter ? " Break the enemy shield before dealing damage." : string.Empty);
        }

        private static string Describe(SkillKind kind, StatusKind status, int power, string duration)
        {
            if (kind == SkillKind.Shield) return "Block damage with a shield equal to 30% maximum HP for " + duration + ".";
            string effect = status == StatusKind.Empower ? "Gain 30% offence" : status == StatusKind.Guard ? "Gain 50% defence" :
                status == StatusKind.Focus ? "Gain 15 percentage points of critical chance" : status == StatusKind.Weaken ?
                "Lower enemy offence by 25%" : status == StatusKind.Poison ? "Poison the enemy for 5% maximum HP on each later incoming hit" : status == StatusKind.Sunder ? "Lower enemy defence by 25%" : string.Empty;
            if (kind == SkillKind.Buff) return effect + " for " + duration + ".";
            string damage = power + "% offence as " + (kind == SkillKind.Direct ? "a direct strike" : "an elemental attack") + ".";
            return string.IsNullOrEmpty(effect) ? damage : damage + " " + effect + " for " + duration + ".";
        }
    }

    public static partial class BattleSkills
    {
        private static readonly Dictionary<MapElement, IReadOnlyList<BattleSkill>> Native = new Dictionary<MapElement, IReadOnlyList<BattleSkill>>();
        private static readonly Dictionary<MapElement, IReadOnlyList<BattleSkill>> Initial = new Dictionary<MapElement, IReadOnlyList<BattleSkill>>();
        private static readonly Dictionary<string, BattleSkill> ById = new Dictionary<string, BattleSkill>(StringComparer.Ordinal);
        public static IReadOnlyList<BattleSkill> All { get; }

        static BattleSkills()
        {
            string[][] names =
            {
                new[] { "Leaf Dart", "Vine Lash", "Grove Focus", "Root Aegis", "Thornbind", "Verdant Surge" },
                new[] { "Bubble Shot", "Aqua Slash", "Tide Focus", "Aqua Wall", "Undertow", "Tidal Wave" },
                new[] { "Ember Shot", "Blazing Claw", "Kindle", "Flame Ward", "Scorch", "Inferno Wave" },
                new[] { "Gale Dart", "Sky Talon", "Tailwind", "Wind Veil", "Vacuum Bind", "Tempest Spiral" },
                new[] { "Spark Bolt", "Thunder Claw", "Overcharge", "Static Barrier", "Voltage Drain", "Storm Lance" },
                new[] { "Frost Shard", "Glacier Fang", "Rime Guard", "Ice Shield", "Cold Snap", "Frost Destruction" },
                new[] { "Radiant Ray", "Dawn Strike", "Beacon Focus", "Halo Shield", "Dazzle", "Solar Chorus" },
                new[] { "Dark Sphere", "Night Slash", "Umbral Focus", "Night Mantle", "Dread Mark", "Eclipse Collapse" },
                new[] { "Venom Dart", "Toxic Fang", "Fungal Guard", "Spore Shield", "Virulent Bloom", "Miasma Burst" },
                new[] { "Mind Bolt", "Astral Palm", "Clairvoyance", "Psycho Shield", "Mind Fracture", "Astral Singularity" }
            };
            var all = new List<BattleSkill>();
            foreach (MapElement element in Elements.All)
            {
                IReadOnlyList<BattleSkill> skills = Create(element, names[(int)element]);
                Native.Add(element, skills);
                Initial.Add(element, Array.AsReadOnly(new[] { skills[0], skills[1], skills[2], skills[3] }));
                foreach (BattleSkill skill in skills) { all.Add(skill); ById.Add(skill.Id, skill); }
            }
            all.Clear();
            foreach (MapElement element in Elements.All)
                for (int i = 0; i < 6; i++) all.Add(Native[element][i]);
            foreach (MapElement element in Elements.All)
                for (int i = 6; i < 12; i++) all.Add(Native[element][i]);
            All = all.AsReadOnly();
        }

        public static BattleSkill Find(string id) => id != null && ById.TryGetValue(id, out BattleSkill skill) ? skill : null;
        public static IReadOnlyList<BattleSkill> NativeLearnset(MapElement element) => Native.TryGetValue(element, out var skills)
            ? skills : throw new ArgumentOutOfRangeException(nameof(element));

        public static IReadOnlyList<BattleSkill> ForElement(MapElement element)
        {
            return Initial.TryGetValue(element, out var skills) ? skills : throw new ArgumentOutOfRangeException(nameof(element));
        }

        private static IReadOnlyList<BattleSkill> Create(MapElement element, params string[] names)
        {
            var skills = new BattleSkill[12];
            for (int i = 0; i < names.Length; i++)
            {
                string id = element.ToString().ToLowerInvariant() + "-" + names[i].ToLowerInvariant().Replace(' ', '-');
                SkillKind kind = i == 1 ? SkillKind.Direct : i == 2 ? SkillKind.Buff : i == 3 ? SkillKind.Shield : i == 4 ? SkillKind.Debuff : SkillKind.Ranged;
                StatusKind status = i == 2 ? (int)element % 3 == 0 ? StatusKind.Empower : (int)element % 3 == 1 ? StatusKind.Focus : StatusKind.Guard :
                    i == 4 ? element == MapElement.Poison ? StatusKind.Poison : StatusKind.Weaken : StatusKind.None;
                int[] costs = { 10, 15, 20, 20, 20, 40 };
                int[] powers = { 125, 200, 0, 0, 75, 350 };
                skills[i] = new BattleSkill(id, names[i], element, costs[i], powers[i], kind, status,
                    i >= 2 && i <= 4 ? 3 : 0, i >= 2 && i <= 4 ? 3 : i == 5 ? 2 : 0,
                    i == 4 ? 10 : i == 5 ? 40 : 1);
            }
            AddVariants(element, skills);
            return Array.AsReadOnly(skills);
        }
    }
}
