using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>A deterministic authored trainer opponent and its battle configuration.</summary>
    public sealed class BattleEnemyMember
    {
        public MonsterDefinition Definition { get; }
        public int Level { get; }
        public int Stage { get; }
        public MonsterStats Stats { get; }
        public int SkillSeed { get; }
        public EnemyStrategy Strategy { get; }
        public int DifficultyTier { get; }
        public IReadOnlyList<BattleSkill> Skills { get; }
        public BattleEnemyMember(MonsterDefinition definition, int level, MonsterStats stats, int skillSeed,
            EnemyStrategy strategy = EnemyStrategy.Balanced, int difficultyTier = 0, IReadOnlyList<BattleSkill> skills = null, int stage = 0)
        { Definition = definition; Level = level; Stage = definition != null ? definition.ResolveEvolutionStage(level, stage) : 0;
            Stats = stats; SkillSeed = skillSeed; Strategy = strategy; DifficultyTier = difficultyTier; Skills = skills; }
    }

    public readonly struct BattleEnemyMemberView
    {
        public MonsterDefinition Definition { get; }
        public int Level { get; }
        public int Stage { get; }
        public int Hp { get; }
        public int MaxHp { get; }
        public int DifficultyTier { get; }
        public bool IsActive { get; }
        public bool IsDefeated => Hp <= 0;
        internal BattleEnemyMemberView(MonsterDefinition definition, int level, int hp, int maxHp, int difficultyTier, bool active, int stage)
        { Definition = definition; Level = level; Stage = stage; Hp = hp; MaxHp = maxHp; DifficultyTier = difficultyTier; IsActive = active; }
    }

    public sealed partial class BattleState
    {
        private sealed class EnemyFighter
        {
            internal MonsterDefinition Definition;
            internal int Level, Stage, SkillSeed, DifficultyTier;
            internal EnemyStrategy Strategy;
            internal float CaptureResistance;
            internal Fighter Fighter;
            internal IReadOnlyList<BattleSkill> Skills;
            internal Dictionary<string, int> Uses;
            internal EnemyFighter Copy() => new EnemyFighter { Definition=Definition,Level=Level,Stage=Stage,SkillSeed=SkillSeed,
                DifficultyTier=DifficultyTier,Strategy=Strategy,CaptureResistance=CaptureResistance,
                Fighter=CopyFighter(Fighter),Skills=Skills,Uses=new Dictionary<string,int>(Uses,StringComparer.Ordinal) };
        }

        private List<EnemyFighter> _enemyTeam;
        private int _lastEnemyPoisonOwnerIndex = -1;
        public int ActiveEnemyIndex { get; private set; }
        public int EnemyTeamCount => _enemyTeam != null ? _enemyTeam.Count : 1;
        public MonsterDefinition EnemyMonster => _enemyDefinition;
        public bool LastEnemyReplaced { get; private set; }
        public string LastDefeatedEnemy { get; private set; } = string.Empty;

        public BattleEnemyMemberView GetEnemyTeamMember(int index)
        {
            if(index<0||index>=EnemyTeamCount)throw new ArgumentOutOfRangeException(nameof(index));
            if (_enemyTeam == null) return new BattleEnemyMemberView(_enemyDefinition, EnemyLevel, EnemyHp, EnemyMaxHp, DifficultyTier, true, EnemyStage);
            var slot = _enemyTeam[index];
            return new BattleEnemyMemberView(slot.Definition, slot.Level, slot.Fighter.Hp, slot.Fighter.Stats.MaxHp, slot.DifficultyTier, index == ActiveEnemyIndex, slot.Stage);
        }

        /// <summary>Configures a fixed trainer team before any turns; the first opponent is the existing enemy.</summary>
        public void ConfigureTrainerTeam(IReadOnlyList<BattleEnemyMember> members)
        {
            if(!_isTrainer||_enemyTeam!=null||_playerParty==null||IsOver||TurnNumber!=0)
                throw new InvalidOperationException("Configure the player party before the trainer battle begins.");
            if(members==null||members.Count<1||members.Count>4)throw new ArgumentException("A trainer needs one to four opponents.",nameof(members));
            var slots=new List<EnemyFighter>(members.Count);
            for(int i=0;i<members.Count;i++)
            {
                var member=members[i];
                if(member==null||member.Definition==null||string.IsNullOrEmpty(member.Definition.Id)||member.Level<1||member.Level>100||
                    !ValidPartyStats(member.Stats)||member.SkillSeed<0||member.DifficultyTier<0||member.DifficultyTier>5||!Enum.IsDefined(typeof(EnemyStrategy),member.Strategy))
                    throw new ArgumentException("The trainer team contains an invalid opponent.",nameof(members));
                ValidateMonster(member.Definition,nameof(members));
                if(i==0)
                {
                    if(member.Definition.Id!=_enemyDefinition.Id||member.Level!=EnemyLevel||member.Stage!=EnemyStage||member.SkillSeed!=EnemySkillSeed||
                        member.Strategy!=Strategy||member.DifficultyTier!=DifficultyTier||member.Stats.MaxHp!=_enemy.Stats.MaxHp||
                        member.Stats.Offence!=_enemy.Stats.Offence||member.Stats.Defence!=_enemy.Stats.Defence||member.Stats.CriticalChance!=_enemy.Stats.CriticalChance)
                        throw new ArgumentException("The first trainer opponent must match the current encounter.",nameof(members));
                    if (member.Skills != null && !member.Skills.SequenceEqual(_enemySkills))
                        throw new ArgumentException("The first trainer opponent's moves must match the current encounter.", nameof(members));
                    slots.Add(new EnemyFighter{Definition=_enemyDefinition,Level=EnemyLevel,Stage=EnemyStage,SkillSeed=EnemySkillSeed,Strategy=Strategy,
                        DifficultyTier=DifficultyTier,CaptureResistance=CaptureResistance,Fighter=_enemy,
                        Skills=_enemySkills,Uses=_enemyUses});
                    continue;
                }
                var fighter=new Fighter(member.Definition,member.Stats,_rules,member.Stage);
                var source = member.Skills ?? EnemyLoadouts.For(member.Definition, member.Level, member.Stats,
                    member.SkillSeed, member.Strategy, _rules.useUtilityTactics ? member.DifficultyTier : 0);
                var skills=new List<BattleSkill>();var ids=new HashSet<string>(StringComparer.Ordinal);
                foreach(var skill in source)
                {
                    if(!SkillLearning.Eligible(skill,member.Definition,member.Level,member.Stats)||!ids.Add(skill.Id))
                        throw new ArgumentException("The trainer team has invalid moves.",nameof(members));
                    skills.Add(skill);
                }
                if(skills.Count==0||skills.Count>4)throw new ArgumentException("Each trainer opponent needs one to four equipped moves.",nameof(members));
                var uses=new Dictionary<string,int>(StringComparer.Ordinal);
                foreach(var skill in skills)uses.Add(skill.Id,skill.MaxUses);
                slots.Add(new EnemyFighter{Definition=member.Definition,Level=member.Level,Stage=member.Stage,SkillSeed=member.SkillSeed,Strategy=member.Strategy,
                    DifficultyTier=member.DifficultyTier,CaptureResistance=1f,
                    Fighter=fighter,Skills=skills.AsReadOnly(),Uses=uses});
            }
            _enemyTeam=slots;ActiveEnemyIndex=0;
        }

        private bool AdvanceEnemyTeam()
        {
            if(_enemyTeam==null||ActiveEnemyIndex+1>=_enemyTeam.Count)return false;
            LastDefeatedEnemy=_enemy.Name;LastEnemyReplaced=true;
            ActivateEnemyFighter(ActiveEnemyIndex+1);
            _enemyPoisonOwnerIndex=-1;
            LastMessage+=" "+LastDefeatedEnemy+" was defeated. The trainer sent out "+_enemy.Name+".";
            PlanEnemyIntent();
            return true;
        }

        private void ActivateEnemyFighter(int index)
        {
            var slot=_enemyTeam[index];ActiveEnemyIndex=index;_enemyDefinition=slot.Definition;EnemyLevel=slot.Level;EnemyStage=slot.Stage;EnemySkillSeed=slot.SkillSeed;
            Strategy=slot.Strategy;DifficultyTier=slot.DifficultyTier;CaptureResistance=slot.CaptureResistance;
            _enemy=slot.Fighter;_enemySkills=slot.Skills;_enemyUses=slot.Uses;
        }
    }
}
