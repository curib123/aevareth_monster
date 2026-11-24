using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum ItemEffect { Heal, Capture, Empower, Weaken, Revive, RestoreSkills, Cleanse, Shield, LearnSkill, MonsterExperience, ResetTraining, DrawTicket, UltimateEvolution }

    public static class ItemIds
    {
        private static readonly string[] RelicIds = { "evolution-relic-verdant-reach", "evolution-relic-terra-crown-badlands", "evolution-relic-tideglass-coast", "evolution-relic-emberfall-peaks", "evolution-relic-zephyr-heights", "evolution-relic-cedarheart-grove", "evolution-relic-frostveil-expanse", "evolution-relic-stormforge-reach", "evolution-relic-venomfen-marsh", "evolution-relic-steelcrest-citadel", "evolution-relic-clearpane-terraces", "evolution-relic-sapphire-spires", "evolution-relic-neonvault-sanctum", "evolution-relic-dawnspire-sanctuary", "evolution-relic-umbral-hollow", "evolution-relic-astral-reverie", "evolution-relic-dragonspire-aerie", "evolution-relic-mythveil-gardens", "evolution-relic-emberfrost-rift", "evolution-relic-prismtide-lagoon", "evolution-relic-stormroot-wilds", "evolution-relic-twinfold-confluence", "evolution-relic-psionic-crystal-nexus", "evolution-relic-eclipse-eternum" };
        private static readonly string[] RelicNames = { "Verdant Heartseed", "Terra Geode", "Tidal Pearl", "Emberheart", "Zephyr Plume", "Cedarheart Amber", "Frostveil Crystal", "Stormforge Core", "Venomfen Essence", "Steelcrest Seal", "Clearpane Tear", "Sapphire Cluster", "Neonvault Circuit", "Dawnspire Sunseal", "Umbral Moonstone", "Astral Orb", "Dragonspire Scale", "Mythveil Lotus", "Emberfrost Twin Core", "Prismtide Pearl", "Stormroot Heart", "Twinfold Nexus", "Psionic Crystal Nexus", "Eclipse Eternum Seal" };
        private static readonly MapElement[] RelicElements = { (MapElement)0, (MapElement)10, (MapElement)1, (MapElement)2, (MapElement)3, (MapElement)15, (MapElement)5, (MapElement)4, (MapElement)8, (MapElement)13, (MapElement)16, (MapElement)14, (MapElement)18, (MapElement)6, (MapElement)7, (MapElement)9, (MapElement)11, (MapElement)12, (MapElement)17, (MapElement)17, (MapElement)17, (MapElement)17, (MapElement)17, (MapElement)17 };

        public static bool IsEvolutionRelic(string id) => Array.IndexOf(RelicIds, id) >= 0;

        public static string EvolutionRelicFor(MonsterDefinition monster)
        {
            if (monster == null) return null;
            if (monster.Element == MapElement.Hybrid)
            {
                int index = Array.IndexOf(RelicIds, monster.UltimateRelicId);
                return index >= 18 ? RelicIds[index] : null;
            }
            int elementalIndex = Array.IndexOf(RelicElements, monster.Element);
            return elementalIndex >= 0 ? RelicIds[elementalIndex] : null;
        }

        public static System.Collections.Generic.IEnumerable<ItemDefinition> CreateEvolutionRelics()
        {
            for (int i = 0; i < RelicIds.Length; i++)
                yield return new ItemDefinition { Id = RelicIds[i], DisplayName = RelicNames[i],
                    Description = "Use on a matching Stage 4 companion to unlock its ultimate evolution.",
                    Price = 500, Effect = ItemEffect.UltimateEvolution, Percent = 1 };
        }

        public const string VitalDraught = "vital-draught";
        public const string CaptureSigil = "capture-sigil"; // Preserved legacy inventory key; exchanged atomically.
        public static string Prism(MapElement element)
        { if(!Elements.IsValid(element))throw new ArgumentOutOfRangeException(nameof(element));return "prism-"+(Elements.AssetKey(element)); }
        /// <summary>
        /// Greater Prisms were removed from the game. They captured exactly like the ordinary Prism, so a saved one becomes the
        /// ordinary Prism of the same element when the save loads. Returns null for every other id.
        /// </summary>
        public static string ReplacementForRetired(string id)
        {
            if(string.IsNullOrEmpty(id)||!id.StartsWith("greater-prism-",StringComparison.Ordinal))return null;
            foreach(var element in Elements.All) if(id=="greater-"+Prism(element)) return Prism(element);
            return null;
        }
        public const string EmpowerTonic = "empower-tonic";
        public const string WeakeningVial = "weakening-vial";
        public const string GreaterVitalDraught = "greater-vital-draught";
        public const string EmpowerElixir = "empower-elixir";
        public const string WeakeningFlask = "weakening-flask";
        public const string RevivalPotion = "revival-potion";
        public const string SkillRenewalElixir = "skill-renewal-elixir";
        public const string RevivalDraught = "revival-draught";
        public const string SkillRenewalTonic = "skill-renewal-tonic";
        public const string SupremeVitalDraught = "supreme-vital-draught";
        public const string PurifyingDraught = "purifying-draught";
        public const string AegisTonic = "aegis-tonic";
        public const string AegisElixir = "aegis-elixir";
        public const string LearnSkillItem = "learn-skill-item";
        public const string GrowthBerry = "growth-berry", SpiritFruit = "spirit-fruit", ElderNectar = "elder-nectar",
            AstralFeast = "astral-feast", TrainingResetSeed = "training-reset-seed";
    }

    [Serializable]
    public sealed class ItemDefinition
    {
        public string Id, DisplayName;
        [TextArea] public string Description;
        public int Price;
        public Currency PriceCurrency;
        public ItemEffect Effect;
        public int Percent, DurationTurns;
        public Sprite Icon;
        public bool IsPrism;
        public MapElement PrismElement;

        /// <summary>Items that act on one equipped companion (as opposed to the enemy or a capture attempt).</summary>
        public bool TargetsCompanion => Effect == ItemEffect.Heal || Effect == ItemEffect.Empower ||
            Effect == ItemEffect.Revive || Effect == ItemEffect.RestoreSkills || Effect == ItemEffect.Cleanse || Effect == ItemEffect.Shield;

        public bool IsFieldOnly => Effect == ItemEffect.LearnSkill || Effect == ItemEffect.MonsterExperience ||
            Effect == ItemEffect.ResetTraining || Effect == ItemEffect.DrawTicket || Effect == ItemEffect.UltimateEvolution;

        public string UsageDescription => Effect == ItemEffect.MonsterExperience
            ? $"Grants {Percent}% of this companion's current level EXP span, up to level 100." : Description;

        public bool IsValid => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(DisplayName) && Price > 0 &&
            Percent > 0 && Percent <= (Effect == ItemEffect.MonsterExperience ? 200 : 100) &&
            Enum.IsDefined(typeof(ItemEffect), Effect) &&
            (!IsPrism || Effect==ItemEffect.Capture && Elements.IsValid(PrismElement) &&
                Id==ItemIds.Prism(PrismElement)) &&
            (Effect != ItemEffect.Empower || Percent == 30) && (Effect != ItemEffect.Weaken || Percent == 25) &&
            ((Effect != ItemEffect.Empower && Effect != ItemEffect.Weaken) || DurationTurns > 0 && DurationTurns <= 5) &&
            // Revival and skill renewal take no duration; purifying always removes every harmful effect.
            ((Effect != ItemEffect.Revive && Effect != ItemEffect.RestoreSkills && Effect != ItemEffect.Cleanse) || DurationTurns == 0) &&
            (Effect != ItemEffect.Cleanse || Percent == 100) &&
            // A shield is a share of maximum HP that lasts a few turns, like the other timed battle items.
            (Effect != ItemEffect.Shield || DurationTurns > 0 && DurationTurns <= 5) &&
            ((Id == ItemIds.LearnSkillItem) == (Effect == ItemEffect.LearnSkill)) &&
            (Effect != ItemEffect.LearnSkill || Percent == 1 && DurationTurns == 0) &&
            ((Id == ItemIds.TrainingResetSeed) == (Effect == ItemEffect.ResetTraining)) &&
            ((Id == WayfarerDrawCatalog.DrawTicketId) == (Effect == ItemEffect.DrawTicket)) &&
            ((Id == ItemIds.GrowthBerry || Id == ItemIds.SpiritFruit || Id == ItemIds.ElderNectar || Id == ItemIds.AstralFeast) ==
                (Effect == ItemEffect.MonsterExperience)) &&
            (ItemIds.IsEvolutionRelic(Id) == (Effect == ItemEffect.UltimateEvolution)) &&
            (Effect != ItemEffect.UltimateEvolution || !IsPrism && Percent == 1) &&
            (!IsFieldOnly || DurationTurns == 0) &&
            ((Effect != ItemEffect.ResetTraining && Effect != ItemEffect.DrawTicket) || Percent == 1);

        /// <summary>How many uses one skill regains from a skill-renewal item (always at least one, never more than its maximum).</summary>
        public int SkillUsesRestored(BattleSkill skill) =>
            skill == null ? 0 : Percent >= 100 ? skill.MaxUses : Math.Max(1, (int)(((long)skill.MaxUses * Percent + 99) / 100));
    }
}
