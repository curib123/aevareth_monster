using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    // Retained serialized presentation values; never reorder to match gameplay types.
    public enum SkillKind { Ranged = 0, Direct = 1, Buff = 2, Shield = 3, Debuff = 4 }
    // Gameplay grouping of the five skill kinds (Ranged and Direct are both Attack). There is no Passive skill type;
    // passive-like effects live in statuses, buffs, shields and the monsters' own passive abilities.
    public enum SkillType { Attack = 0, Buff = 1, Debuff = 2, Shield = 3 }
    public enum StatusKind { None, Empower, Guard, Focus, Weaken, Poison, Sunder }
    public enum SkillRole { Ranged, Direct, Buff, Shield, Debuff }
    public enum SkillTier { Beginner, Intermediate, Advanced }
    public enum SkillBehavior { Standard, Piercing, Drain, Stance, Cleanse, Sunder, Shatter }
    public enum SkillReadiness { LogicOnly = 0, ReadyForVisualProduction = 1, VisualsIntegrated = 2, Tested = 3, ProductionReady = 4 }

    /// <summary>Immutable shared rules. Each definition has a reusable presentation prefab.</summary>
    public sealed class BattleSkill
    {
        public string Id { get; }
        public string DisplayName { get; }
        public MapElement Element { get; }
        public int EnergyCost { get; }
        /// <summary>Casts after a full recovery. Signatures default to two charges.</summary>
        public int MaxUses { get; }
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
        public int UnlockLevel { get; }
        public string DivineFamilyId { get; }
        public bool IsDivineSignature => DivineFamilyId != null;
        public string Description { get; }
        public SkillBehavior Behavior { get; }
        /// <summary>Optional modular effects resolved by the battle engine; null keeps the standard path.</summary>
        public SkillEffects Effects { get; }
        public int SupportOffencePercent { get; }
        public int SupportDefencePercent { get; }
        public int SupportCriticalPoints { get; }
        public int ShieldHpPercent { get; }
        public int ApplicationChancePercent { get; }
        public SkillReadiness Readiness { get; }
        public string VisualProductionSpecification { get; }
        public bool HasSupportModifiers => SupportOffencePercent != 0 || SupportDefencePercent != 0 || SupportCriticalPoints != 0;
        public SkillRole Role => (SkillRole)Kind;
        public SkillTier Tier => IsDivineSignature || UnlockLevel >= 20 ? SkillTier.Advanced :
            UnlockLevel >= 10 ? SkillTier.Intermediate : SkillTier.Beginner;
        internal BattleSkill(string id, string displayName, MapElement element, int energyCost, int powerPercent,
            SkillKind kind = SkillKind.Ranged, StatusKind status = StatusKind.None, int durationTurns = 0,
            int unlockLevel = 1, SkillBehavior behavior = SkillBehavior.Standard,
            int durationHits = 0, int maxUses = 0,
            SkillEffects effects = null, int supportOffencePercent = 0, int supportDefencePercent = 0,
            int supportCriticalPoints = 0, int shieldHpPercent = 0, int applicationChancePercent = 100,
            SkillReadiness readiness = SkillReadiness.ProductionReady, string visualProductionSpecification = null,
            string divineFamilyId = null)
        {
            if (maxUses < 0 || maxUses > 99) throw new ArgumentOutOfRangeException(nameof(maxUses));
            if (divineFamilyId != null && (string.IsNullOrWhiteSpace(divineFamilyId) || divineFamilyId.Trim() != divineFamilyId))
                throw new ArgumentException("Specify the exact Divine family ID for a signature skill.", nameof(divineFamilyId));
            if (Math.Abs(supportOffencePercent) > 60 || Math.Abs(supportDefencePercent) > 60 ||
                Math.Abs(supportCriticalPoints) > 30 || shieldHpPercent < 0 || shieldHpPercent > 50 ||
                applicationChancePercent < 1 || applicationChancePercent > 100)
                throw new ArgumentOutOfRangeException(nameof(supportOffencePercent));
            bool modifiers = supportOffencePercent != 0 || supportDefencePercent != 0 || supportCriticalPoints != 0;
            if (modifiers && (kind != SkillKind.Buff && kind != SkillKind.Debuff || status == StatusKind.None))
                throw new ArgumentException("Support modifiers require a buff or debuff status.");
            if (kind == SkillKind.Buff && (supportOffencePercent < 0 || supportDefencePercent < 0 || supportCriticalPoints < 0) ||
                kind == SkillKind.Debuff && (supportOffencePercent > 0 || supportDefencePercent > 0 || supportCriticalPoints > 0) ||
                shieldHpPercent > 0 && kind != SkillKind.Shield)
                throw new ArgumentException("Support modifiers must match their category.");
            if (readiness == SkillReadiness.ReadyForVisualProduction && string.IsNullOrWhiteSpace(visualProductionSpecification))
                throw new ArgumentException("Deferred visuals require a production specification.");
            SupportOffencePercent = supportOffencePercent;
            SupportDefencePercent = supportDefencePercent;
            SupportCriticalPoints = supportCriticalPoints;
            ShieldHpPercent = shieldHpPercent > 0 ? shieldHpPercent : behavior == SkillBehavior.Cleanse ? 20 : 30;
            ApplicationChancePercent = applicationChancePercent;
            Readiness = readiness;
            VisualProductionSpecification = visualProductionSpecification;
            effects?.Validate(kind, powerPercent);
            if (effects != null && effects.Applies != ElementalCondition.None && kind == SkillKind.Debuff && status != StatusKind.None)
                throw new ArgumentException("A condition and a debuff status would compete for the single Debuff slot.");
            Effects = effects;
            if (durationHits < 0 || durationHits > 100 || (durationHits > 0 && kind != SkillKind.Buff && kind != SkillKind.Shield && kind != SkillKind.Debuff))
                throw new ArgumentOutOfRangeException(nameof(durationHits));
            Id = id;
            DivineFamilyId = divineFamilyId;
            MaxUses = maxUses > 0 ? maxUses : IsDivineSignature ? 2 : kind == SkillKind.Direct ? 15 : kind == SkillKind.Ranged ? 25 : 10;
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
            UnlockLevel = unlockLevel;
            Behavior = behavior;
            string duration = DurationHits > 0 ? DurationHits + (kind == SkillKind.Shield ? " absorbed hits" :
                status == StatusKind.Empower || status == StatusKind.Focus || status == StatusKind.Weaken ?
                    " attacks made by the affected monster" : " hits received by the affected monster") : durationTurns + " turns";
            Description = behavior == SkillBehavior.Cleanse ? "Remove poison, weaken and sunder; shield 20% maximum HP for " + duration + "." :
                Describe(kind, status, powerPercent, duration) + (behavior == SkillBehavior.Piercing ? " Ignore half enemy defence." :
                behavior == SkillBehavior.Drain ? " Restore 20% of damage dealt as HP." :
                behavior == SkillBehavior.Shatter ? " Break the enemy shield before dealing damage." : string.Empty);
            if (effects != null)
            {
                string extra = effects.Describe();
                bool conditionOnly = (kind == SkillKind.Debuff || kind == SkillKind.Buff) && powerPercent <= 0 && status == StatusKind.None;
                Description = conditionOnly ? extra : extra.Length > 0 ? Description + " " + extra : Description;
            }
            if (modifiers)
            {
                var changes = new List<string>();
                if (supportOffencePercent != 0) changes.Add(supportOffencePercent.ToString("+0;-0") + "% Offense");
                if (supportDefencePercent != 0) changes.Add(supportDefencePercent.ToString("+0;-0") + "% Defense");
                if (supportCriticalPoints != 0) changes.Add(supportCriticalPoints.ToString("+0;-0") + " points Critical Chance");
                Description = (powerPercent > 0 ? powerPercent + "% Offense damage. " : string.Empty) +
                    string.Join(", ", changes) + " for " + duration + "." +
                    (effects != null ? " " + effects.Describe() : string.Empty);
            }
            if (kind == SkillKind.Shield)
                Description = (behavior == SkillBehavior.Cleanse ? "Cleanse harmful effects. " : string.Empty) +
                    "Absorb " + ShieldHpPercent + "% maximum HP for " + duration + "." +
                    (effects != null ? " " + effects.Describe() : string.Empty);
            if (kind == SkillKind.Debuff)
                Description += " " + applicationChancePercent + "% application chance; elemental resistance reduces this to 75% of that chance. Shields block application.";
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

    /// <summary>Production-ready skills only. Future moves are added
    /// after their original artwork, audio, animation, and tests are complete.</summary>
    public static partial class BattleSkills
    {
        private static readonly Dictionary<string,BattleSkill> ById =
            new Dictionary<string,BattleSkill>(StringComparer.Ordinal);
        private static readonly Dictionary<MapElement,IReadOnlyList<BattleSkill>> Native =
            new Dictionary<MapElement,IReadOnlyList<BattleSkill>>();
        private static readonly Dictionary<MapElement,IReadOnlyList<BattleSkill>> Initial =
            new Dictionary<MapElement,IReadOnlyList<BattleSkill>>();
        private static readonly Dictionary<string, BattleSkill> DivineSignatures =
            new Dictionary<string, BattleSkill>(StringComparer.Ordinal);
        public static IReadOnlyList<BattleSkill> All { get; }

        static BattleSkills()
        {
            // Preserve the original combat rule definitions; Lightning Strike (Electric ranged, 180% offence) is appended.
            var active = new[]
            {
                new BattleSkill("grass-leaf-dart","Leaf Dart",MapElement.Grass,0,85),
                new BattleSkill("electric-lightning-dash","Lightning Dash",MapElement.Electric,0,200,SkillKind.Direct,unlockLevel:100,maxUses:6),
                new BattleSkill("grass-root-aegis","Root Aegis",MapElement.Grass,0,0,
                    SkillKind.Shield,StatusKind.None,4,15,maxUses:4,shieldHpPercent:40),
                new BattleSkill("grass-thornbind","Thornbind",MapElement.Grass,0,75,
                    SkillKind.Debuff,StatusKind.Weaken,3,10,maxUses:5,supportOffencePercent:-25,applicationChancePercent:90),
                new BattleSkill("grass-seed-lance","Seed Lance",MapElement.Grass,0,100,
                    SkillKind.Ranged,StatusKind.None,0,15,SkillBehavior.Piercing,maxUses:20),
                new BattleSkill("water-pressure-needle","Pressure Needle",MapElement.Water,0,90,
                    SkillKind.Ranged,StatusKind.None,0,1,SkillBehavior.Piercing),
                new BattleSkill("electric-lightning-strike","Lightning Strike",MapElement.Electric,0,180,unlockLevel:85,maxUses:8),
                new BattleSkill("air-skyfang-blitz","Skyfang Blitz",MapElement.Air,0,200,SkillKind.Direct,unlockLevel:100,maxUses:6),
                // Distinct roles (2026-11-12): Moonclaw Rend is Dark's lifesteal strike (180% + Drain) and Orbitfall Breaker
                // the shield breaker (Shatter); both keep one gameplay hit, their uses and their presentation.
                new BattleSkill("dark-moonclaw-rend","Moonclaw Rend",MapElement.Dark,0,180,SkillKind.Direct,unlockLevel:100,behavior:SkillBehavior.Drain,maxUses:6),
                new BattleSkill("psychic-orbitfall-breaker","Orbitfall Breaker",MapElement.Psychic,0,200,SkillKind.Direct,unlockLevel:100,behavior:SkillBehavior.Shatter,maxUses:5),
                new BattleSkill("dark-nightraven-volley","Nightraven Volley",MapElement.Dark,0,140,unlockLevel:30,maxUses:15),
                new BattleSkill("poison-venomglass-dart","Venomglass Dart",MapElement.Poison,0,75,
                    SkillKind.Debuff,StatusKind.Poison,3,20,maxUses:5,applicationChancePercent:90),
                new BattleSkill("poison-venom-rupture","Venom Rupture",MapElement.Poison,0,130,
                    SkillKind.Direct,unlockLevel:100,maxUses:8,
                    effects:new SkillEffects(finisherThresholdPercent:35,finisherBonusPercent:30,consumesPoison:true)),
                new BattleSkill("dark-abyssal-orb","Abyssal Orb",MapElement.Dark,0,160,unlockLevel:45,maxUses:12)
            };
            // Code-ready pipeline skills join after the hand-authored catalog only once the explicit production tool has
            // validated their saved presentation and added them to the roster (BattleSkillPipeline.Roster.cs).
            active=active.Concat(BattleSkillPipeline.PromotedSkills()).Concat(MissingSupportSkills()).ToArray();
            All=Array.AsReadOnly(active);
            foreach (var skill in active)
            {
                ById.Add(skill.Id, skill);
                if (skill.IsDivineSignature) DivineSignatures.Add(skill.DivineFamilyId, skill);
            }
            foreach(MapElement element in Elements.All)
            {
                var own = active.Where(s => s.Element == element && !s.IsDivineSignature).OrderBy(s => s.UnlockLevel).ToArray();
                Native.Add(element, Array.AsReadOnly(own));
                Initial.Add(element, Array.AsReadOnly(own.Where(s => s.DealsDamage).Take(4).ToArray()));
            }
        }

        // Migrate retired save identifiers only; the old move is not playable.
        // Verdant Surge and the Ultimate tier were removed; its slot falls back to Seed Lance,
        // another retained Grass ranged move.
        public static string MigrateRetiredId(string id) =>
            id == "grass-grove-focus" ? "grass-grovebark-bulwark" :
            id == "grass-monolith-ward" ? "grass-root-aegis" :
            id == "water-brine-veil" ? "water-waterlogged-drag" :
            id == "grass-vine-lash" ? "electric-lightning-dash" :
            id == "grass-verdant-surge" ? "grass-seed-lance" : id;
        public static bool IsAvailable(string id) =>
            !string.IsNullOrEmpty(id) && ById.ContainsKey(id);
        public static BattleSkill Find(string id)
        {
            return id != null && ById.TryGetValue(id, out var skill) ? skill : null;
        }
        public static BattleSkill DivineSignatureFor(string familyId) =>
            familyId != null && DivineSignatures.TryGetValue(familyId, out var skill) ? skill : null;
        public static IReadOnlyList<BattleSkill> NativeLearnset(MapElement element) =>
            Native.TryGetValue(element,out var skills)?skills:
            throw new ArgumentOutOfRangeException(nameof(element));
        public static IReadOnlyList<BattleSkill> ForElement(MapElement element) =>
            Initial.TryGetValue(element,out var skills)?skills:
            throw new ArgumentOutOfRangeException(nameof(element));
    }
}
