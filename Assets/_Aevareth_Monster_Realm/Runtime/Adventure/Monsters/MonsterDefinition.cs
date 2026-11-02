using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum MapElement { Grass = 0, Water = 1, Fire = 2, Air = 3, Electric = 4, Ice = 5, Light = 6, Dark = 7, Poison = 8, Psychic = 9 }
    public enum MonsterType { Common = 0, Rare = 1, Legendary = 2, AncientGuardian = 3 }

    [Flags]
    public enum MonsterAcquisitionMethods
    {
        Legacy = 0, WildEncounter = 1, Shop = 2, SecretEncounter = 4, GuardianVictory = 8,
        RewardedAdvertisement = 16, DailyReward = 32, WeeklyReward = 64
    }

    [CreateAssetMenu(menuName = "Aevareth/Monster", fileName = "Monster")]
    public sealed class MonsterDefinition : ScriptableObject
    {
        public string Id;
        public string DisplayName;
        [TextArea(2, 4)] public string FamilyDescription;
        public MapElement Element;
        [Tooltip("Skill IDs in learning order: level 1, then every five levels through level 100.")]
        public string[] SkillProgression = System.Array.Empty<string>();
        public Sprite Front;
        public Sprite Back;
        public Sprite[] EvolutionFront = System.Array.Empty<Sprite>();
        public Sprite[] EvolutionBack = System.Array.Empty<Sprite>();
        public int MaxHp = 60;
        public int Attack = 12;
        public int Defence = 6;
        public int CritPercent = 5;
        public PassiveKind Passive;
        [Range(0,2)] public int Rarity;
        [Header("Classification and acquisition")]
        [Tooltip("Common preserves the existing monster catalogue behaviour; capture rarity is configured separately.")]
        public MonsterType Type;
        [Tooltip("Legacy retains existing acquisition behaviour. Future reward methods remain inactive until implemented.")]
        public MonsterAcquisitionMethods AcquisitionMethods;
        [Tooltip("Zero uses the existing shop price; positive values can be used by configured acquisitions.")]
        [Min(0)] public int ShopPriceOverride;
        [Tooltip("Zero uses the encounter's configured level.")]
        [Range(0, 100)] public int EncounterLevelOverride;
        [Tooltip("Zero uses the default for the acquisition method.")]
        [Range(0, 100)] public int AcquiredLevelOverride;
        [Tooltip("Zero follows level-based forms. Guardians always use stage five.")]
        [Range(0, 5)] public int LockedEvolutionStage;

        public int ResolveEncounterLevel(int authoredLevel)
        {
            if (Type == MonsterType.Legendary) return 1;
            if (Type != MonsterType.AncientGuardian && EncounterLevelOverride > 0 && EncounterLevelOverride <= MonsterGrowth.MaxLevel)
                return EncounterLevelOverride;
            return MonsterGrowth.ClampLevel(authoredLevel);
        }

        public int GetEvolutionStage(int level)
        {
            if (Type == MonsterType.AncientGuardian) return 5;
            if (LockedEvolutionStage > 0) return Mathf.Clamp(LockedEvolutionStage, 1, 5);
            return MonsterGrowth.EvolutionStageForLevel(level, Mathf.Max(1, EvolutionFront?.Length ?? 0));
        }
        public Sprite GetFrontForLevel(int level)
        {
            int index = GetEvolutionStage(level) - 1;
            return EvolutionFront != null && index < EvolutionFront.Length && EvolutionFront[index] != null ? EvolutionFront[index] : Front;
        }
        public Sprite GetBackForLevel(int level)
        {
            int index = GetEvolutionStage(level) - 1;
            return EvolutionBack != null && index < EvolutionBack.Length && EvolutionBack[index] != null ? EvolutionBack[index] : Back != null ? Back : GetFrontForLevel(level);
        }
    }
}
