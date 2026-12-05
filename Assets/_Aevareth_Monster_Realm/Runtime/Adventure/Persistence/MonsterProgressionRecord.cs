using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Read-only presentation receipt. Creating or playing it never awards or saves anything.</summary>
    public sealed class MonsterProgressionRecord
    {
        private readonly MonsterDefinition _monster;
        public string MonsterId { get; }
        public string DisplayName { get; }
        public MapElement Element { get; }
        public int BeforeExperience { get; }
        public int AfterExperience { get; }
        public int EarnedExperience => AfterExperience - BeforeExperience;
        public int BeforeLevel => MonsterGrowth.LevelFromExperience(BeforeExperience);
        public int FinalLevel => MonsterGrowth.LevelFromExperience(AfterExperience);
        public int InitialStage { get; }
        public int FinalStage { get; }
        public int PointsEarned { get; }
        public int FreeStatPoints { get; }
        public MonsterStats BeforeStats { get; }
        public MonsterStats AfterStats { get; }
        public UnityEngine.Sprite BeforePortrait { get; }
        public UnityEngine.Sprite AfterPortrait { get; }
        public IReadOnlyList<ProgressionLevelStep> Levels { get; }
        public IReadOnlyList<ProgressionEvolutionStep> Evolutions { get; }
        public IReadOnlyList<BattleSkill> NewSkills { get; }
        /// <summary>True when a saved receipt resumes after its EXP and level growth were already shown.</summary>
        public bool GrowthPresented { get; private set; }
        public string GetFormName(int stage) => _monster.GetFormName(stage);

        public static MonsterProgressionRecord Create(MonsterDefinition monster, WorldProgress before, WorldProgress after)
        {
            if (before == null || after == null) throw new ArgumentNullException(nameof(before));
            var skills = after.FindSkillUnlocks(monster, before.GetMonsterLevel(monster.Id), before.GetMonsterStats(monster));
            return new MonsterProgressionRecord(monster, before.GetMonsterExperience(monster.Id),
                after.GetMonsterExperience(monster.Id), after.GetAllocation(monster.Id), skills, progress: after);
        }

        internal static MonsterProgressionRecord Restore(MonsterDefinition monster, WorldProgress progress,
            PendingMonsterProgression pending)
        {
            var skills = new List<BattleSkill>();
            foreach (var unlock in pending.skillUnlocks)
            {
                BattleSkill skill = BattleSkills.Find(BattleSkills.MigrateRetiredId(unlock.skillId));
                if (progress.GetSkillUnlockLevel(monster, skill) > 0) skills.Add(skill);
            }
            return new MonsterProgressionRecord(monster, pending.beforeExperience, pending.afterExperience,
                progress.GetAllocation(monster.Id), skills, pending.evolutionStages, progress)
                { GrowthPresented = pending.growthPresented };
        }

        /// <summary>
        /// Removes saved receipt parts that the current catalog can no longer present, such as a skill retired or
        /// moved outside the receipt's level range by an update. Unpresentable parts would otherwise never be
        /// acknowledged and would block the companion's skill changes and release forever.
        /// </summary>
        internal static bool DiscardUnpresentable(MonsterDefinition monster, PendingMonsterProgression pending,
            WorldProgress progress = null)
        {
            int beforeLevel = MonsterGrowth.LevelFromExperience(pending.beforeExperience);
            int afterLevel = MonsterGrowth.LevelFromExperience(pending.afterExperience);
            var instanceSkills = progress?.GetInstanceSkillUnlocks(monster.Id);
            bool changed = false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = pending.skillUnlocks.Count - 1; i >= 0; i--)
            {
                var unlock = pending.skillUnlocks[i];
                string mapped = BattleSkills.MigrateRetiredId(unlock.skillId);
                BattleSkill skill = BattleSkills.Find(mapped);
                int unlockLevel = SkillLearning.UnlockLevel(monster, skill, instanceSkills);
                if (unlockLevel > beforeLevel && unlockLevel <= afterLevel && seen.Add(mapped))
                {
                    if (unlock.skillId != mapped)
                    {
                        unlock.skillId = mapped;
                        pending.skillUnlocks[i] = unlock;
                        changed = true;
                    }
                    continue;
                }
                pending.skillUnlocks.RemoveAt(i);
                changed = true;
            }
            changed |= pending.evolutionStages.RemoveAll(stage =>
            {
                if (pending.IsCappedEvolution(MonsterGrowth.MaxExperience))
                    return monster.LockedEvolutionStage > 0 || !monster.HasEvolutionStage(stage) || StageForLevel(afterLevel) != stage;
                if (NeedsLegacyEvolutionHistory(monster, progress, stage, beforeLevel, afterLevel)) return false;
                for (int level = beforeLevel + 1; level <= afterLevel; level++)
                    if (StageForLevel(level) == stage && StageForLevel(level - 1) < stage) return false;
                return true;
            }) > 0;
            return changed;

            int StageForLevel(int level) => progress?.GetMonsterStage(monster, level) ?? monster.GetEvolutionStage(level);
        }

        // Migrated saves anchor the earned form at their current level. That anchor must not
        // flatten the earlier transition in a receipt written under the legacy thresholds.
        private static bool NeedsLegacyEvolutionHistory(MonsterDefinition monster, WorldProgress progress,
            int stage, int beforeLevel, int afterLevel) =>
            progress != null && monster.LockedEvolutionStage == 0 &&
            progress.GetMonsterStage(monster, beforeLevel) >= stage &&
            MonsterGrowth.LegacyEvolutionStageForLevel(beforeLevel) < stage &&
            MonsterGrowth.LegacyEvolutionStageForLevel(afterLevel) >= stage;

        /// <summary>Read-only authoring sample using exactly the same thresholds and stats as saved receipts.</summary>
        public static MonsterProgressionRecord Preview(MonsterDefinition monster, int before, int after) =>
            new MonsterProgressionRecord(monster, before, after, default, PreviewSkills(monster, before, after));

        private static List<BattleSkill> PreviewSkills(MonsterDefinition monster, int before, int after)
        {
            // Preview receipts need one representative reveal even when a scratch definition has no authored learnset.
            // Saved receipts use Create() and remain strictly driven by the persisted before/after skill ids.
            int beforeLevel = MonsterGrowth.LevelFromExperience(before), afterLevel = MonsterGrowth.LevelFromExperience(after);
            MonsterStats beforeStats = MonsterStats.For(monster, beforeLevel), afterStats = MonsterStats.For(monster, afterLevel);
            foreach (BattleSkill skill in SkillLearning.Progression(monster))
                if (SkillLearning.Eligible(skill, monster, afterLevel, afterStats) &&
                    !SkillLearning.Eligible(skill, monster, beforeLevel, beforeStats))
                    return new List<BattleSkill> { skill };
            if (BattleSkills.NativeLearnset(monster.Element).Count > 0)
                return new List<BattleSkill> { BattleSkills.NativeLearnset(monster.Element)[0] };
            return BattleSkills.All.Count > 0 ? new List<BattleSkill> { BattleSkills.All[0] } : new List<BattleSkill>();
        }

        private MonsterProgressionRecord(MonsterDefinition monster, int before, int after,
            StatAllocation allocation, List<BattleSkill> skills, List<int> pendingStages = null,
            WorldProgress progress = null)
        {
            if (monster == null) throw new ArgumentNullException(nameof(monster));
            _monster = monster;
            BeforeExperience = Math.Max(0, Math.Min(MonsterGrowth.MaxExperience, before));
            AfterExperience = Math.Max(BeforeExperience, Math.Min(MonsterGrowth.MaxExperience, after));
            MonsterId = monster.Id; DisplayName = monster.DisplayName; Element = monster.Element;
            bool needsLegacyHistory = pendingStages != null && pendingStages.Exists(stage =>
                NeedsLegacyEvolutionHistory(monster, progress, stage, BeforeLevel, FinalLevel));
            bool cappedEvolution = BeforeExperience == MonsterGrowth.MaxExperience && pendingStages?.Count == 1;
            FinalStage = StageForLevel(FinalLevel);
            InitialStage = cappedEvolution ? pendingStages[0] - 1 : StageForLevel(BeforeLevel);
            BeforePortrait = monster.GetFrontForStage(InitialStage); AfterPortrait = monster.GetFrontForStage(FinalStage);
            BeforeStats = MonsterStats.For(monster, BeforeLevel, allocation, InitialStage);
            AfterStats = MonsterStats.For(monster, FinalLevel, allocation, FinalStage);
            int forms = Math.Max(1, monster.EvolutionFront?.Length ?? 1);
            PointsEarned = MonsterGrowth.PointBudget(FinalLevel, forms) - MonsterGrowth.PointBudget(BeforeLevel, forms);
            FreeStatPoints = Math.Max(0, MonsterGrowth.PointBudget(FinalLevel, forms) - allocation.Total);
            NewSkills = skills.AsReadOnly();
            var levels = new List<ProgressionLevelStep>();
            var evolutions = new List<ProgressionEvolutionStep>();
            var instanceSkills = progress?.GetInstanceSkillUnlocks(monster.Id);
            if (cappedEvolution)
                evolutions.Add(new ProgressionEvolutionStep(InitialStage, FinalStage, FinalLevel, BeforePortrait,
                    AfterPortrait, BeforeStats, AfterStats));
            var notified = new HashSet<string>(StringComparer.Ordinal);
            for (int level = BeforeLevel + 1; level <= FinalLevel; level++)
            {
                var unlocked = new List<BattleSkill>();
                int stage = StageForLevel(level), beforeStage = StageForLevel(level - 1);
                MonsterStats stats = MonsterStats.For(monster, level, allocation, stage);
                MonsterStats beforeStats = MonsterStats.For(monster, level - 1, allocation, beforeStage);
                MonsterStats leveledStats = stage == beforeStage ? stats : MonsterStats.For(monster, level, allocation, beforeStage);
                foreach (BattleSkill skill in skills)
                    if (!notified.Contains(skill.Id) && SkillLearning.Eligible(skill, monster, level, stats, instanceSkills: instanceSkills))
                    { unlocked.Add(skill); notified.Add(skill.Id); }
                int points = MonsterGrowth.PointBudget(level, forms) - MonsterGrowth.PointBudget(level - 1, forms);
                levels.Add(new ProgressionLevelStep(level - 1, level, beforeStats,
                    leveledStats, points, unlocked.AsReadOnly()));
                if (stage > beforeStage && (pendingStages == null || pendingStages.Contains(stage)))
                    evolutions.Add(new ProgressionEvolutionStep(beforeStage, stage, level, monster.GetFrontForStage(beforeStage),
                        monster.GetFrontForStage(stage), leveledStats, stats));
            }
            Levels = levels.AsReadOnly(); Evolutions = evolutions.AsReadOnly();

            int StageForLevel(int level)
            {
                int stage = progress?.GetMonsterStage(monster, level) ?? monster.GetEvolutionStage(level);
                return needsLegacyHistory ? Math.Min(stage, MonsterGrowth.LegacyEvolutionStageForLevel(level)) : stage;
            }
        }
    }

    [Serializable]
    internal struct PendingSkillUnlock
    {
        public string skillId;
        public int slot;
        public bool revealed;
    }

    [Serializable]
    internal sealed class PendingMonsterProgression
    {
        public string monsterId;
        public int beforeExperience, afterExperience;
        public List<int> evolutionStages = new List<int>();
        public List<PendingSkillUnlock> skillUnlocks = new List<PendingSkillUnlock>();
        /// <summary>Set once any part was acknowledged, so a resumed receipt skips the EXP and level fanfare.</summary>
        public bool growthPresented;
        public bool IsEmpty => evolutionStages.Count == 0 && skillUnlocks.Count == 0;

        internal bool IsCappedEvolution(int maximumExperience) => beforeExperience == maximumExperience &&
            afterExperience == maximumExperience && growthPresented && evolutionStages?.Count == 1 && skillUnlocks?.Count == 0;

        public PendingMonsterProgression Copy() => new PendingMonsterProgression
        {
            monsterId = monsterId,
            beforeExperience = beforeExperience,
            afterExperience = afterExperience,
            evolutionStages = new List<int>(evolutionStages),
            skillUnlocks = new List<PendingSkillUnlock>(skillUnlocks),
            growthPresented = growthPresented
        };

        public int SkillIndex(string id) => skillUnlocks.FindIndex(unlock => unlock.skillId == id);
    }

    public sealed class ProgressionLevelStep
    {
        public int BeforeLevel { get; }
        public int Level { get; }
        public MonsterStats BeforeStats { get; }
        public MonsterStats AfterStats { get; }
        public int PointsEarned { get; }
        public IReadOnlyList<BattleSkill> NewSkills { get; }
        internal ProgressionLevelStep(int before, int level, MonsterStats oldStats, MonsterStats stats,
            int points, IReadOnlyList<BattleSkill> skills)
        { BeforeLevel=before; Level=level; BeforeStats=oldStats; AfterStats=stats; PointsEarned=points; NewSkills=skills; }
    }

    public sealed class ProgressionEvolutionStep
    {
        public int BeforeStage { get; }
        public int Stage { get; }
        public int Level { get; }
        public UnityEngine.Sprite BeforePortrait { get; }
        public UnityEngine.Sprite AfterPortrait { get; }
        public MonsterStats BeforeStats { get; }
        public MonsterStats AfterStats { get; }
        internal ProgressionEvolutionStep(int before, int stage, int level, UnityEngine.Sprite oldArt,
            UnityEngine.Sprite art, MonsterStats oldStats, MonsterStats stats)
        { BeforeStage=before; Stage=stage; Level=level; BeforePortrait=oldArt; AfterPortrait=art; BeforeStats=oldStats; AfterStats=stats; }
    }
}
