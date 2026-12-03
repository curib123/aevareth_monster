using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    public enum MapElement { Grass = 0, Water = 1, Fire = 2, Air = 3, Electric = 4, Ice = 5, Light = 6, Dark = 7, Poison = 8, Psychic = 9, Land = 10, Dragonic = 11, Mythic = 12, Metal = 13, Crystal = 14, Wood = 15, Glass = 16, Hybrid = 17, Tech = 18 }
    public enum MonsterKind { Wild = 0, Divine = 1 }
    public enum MonsterFacing { Left = 0, Right = 1 }
    public enum EncounterLevelPolicy { Legacy = 0, Authored = 1, Fixed = 2 }
    public enum AcquisitionLevelPolicy { Legacy = 0, Encounter = 1, Fixed = 2 }

    /// <summary>Authored attachments in canonical sprite coordinates, before horizontal facing.</summary>
    [Serializable]
    public struct MonsterBattlePresentation
    {
        public MonsterFacing DefaultFacing;
        [Tooltip("The standard projectile origin follows the visible silhouette. Custom points use normalized, unflipped sprite coordinates.")]
        public Vector2 CastPoint;
        [Tooltip("The standard impact center follows the visible silhouette. Custom points use normalized, unflipped sprite coordinates.")]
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
        [Tooltip("Display names for the authored evolution forms in stage order, including retained artwork.")]
        public string[] EvolutionNames = Array.Empty<string>();
        [TextArea(2, 4)] public string FamilyDescription;
        public MapElement Element;
        public MonsterKind Kind;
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
        [Header("Evolution bonuses")]
        [Tooltip("Percentage of level-scaled HP gained per additional form.")]
        [Range(0, GameBalance.MaximumFamilyEvolutionBonusPerStage)] public int EvolutionHpPercent;
        [Tooltip("Percentage of level-scaled defence gained per additional form.")]
        [Range(0, GameBalance.MaximumFamilyEvolutionBonusPerStage)] public int EvolutionDefencePercent;
        [Tooltip("Critical chance in percentage points gained per additional form.")]
        [Range(0, GameBalance.MaximumFamilyEvolutionBonusPerStage)] public int EvolutionCriticalPoints;

        public (int HpPercent, int DefencePercent, int CriticalPoints) GetFamilyEvolutionBonus(int stage)
        {
            int growth = Mathf.Clamp(stage, 1, MonsterGrowth.MaxEvolutionStage) - 1;
            const int cap = GameBalance.MaximumFamilyEvolutionBonusPerStage;
            return (growth * Mathf.Clamp(EvolutionHpPercent, 0, cap), growth * Mathf.Clamp(EvolutionDefencePercent, 0, cap),
                growth * Mathf.Clamp(EvolutionCriticalPoints, 0, cap));
        }
        [Header("Acquisition")]
        [Tooltip("Keeps the definition and saved identity for compatibility. Retired families are unavailable in active play.")]
        public bool IsRetired;
        [Tooltip("Legacy retains existing acquisition behaviour. Future reward methods remain inactive until implemented.")]
        public MonsterAcquisitionMethods AcquisitionMethods;
        [Tooltip("Zero uses the existing shop price; positive values can be used by configured acquisitions.")]
        [Min(0)] public int ShopPriceOverride;
        [Tooltip("Currency for ShopPriceOverride. Coins by default.")]
        public Currency ShopPriceCurrency;
        [Tooltip("Zero uses the encounter's configured level.")]
        [Range(0, 100)] public int EncounterLevelOverride;
        [Tooltip("Zero uses the default for the acquisition method.")]
        [Range(0, 100)] public int AcquiredLevelOverride;
        [Tooltip("Legacy preserves existing species rules. Authored follows the encounter; Fixed uses EncounterLevelOverride.")]
        public EncounterLevelPolicy EncounterLevelRule;
        [Tooltip("Legacy preserves existing acquisition rules. Encounter keeps the battle level; Fixed uses AcquiredLevelOverride.")]
        public AcquisitionLevelPolicy AcquiredLevelRule;
        [Tooltip("Zero follows level-based forms.")]
        [Range(0, MonsterGrowth.MaxEvolutionStage)] public int LockedEvolutionStage;

        // Identifies the old boss and secret definitions retained for save compatibility after their artwork was removed.
        public bool IsRemovedFromRoster => IsRetired &&
            (AcquisitionMethods & (MonsterAcquisitionMethods.SecretEncounter | MonsterAcquisitionMethods.GuardianVictory)) != 0;

        public int ResolveEncounterLevel(int authoredLevel)
        {
            if(EncounterLevelRule==EncounterLevelPolicy.Authored)return MonsterGrowth.ClampLevel(authoredLevel);
            if(EncounterLevelRule==EncounterLevelPolicy.Fixed)
                return FixedLevel(EncounterLevelOverride,"encounter");
            if(EncounterLevelRule!=EncounterLevelPolicy.Legacy)throw new InvalidOperationException("Unknown encounter level policy.");
            if (EncounterLevelOverride > 0 && EncounterLevelOverride <= MonsterGrowth.MaxLevel)
                return EncounterLevelOverride;
            return MonsterGrowth.ClampLevel(authoredLevel);
        }

        public int ResolveAcquiredLevel(int encounterLevel)
        {
            if(AcquiredLevelRule==AcquisitionLevelPolicy.Encounter)return MonsterGrowth.ClampLevel(encounterLevel);
            if(AcquiredLevelRule==AcquisitionLevelPolicy.Fixed)return FixedLevel(AcquiredLevelOverride,"acquisition");
            if(AcquiredLevelRule!=AcquisitionLevelPolicy.Legacy)throw new InvalidOperationException("Unknown acquisition level policy.");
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
            if (LockedEvolutionStage > 0) return Mathf.Clamp(LockedEvolutionStage, 1, MonsterGrowth.MaxEvolutionStage);
            return MonsterGrowth.EvolutionStageForLevel(level, Mathf.Max(1, EvolutionFront?.Length ?? 0));
        }

        internal bool CanRestoreWildEvolutionStage(int level, int stage) => HasEvolutionStage(stage) &&
            stage <= GetEvolutionStage(level);

        public bool HasEvolutionStage(int stage)
        {
            if (stage < 1 || stage > MonsterGrowth.MaxEvolutionStage) return false;
            if (LockedEvolutionStage > 0)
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

        public int GetCompanionEvolutionStage(int level) => GetEvolutionStage(level);
        public bool HasCompanionEvolutionStage(int stage) => HasEvolutionStage(stage);
        public int ResolveCompanionEvolutionStage(int level, int stage = 0) => ResolveEvolutionStage(level, stage);

        public string GetFormName(int stage)
        {
            if (EvolutionNames != null && stage >= 1 && stage <= EvolutionNames.Length &&
                !string.IsNullOrWhiteSpace(EvolutionNames[stage - 1])) return EvolutionNames[stage - 1];
            return string.IsNullOrWhiteSpace(DisplayName) ? Id : DisplayName;
        }

        public int RollWildEvolutionStage(int level, int seed, int[] stageWeights = null)
        {
            int maximum = GetEvolutionStage(level);
            if (LockedEvolutionStage > 0) return maximum;
            int[] weights = stageWeights != null && stageWeights.Length > 0 ? stageWeights : GameBalance.Current.WildEvolutionStageWeights;
            if (!GameBalance.ValidWildEvolutionWeights(weights))
                throw new InvalidOperationException("Wild evolution weights need a positive first-stage weight and valid weights for the other stages.");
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
