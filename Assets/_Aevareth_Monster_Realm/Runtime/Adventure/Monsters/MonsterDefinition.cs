using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum MapElement { Grass = 0, Water = 1, Fire = 2, Air = 3, Electric = 4, Ice = 5, Light = 6, Dark = 7, Poison = 8, Psychic = 9, Land = 10, Dragonic = 11, Mythic = 12, Metal = 13, Crystal = 14, Wood = 15, Glass = 16, Hybrid = 17, Tech = 18 }
    public enum MonsterType { Common = 0, Rare = 1, Legendary = 2, AncientGuardian = 3 }
    public enum MonsterFacing { Left = 0, Right = 1 }
    public enum EncounterLevelPolicy { Legacy = 0, Authored = 1, Fixed = 2 }
    public enum AcquisitionLevelPolicy { Legacy = 0, Encounter = 1, Fixed = 2 }

    /// <summary>Authored attachments in canonical sprite coordinates, before horizontal facing.</summary>
    [Serializable]
    public struct MonsterBattlePresentation
    {
        public MonsterFacing DefaultFacing;
        [Tooltip("Projectile origin in normalized, unflipped sprite coordinates.")]
        public Vector2 CastPoint;
        [Tooltip("Skill impact center in normalized, unflipped sprite coordinates.")]
        public Vector2 HitPoint;
        [Tooltip("Idle hover distance as a fraction of the visible silhouette height. Zero is grounded.")]
        [Range(0f, .25f)] public float HoverHeight;
        [Tooltip("Contact shadow width and height relative to the visible silhouette width.")]
        public Vector2 ShadowScale;
        [Range(0f, 1f)] public float ShadowOpacity;

        public static MonsterBattlePresentation Grounded => new MonsterBattlePresentation
        {
            DefaultFacing = MonsterFacing.Left,
            CastPoint = new Vector2(.28f, .55f),
            HitPoint = new Vector2(.5f, .5f),
            ShadowScale = new Vector2(.65f, .13f),
            ShadowOpacity = .24f
        };

        public bool IsValid => Enum.IsDefined(typeof(MonsterFacing), DefaultFacing) && UnitPoint(CastPoint) &&
            UnitPoint(HitPoint) && Finite(HoverHeight) && HoverHeight >= 0f && HoverHeight <= .25f &&
            Finite(ShadowScale.x) && Finite(ShadowScale.y) && ShadowScale.x > 0f && ShadowScale.y > 0f &&
            Finite(ShadowOpacity) && ShadowOpacity >= 0f && ShadowOpacity <= 1f;
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool UnitPoint(Vector2 value) => Finite(value.x) && Finite(value.y) &&
            value.x >= 0f && value.x <= 1f && value.y >= 0f && value.y <= 1f;
    }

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
        [Tooltip("For a Hybrid family, the exact fusion-world relic ID. Single-element families use their element automatically.")]
        public string UltimateRelicId;
        [Tooltip("Skill IDs in learning order: level 1, then every five levels through level 100.")]
        public string[] SkillProgression = System.Array.Empty<string>();
        [Tooltip("Optional unlock level for each skill above: level 1 or a multiple of five through 100. Empty retains legacy slot-based levels.")]
        public int[] SkillUnlockLevels = System.Array.Empty<int>();
        public Sprite Front;
        [HideInInspector, Tooltip("Legacy artwork until canonical presentation is admitted; then references Front.")]
        public Sprite Back;
        public Sprite[] EvolutionFront = System.Array.Empty<Sprite>();
        [HideInInspector, Tooltip("Legacy stage artwork until canonical presentation is admitted; then references EvolutionFront.")]
        public Sprite[] EvolutionBack = System.Array.Empty<Sprite>();
        [Tooltip("One authored facing and attachment configuration per canonical evolution sprite. Size remains in MonsterStageSizing.")]
        public MonsterBattlePresentation[] BattlePresentation = System.Array.Empty<MonsterBattlePresentation>();
        public int MaxHp = 60;
        public int Attack = 12;
        public int Defence = 6;
        public int CritPercent = 5;
        public PassiveKind Passive;
        [Range(0,2)] public int Rarity;
        [Header("Classification and acquisition")]
        [Tooltip("Common preserves the existing monster catalogue behaviour; capture rarity is configured separately.")]
        public MonsterType Type;
        [Tooltip("Retains this companion for existing owners while removing it from the public roster and new acquisitions.")]
        public bool IsRetired;
        [Tooltip("Legacy retains existing acquisition behaviour. Future reward methods remain inactive until implemented.")]
        public MonsterAcquisitionMethods AcquisitionMethods;
        [Tooltip("Zero uses the existing shop price; positive values can be used by configured acquisitions.")]
        [Min(0)] public int ShopPriceOverride;
        [Tooltip("Currency for ShopPriceOverride. Coins by default; Crystals for premium Rare shop offerings.")]
        public Currency ShopPriceCurrency;
        [Tooltip("Zero uses the encounter's configured level.")]
        [Range(0, 100)] public int EncounterLevelOverride;
        [Tooltip("Zero uses the default for the acquisition method.")]
        [Range(0, 100)] public int AcquiredLevelOverride;
        [Tooltip("Legacy preserves existing species rules. Authored follows the encounter; Fixed uses EncounterLevelOverride.")]
        public EncounterLevelPolicy EncounterLevelRule;
        [Tooltip("Legacy preserves existing acquisition rules. Encounter keeps the battle level; Fixed uses AcquiredLevelOverride.")]
        public AcquisitionLevelPolicy AcquiredLevelRule;
        [Tooltip("Zero follows level-based forms. Guardian opponents use stage five; newly earned companions grow from their saved first form.")]
        [Range(0, 5)] public int LockedEvolutionStage;

        public int ResolveEncounterLevel(int authoredLevel)
        {
            if(EncounterLevelRule==EncounterLevelPolicy.Authored)return MonsterGrowth.ClampLevel(authoredLevel);
            if(EncounterLevelRule==EncounterLevelPolicy.Fixed)
                return FixedLevel(EncounterLevelOverride,"encounter");
            if(EncounterLevelRule!=EncounterLevelPolicy.Legacy)throw new InvalidOperationException("Unknown encounter level policy.");
            if (Type == MonsterType.Legendary) return GameBalance.Current.LegendaryEncounterLevel;
            if (Type != MonsterType.AncientGuardian && EncounterLevelOverride > 0 && EncounterLevelOverride <= MonsterGrowth.MaxLevel)
                return EncounterLevelOverride;
            return MonsterGrowth.ClampLevel(authoredLevel);
        }

        public int ResolveAcquiredLevel(int encounterLevel)
        {
            if(AcquiredLevelRule==AcquisitionLevelPolicy.Encounter)return MonsterGrowth.ClampLevel(encounterLevel);
            if(AcquiredLevelRule==AcquisitionLevelPolicy.Fixed)return FixedLevel(AcquiredLevelOverride,"acquisition");
            if(AcquiredLevelRule!=AcquisitionLevelPolicy.Legacy)throw new InvalidOperationException("Unknown acquisition level policy.");
            if(Type==MonsterType.Legendary)return GameBalance.Current.LegendaryAcquiredLevel;
            if(Type==MonsterType.AncientGuardian)return GameBalance.Current.GuardianAcquiredLevel;
            return AcquiredLevelOverride>0?MonsterGrowth.ClampLevel(AcquiredLevelOverride):MonsterGrowth.ClampLevel(encounterLevel);
        }

        public bool HasValidLevelPolicy => EncounterLevelRule>=EncounterLevelPolicy.Legacy&&EncounterLevelRule<=EncounterLevelPolicy.Fixed&&
            AcquiredLevelRule>=AcquisitionLevelPolicy.Legacy&&AcquiredLevelRule<=AcquisitionLevelPolicy.Fixed&&
            // Legacy and follow-the-encounter rules already ignore or clamp an out-of-range override.
            (EncounterLevelRule!=EncounterLevelPolicy.Fixed||EncounterLevelOverride>0&&EncounterLevelOverride<=MonsterGrowth.MaxLevel)&&
            (AcquiredLevelRule!=AcquisitionLevelPolicy.Fixed||AcquiredLevelOverride>0&&AcquiredLevelOverride<=MonsterGrowth.MaxLevel);

        private static int FixedLevel(int level,string kind)
        {
            if(level<1||level>MonsterGrowth.MaxLevel)throw new InvalidOperationException("The fixed "+kind+" level must be between 1 and 100.");
            return level;
        }

        public int GetEvolutionStage(int level)
        {
            if (Type == MonsterType.AncientGuardian) return 5;
            if (LockedEvolutionStage > 0) return Mathf.Clamp(LockedEvolutionStage, 1, 5);
            return MonsterGrowth.EvolutionStageForLevel(level, Mathf.Max(1, EvolutionFront?.Length ?? 0));
        }

        public bool CanUltimateEvolve => (Type == MonsterType.AncientGuardian || LockedEvolutionStage == 0) &&
            EvolutionFront != null && EvolutionFront.Length >= 5 && EvolutionFront[4] != null;

        internal bool CanRestoreWildEvolutionStage(int level, int stage) => HasEvolutionStage(stage) &&
            (stage <= GetEvolutionStage(level) || stage == 5 && MonsterGrowth.LegacyEvolutionStageForLevel(level) == 5);

        public bool HasEvolutionStage(int stage)
        {
            if (stage < 1 || stage > 5) return false;
            if (Type == MonsterType.AncientGuardian || LockedEvolutionStage > 0)
                return stage == GetEvolutionStage(1);
            return stage <= Mathf.Max(1, EvolutionFront?.Length ?? 0);
        }

        /// <summary>Zero retains legacy level-derived presentation; explicit forms never change combat level.</summary>
        public int ResolveEvolutionStage(int level, int stage = 0)
        {
            if (stage == 0) return GetEvolutionStage(level);
            if (!HasEvolutionStage(stage)) throw new ArgumentOutOfRangeException(nameof(stage), "This monster does not support the requested evolution form.");
            return stage;
        }

        public int GetCompanionEvolutionStage(int level) => Type == MonsterType.AncientGuardian
            ? MonsterGrowth.EvolutionStageForLevel(level, Mathf.Max(1, EvolutionFront?.Length ?? 0))
            : GetEvolutionStage(level);

        // Legacy guardians may use Front for their fifth form without an evolution array.
        public bool HasCompanionEvolutionStage(int stage) => Type == MonsterType.AncientGuardian
            ? stage >= 1 && stage <= 5 && (stage == 5 || stage <= Mathf.Max(1, EvolutionFront?.Length ?? 0))
            : HasEvolutionStage(stage);

        /// <summary>Explicit guardian companion forms can grow; zero preserves legacy fifth-form checkpoints.</summary>
        public int ResolveCompanionEvolutionStage(int level, int stage = 0)
        {
            if (stage == 0) return GetEvolutionStage(level);
            if (!HasCompanionEvolutionStage(stage))
                throw new ArgumentOutOfRangeException(nameof(stage), "This companion does not support the requested evolution form.");
            return stage;
        }

        public int RollWildEvolutionStage(int level, int seed, int[] stageWeights = null)
        {
            int maximum = GetEvolutionStage(level);
            if (Type == MonsterType.AncientGuardian || LockedEvolutionStage > 0) return maximum;
            int[] weights = stageWeights != null && stageWeights.Length > 0 ? stageWeights : GameBalance.Current.WildEvolutionStageWeights;
            if (!GameBalance.ValidWildEvolutionWeights(weights))
                throw new InvalidOperationException("Wild evolution weights need five non-negative entries and a positive first-stage weight.");
            int total = 0;
            for (int stage = 1; stage <= maximum; stage++) total += weights[stage - 1];
            int roll = new System.Random(seed).Next(total);
            for (int stage = 1; stage <= maximum; stage++)
            {
                roll -= weights[stage - 1];
                if (roll < 0) return stage;
            }
            return maximum;
        }

        public Sprite GetFrontForLevel(int level) => GetFrontForStage(GetEvolutionStage(level));

        public Sprite GetFrontForStage(int stage)
        {
            int index = ResolveCompanionEvolutionStage(1, stage) - 1;
            return EvolutionFront != null && index < EvolutionFront.Length && EvolutionFront[index] != null ? EvolutionFront[index] : Front;
        }
        public Sprite GetCanonicalForLevel(int level) => GetFrontForLevel(level);
        public Sprite GetCanonicalForStage(int stage) => GetFrontForStage(stage);

        // Keep unadmitted artwork usable until its canonical sprite and metadata arrive together.
        public Sprite GetBackForLevel(int level) => GetBackForStage(GetEvolutionStage(level));

        public Sprite GetBackForStage(int stage)
        {
            int index = ResolveCompanionEvolutionStage(1, stage) - 1;
            if (BattlePresentation != null && index < BattlePresentation.Length && BattlePresentation[index].IsValid)
                return GetCanonicalForStage(stage);
            return EvolutionBack != null && index < EvolutionBack.Length && EvolutionBack[index] != null
                ? EvolutionBack[index] : Back != null ? Back : GetCanonicalForStage(stage);
        }

        public MonsterBattlePresentation GetBattlePresentationForLevel(int level) =>
            GetBattlePresentationForStage(GetEvolutionStage(level));

        public MonsterBattlePresentation GetBattlePresentationForStage(int stage)
        {
            int index = ResolveCompanionEvolutionStage(1, stage) - 1;
            return BattlePresentation != null && index < BattlePresentation.Length && BattlePresentation[index].IsValid
                ? BattlePresentation[index] : MonsterBattlePresentation.Grounded;
        }

        public bool ShouldFlipForLevel(int level, bool faceRight) =>
            (GetBattlePresentationForLevel(level).DefaultFacing == MonsterFacing.Right) != faceRight;

        public bool ShouldFlipForStage(int stage, bool faceRight) =>
            (GetBattlePresentationForStage(stage).DefaultFacing == MonsterFacing.Right) != faceRight;
    }
}
