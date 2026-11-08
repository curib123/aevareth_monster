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

    /// <summary>Eight production-ready skills only. Future moves are added
    /// after their original artwork, audio, animation, and tests are complete.</summary>
    public static partial class BattleSkills
    {
        private static readonly Dictionary<string,BattleSkill> ById =
            new Dictionary<string,BattleSkill>(StringComparer.Ordinal);
        private static readonly Dictionary<MapElement,IReadOnlyList<BattleSkill>> Native =
            new Dictionary<MapElement,IReadOnlyList<BattleSkill>>();
        private static readonly Dictionary<MapElement,IReadOnlyList<BattleSkill>> Initial =
            new Dictionary<MapElement,IReadOnlyList<BattleSkill>>();
        public static IReadOnlyList<BattleSkill> All { get; }

        static BattleSkills()
        {
            // Preserve the exact eight original combat rule definitions.
            var active = new[]
            {
                new BattleSkill("grass-leaf-dart","Leaf Dart",MapElement.Grass,0,125),
                new BattleSkill("electric-lightning-dash","Lightning Dash",MapElement.Electric,0,200,SkillKind.Direct),
                new BattleSkill("grass-grove-focus","Grove Focus",MapElement.Grass,0,0,
                    SkillKind.Buff,StatusKind.Empower,3,3),
                new BattleSkill("grass-root-aegis","Root Aegis",MapElement.Grass,0,0,
                    SkillKind.Shield,StatusKind.None,3,3),
                new BattleSkill("grass-thornbind","Thornbind",MapElement.Grass,0,75,
                    SkillKind.Debuff,StatusKind.Weaken,3,3,10),
                new BattleSkill("grass-verdant-surge","Verdant Surge",MapElement.Grass,0,350,
                    SkillKind.Ranged,StatusKind.None,0,2,40),
                new BattleSkill("grass-seed-lance","Seed Lance",MapElement.Grass,0,100,
                    SkillKind.Ranged,StatusKind.None,0,1,1,SkillBehavior.Piercing,8),
                new BattleSkill("water-pressure-needle","Pressure Needle",MapElement.Water,0,100,
                    SkillKind.Ranged,StatusKind.None,0,1,1,SkillBehavior.Piercing,8)
            };
            All=Array.AsReadOnly(active);
            foreach(var skill in active)ById.Add(skill.Id,skill);
            foreach(MapElement element in Elements.All)
            {
                // Temporary shared prototypes: all worlds remain battle-playable.
                Native.Add(element,All);
                Initial.Add(element,Array.AsReadOnly(new[]
                {
                    element==MapElement.Water?active[7]:active[0],
                    active[1],active[2],active[3]
                }));
            }
        }

        // Migrate retired save identifiers only; the old move is not playable.
        public static string MigrateRetiredId(string id) =>
            id == "grass-vine-lash" ? "electric-lightning-dash" : id;
        // Only the isolated Editor skill_showcase may try the unfinished ninth
        // skill. Do not alter the eight production moves, learnsets or Android build.
#if UNITY_EDITOR || AEVARETH_ANDROID_CHEAT_TEST
        public const string LightningStrikeTestId = "electric-lightning-strike";
        private static readonly BattleSkill LightningStrikeTest =
            new BattleSkill(LightningStrikeTestId, "Lightning Strike",
                MapElement.Electric, 0, 180, SkillKind.Ranged);
        public static bool LightningStrikeTestSession
        {
            get
            {
#if AEVARETH_ANDROID_CHEAT_TEST
                return true;
#else
                return string.Equals(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"),
                    "skill_showcase", StringComparison.Ordinal);
#endif
            }
        }
        private static bool IsShowcaseLightningStrike(string id) =>
            LightningStrikeTestSession && string.Equals(id, LightningStrikeTestId, StringComparison.Ordinal);
#else
        public static bool LightningStrikeTestSession => false;
#endif
        public static bool IsAvailable(string id) =>
            !string.IsNullOrEmpty(id) && (ById.ContainsKey(id)
#if UNITY_EDITOR || AEVARETH_ANDROID_CHEAT_TEST
            || IsShowcaseLightningStrike(id)
#endif
            );
        public static BattleSkill Find(string id)
        {
            if (id != null && ById.TryGetValue(id, out var skill)) return skill;
#if UNITY_EDITOR || AEVARETH_ANDROID_CHEAT_TEST
            if (IsShowcaseLightningStrike(id)) return LightningStrikeTest;
#endif
            return null;
        }
        public static IReadOnlyList<BattleSkill> NativeLearnset(MapElement element) =>
            Native.TryGetValue(element,out var skills)?skills:
            throw new ArgumentOutOfRangeException(nameof(element));
        public static IReadOnlyList<BattleSkill> ForElement(MapElement element) =>
            Initial.TryGetValue(element,out var skills)?skills:
            throw new ArgumentOutOfRangeException(nameof(element));
    }
}
