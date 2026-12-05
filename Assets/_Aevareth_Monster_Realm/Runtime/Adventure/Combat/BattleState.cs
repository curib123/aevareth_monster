using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Seeded, complete turn resolution. Effects and views only observe its snapshots.</summary>
    public sealed partial class BattleState
    {
        private const int MaximumEnergy = 60;
        private Fighter _player;
        private Fighter _enemy;
        private MonsterDefinition _playerDefinition;
        private MonsterDefinition _enemyDefinition;
        private readonly bool _isTrainer;
        private readonly bool _inventoryCaptureOnly;
        private readonly CombatRuleSnapshot _rules;
        private BattleRandom _random;
        private IReadOnlyList<BattleSkill> _enemySkills;
        private Dictionary<string,int> _playerUses=new Dictionary<string,int>(StringComparer.Ordinal);
        private Dictionary<string,int> _enemyUses=new Dictionary<string,int>(StringComparer.Ordinal);

        public int PlayerHp => _player.Hp;
        public int EnemyHp => _enemy.Hp;
        public int PlayerMaxHp => _player.Stats.MaxHp;
        public int EnemyMaxHp => _enemy.Stats.MaxHp;
        public int PlayerLevel { get; private set; }
        public int EnemyLevel { get; private set; }
        public int PlayerStage { get; private set; }
        public int EnemyStage { get; private set; }
        public int EnemySkillSeed { get; private set; }
        internal IReadOnlyList<InstanceSkillUnlock> EnemyInstanceSkillUnlocks { get; }
        public EnemyStrategy Strategy { get; private set; }
        public int DifficultyTier { get; private set; }
        public float CaptureResistance { get; private set; }
        public int DivineCaptureFailures { get; private set; }
        internal int? DivinePrismMissesUntilGuarantee => _rules.version >= 4 && _rules.divineCaptureProtection &&
            _enemyDefinition.Kind == MonsterKind.Divine
                ? Math.Max(0, GameBalance.DivineCaptureGuaranteeFailures - DivineCaptureFailures) : (int?)null;
        internal bool MeetsDivinePrismGuaranteeHealth => PrismRules.MeetsDivineGuaranteeHealth(EnemyHp, EnemyMaxHp);
        public EndlessChallengeKind Challenge { get; private set; }
        internal void SetEndlessChallenge(EndlessChallengeKind challenge)
        {
            Challenge=challenge;
            if(challenge!=EndlessChallengeKind.None)LastMessage+="\n"+EndlessChallenge.Description(challenge);
        }
        internal void SetDivineCaptureFailures(int failures) => DivineCaptureFailures =
            Math.Max(0,Math.Min(WorldProgress.MaximumDivineCaptureFailures,failures));
        private bool IsRemovedOpponent => _enemyDefinition != null && _enemyDefinition.IsRetired;
        public double PrismChance(MapElement prism) => IsOver || NeedsPlayerReplacement || _isTrainer || IsRemovedOpponent ? 0 :
            PrismRules.Evaluate(prism, EnemyElement, EnemyHp, EnemyMaxHp, CaptureResistance, _rules,
                _enemyDefinition.Kind == MonsterKind.Divine,DivineCaptureFailures);
        public IReadOnlyList<BattleSkill> EnemySkills => _enemySkills;
        public int PlayerAttack => Offence(_player);
        public int EnemyAttack => Offence(_enemy);
        public int PlayerDefence => Defence(_player);
        public int EnemyDefence => Defence(_enemy);
        public float PlayerCriticalChance => CriticalChance(_player);
        public float EnemyCriticalChance => CriticalChance(_enemy);
        public IReadOnlyList<BattleSkill> Skills { get; private set; }
        public MapElement PlayerElement => _player.Element;
        public MapElement EnemyElement => _enemy.Element;
        public int PlayerEnergy => _player.Energy;
        public int EnemyEnergy => _enemy.Energy;
        public int PlayerMaxEnergy => MaximumEnergy;
        public int EnemyMaxEnergy => MaximumEnergy;
        public int PlayerShield => _player.Shield;
        public int EnemyShield => _enemy.Shield;
        public int PlayerShieldTurns => _player.ShieldHits > 0 ? 0 : _player.ShieldTurns;
        public int EnemyShieldTurns => _enemy.ShieldHits > 0 ? 0 : _enemy.ShieldTurns;
        public int PlayerShieldHits => _player.ShieldHits;
        public int EnemyShieldHits => _enemy.ShieldHits;
        public string PlayerStatusSummary => StatusSummary(_player);
        public string EnemyStatusSummary => StatusSummary(_enemy);
        public float SkillEffectiveness => _rules.Effectiveness(PlayerElement, EnemyElement) / 100f;
        public double CaptureChance => _isTrainer || IsOver || IsRemovedOpponent || EnemyHp <= 0 ?
            0 : _rules.version >= 3 && _enemyDefinition.Kind == MonsterKind.Divine ?
            PrismRules.ProtectedDivineChance(EnemyHp, EnemyMaxHp, false, _rules.divineCaptureProtection ? DivineCaptureFailures : 0) :
            0.2 + 0.65 * (1.0 - (double)EnemyHp / EnemyMaxHp);
        public bool IsOver { get; private set; }
        public bool Victory { get; private set; }
        public bool Captured { get; private set; }
        public string LastMessage { get; private set; }
        public int TurnNumber { get; private set; }
        public string EnemyIntent { get; private set; }
        public BattleSkill EnemyIntentSkill { get; private set; }
        public BattleSkill LastPlayerSkill { get; private set; }
        public BattleSkill LastEnemySkill { get; private set; }
        public bool LastEnemyActed { get; private set; }
        public bool LastPlayerCritical { get; private set; }
        public bool LastEnemyCritical { get; private set; }
        public int LastPlayerDamage { get; private set; }
        public int LastEnemyDamage { get; private set; }
        public int LastPlayerShieldAbsorbed { get; private set; }
        public int LastEnemyShieldAbsorbed { get; private set; }
        public int LastPlayerHealing { get; private set; }
        public int LastEnemyHealing { get; private set; }
        public int LastPlayerPoisonDamage { get; private set; }
        public int LastEnemyPoisonDamage { get; private set; }
        public int PlayerHpAfterPlayerAction { get; private set; }
        public int EnemyHpAfterPlayerAction { get; private set; }

        public BattleState(MonsterDefinition player, MonsterDefinition enemy, bool isTrainer, int seed)
            : this(player, enemy, isTrainer, seed, 1, 1) { }

        public BattleState(MonsterDefinition player, MonsterDefinition enemy, bool isTrainer, int seed,
            int playerLevel, int enemyLevel, int? currentHp = null, MonsterStats? playerStats = null,
            IReadOnlyList<BattleSkill> equippedSkills = null, IReadOnlyDictionary<string,int> remainingUses = null, int? enemySkillSeed = null,
            MonsterStats? enemyStats=null,EnemyStrategy strategy=EnemyStrategy.Balanced,int difficultyTier=0,float captureResistance=1,CombatRuleSnapshot combatRules=null,bool inventoryCaptureOnly=false,IReadOnlyList<BattleSkill> enemyEquipment=null,
            int playerStage=0,int enemyStage=0,IReadOnlyList<InstanceSkillUnlock> playerInstanceSkills=null,
            IReadOnlyList<InstanceSkillUnlock> enemyInstanceSkills=null)
            :this(player,enemy,isTrainer,seed,playerLevel,enemyLevel,currentHp,playerStats,equippedSkills,remainingUses,enemySkillSeed,enemyStats,strategy,difficultyTier,captureResistance,combatRules,inventoryCaptureOnly,enemyEquipment,false,false,playerStage,enemyStage,playerInstanceSkills,enemyInstanceSkills) { }

        private BattleState(MonsterDefinition player,MonsterDefinition enemy,bool isTrainer,int seed,int playerLevel,int enemyLevel,
            int? currentHp,MonsterStats? playerStats,IReadOnlyList<BattleSkill> equippedSkills,IReadOnlyDictionary<string,int> remainingUses,int? enemySkillSeed,
            MonsterStats? enemyStats,EnemyStrategy strategy,int difficultyTier,float captureResistance,CombatRuleSnapshot combatRules,bool inventoryCaptureOnly,IReadOnlyList<BattleSkill> enemyEquipment,bool trustedCheckpoint,bool labEquipment=false,
            int playerStage=0,int enemyStage=0,IReadOnlyList<InstanceSkillUnlock> playerInstanceSkills=null,
            IReadOnlyList<InstanceSkillUnlock> enemyInstanceSkills=null)
        {
            ValidateMonster(player, nameof(player));
            ValidateMonster(enemy, nameof(enemy));
            _isTrainer = isTrainer;_inventoryCaptureOnly=inventoryCaptureOnly;
            _rules=(combatRules??CombatRuleSnapshot.From(GameBalance.Current)).Copy();if(!_rules.IsValid)throw new ArgumentException("Battle rules are invalid.",nameof(combatRules));
            _random = new BattleRandom(seed);
            _playerDefinition = player;
            _enemyDefinition = enemy;
            PlayerLevel = MonsterGrowth.ClampLevel(playerLevel);
            EnemyLevel = MonsterGrowth.ClampLevel(enemyLevel);
            PlayerStage = player.ResolveCompanionEvolutionStage(PlayerLevel, playerStage);
            EnemyStage = enemy.ResolveEvolutionStage(EnemyLevel, enemyStage);
            if (!isTrainer && !trustedCheckpoint && EnemyStage > enemy.GetEvolutionStage(EnemyLevel))
                throw new ArgumentOutOfRangeException(nameof(enemyStage), "A wild form must be eligible at its encounter level.");
            _player = new Fighter(player, playerStats ?? MonsterStats.For(player, PlayerLevel, stage: PlayerStage),_rules,PlayerStage);
            Strategy=strategy;DifficultyTier=Math.Max(0,Math.Min(5,difficultyTier));
            CaptureResistance=float.IsNaN(captureResistance)||float.IsInfinity(captureResistance)?1:Math.Max(0,Math.Min(3,captureResistance));
            _enemy = new Fighter(enemy, enemyStats??MonsterStats.For(enemy,EnemyLevel, stage: EnemyStage),_rules,EnemyStage);
            if (_player.Stats.MaxHp <= 0 || _player.Stats.Offence <= 0)
                throw new ArgumentException("Battle stats need positive health and offence.", nameof(playerStats));
            if (enemyInstanceSkills != null)
            {
                if (isTrainer) throw new ArgumentException("Trainer moves must follow their authored loadout.", nameof(enemyInstanceSkills));
                EnemyInstanceSkillUnlocks = new List<InstanceSkillUnlock>(enemyInstanceSkills).AsReadOnly();
            }
            if (currentHp.HasValue)
            {
                if (currentHp.Value <= 0 || currentHp.Value > PlayerMaxHp)
                    throw new ArgumentOutOfRangeException(nameof(currentHp), "A battle companion needs positive current HP.");
                _player.Hp = currentHp.Value;
            }
            Skills = labEquipment ? LabEquipment(equippedSkills) :
                ValidateEquipment(equippedSkills ?? DefaultEquipment(player, PlayerLevel, _player.Stats, playerInstanceSkills),
                    PlayerLevel, player, _player.Stats, playerInstanceSkills);
            var enemySkills = new List<BattleSkill>();
            EnemySkillSeed = enemySkillSeed ?? SkillLearning.Seed(seed, enemy.Id);
            IReadOnlyList<BattleSkill> available = enemyEquipment ?? EnemyLoadouts.For(enemy, EnemyLevel, _enemy.Stats,
                EnemySkillSeed, Strategy, _rules.useUtilityTactics ? DifficultyTier : 0, EnemyInstanceSkillUnlocks);
            if(available.Count==0||available.Count>4)throw new ArgumentException("An opponent needs one to four equipped moves.",nameof(enemyEquipment));
            var enemyIds=new HashSet<string>(StringComparer.Ordinal);
            foreach(var move in available)
            {
                if (move == null || (!labEquipment && !SkillLearning.Eligible(move, enemy, EnemyLevel, _enemy.Stats, instanceSkills: EnemyInstanceSkillUnlocks)) ||
                    !enemyIds.Add(move.Id))
                    throw new ArgumentException("Enemy equipment contains locked, unknown or duplicate moves.", nameof(enemyEquipment));
                enemySkills.Add(move);
            }
            _enemySkills = enemySkills.AsReadOnly();
            foreach (BattleSkill skill in Skills)
            {
                int uses=remainingUses!=null && remainingUses.TryGetValue(skill.Id,out int saved) ? saved : skill.MaxUses;
                if(uses<0 || uses>skill.MaxUses) throw new ArgumentOutOfRangeException(nameof(remainingUses));
                _playerUses.Add(skill.Id,uses);
            }
            foreach (BattleSkill skill in _enemySkills) _enemyUses.Add(skill.Id,skill.MaxUses);
            SnapshotPlayerPhase();
            LastMessage = _enemy.Name + " is ready!";
            PlanEnemyIntent();
        }

        public void Attack(bool special)
        {
            if (special) { TryUseSkill(1); return; }
            if (IsOver || NeedsPlayerReplacement) return;
            int actor = ActivePlayerIndex;
            BeginTurn();
            _player.Energy = Math.Min(MaximumEnergy, _player.Energy + 15);
            LastMessage = _player.Name + " attacked!";
            ResolveMove(_player, _enemy, null, true);
            CompleteTurn();
            RecordPartyOutcome(actor, true, 0);
        }

        public bool CanUseSkill(int index) => !IsOver && !NeedsPlayerReplacement && index >= 0 && index < Skills.Count &&
            GetSkillUses(index) > 0;

        public int GetSkillUses(int index) => index>=0 && index<Skills.Count ? _playerUses[Skills[index].Id] : 0;

        public int GetStatusTurns(bool enemy, StatusKind status)
        {
            Fighter fighter = enemy ? _enemy : _player;
            return status == StatusKind.None || (int)status < 0 || (int)status >= fighter.StatusTurns.Length || fighter.StatusHits[(int)status] > 0 ?
                0 : fighter.StatusTurns[(int)status];
        }

        public int GetStatusHits(bool enemy, StatusKind status)
        {
            Fighter fighter = enemy ? _enemy : _player;
            return status == StatusKind.None || (int)status < 0 || (int)status >= fighter.StatusHits.Length ? 0 : fighter.StatusHits[(int)status];
        }

        public bool TryUseSkill(int index)
        {
            if (IsOver || NeedsPlayerReplacement || index < 0 || index >= Skills.Count) return false;
            BattleSkill skill = Skills[index];
            if(GetSkillUses(index)<=0)
            {
                LastMessage=skill.DisplayName+" has no uses left. Choose another learned move.";
                return false;
            }
            int actor = ActivePlayerIndex;
            int oldShield = _player.Shield;
            ElementalCondition oldCondition = _enemy.Condition;
            int oldStatus = skill.Status == StatusKind.None ? 0 :
                (skill.Status >= StatusKind.Weaken ? _enemy : _player).StatusTurns[(int)skill.Status];
            BeginTurn();
            LastPlayerSkill = skill;
            _playerUses[skill.Id]--;
            LastMessage = _player.Name + " used " + skill.DisplayName + ".";
            ResolveMove(_player, _enemy, skill, true);
            bool newCondition = skill.Effects != null && skill.Effects.Applies != ElementalCondition.None &&
                _enemy.Condition == skill.Effects.Applies && oldCondition != _enemy.Condition;
            int support = skill.Kind == SkillKind.Shield && _player.Shield > oldShield ? 1 :
                skill.AppliesBuff && oldStatus == 0 && _player.StatusTurns[(int)skill.Status] > 0 ? 2 :
                (skill.Status >= StatusKind.Weaken && oldStatus == 0 && _enemy.StatusTurns[(int)skill.Status] > 0 || newCondition) ? 4 : 0;
            if(skill.Status == StatusKind.Poison && LastPlayerDebuffApplied == true &&
                _enemy.StatusTurns[(int)StatusKind.Poison] > 0)
                _enemyPoisonOwnerIndex = actor;
            CompleteTurn();
            RecordPartyOutcome(actor, true, support);
            return true;
        }

        public int PreviewSkillDamage(int index) => index >= 0 && index < Skills.Count &&
            IsDamaging(Skills[index]) ? Damage(_player, _enemy, Skills[index], false) : 0;

        public bool TryCapture()
        {
            if(_inventoryCaptureOnly){LastMessage="Choose an elemental Prism from your inventory.";return false;}
            if (IsOver || NeedsPlayerReplacement) return false;
            if (_isTrainer)
            {
                LastMessage = "A trainer's companion cannot be captured.";
                return false;
            }
            if (IsRemovedOpponent)
            {
                LastMessage = "This companion is unavailable.";
                return false;
            }
            if (EnemyHp <= 0)
            {
                LastMessage = "Only a living monster can be captured.";
                return false;
            }
            double chance = CaptureChance;
            int actor = ActivePlayerIndex;
            bool captured = ResolveCapture(chance);
            RecordPartyOutcome(actor, false, 0);
            RecordSuccessfulCapture(actor);
            return captured;
        }

        private bool ResolveCapture(double chance)
        {
            BeginTurn();
            if (_random.NextDouble() < chance)
            {
                Captured = Victory = true;
                LastMessage = _enemy.Name + " joined your collection!";
                SnapshotPlayerPhase();
                FinishBattle();
                return true;
            }
            LastMessage = _enemy.Name + " escaped the capture!";
            CompleteTurn();
            return false;
        }

        public void Retreat()
        {
            if (IsOver || NeedsPlayerReplacement) return;
            ClearLastTurn();
            LastMessage = "You retreated safely.";
            SnapshotPlayerPhase();
            FinishBattle();
        }

        private void BeginTurn()
        {
            ClearLastTurn();
            TurnNumber++;
        }

        private void ClearLastTurn()
        {
            LastPlayerSkill = LastEnemySkill = null;
            LastEnemyReplaced = false; LastDefeatedEnemy = string.Empty; _lastEnemyPoisonOwnerIndex = -1;
            LastEnemyActed = LastPlayerCritical = LastEnemyCritical = false;
            LastPlayerDamage = LastEnemyDamage = LastPlayerShieldAbsorbed = LastEnemyShieldAbsorbed = 0;
            LastPlayerHealing = LastEnemyHealing = LastPlayerPoisonDamage = LastEnemyPoisonDamage = 0;
            ClearLastEffects();
        }

        private void CompleteTurn()
        {
            SnapshotPlayerPhase();
            if (CheckKnockout()) return;
            LastEnemyActed = true;
            BattleSkill move = EnemyIntentSkill;
            if (move != null && CanEnemyUse(move))
            {
                LastEnemySkill = move;
                _enemyUses[move.Id]--;
                LastMessage += " " + _enemy.Name + " used " + move.DisplayName + ".";
            }
            else
            {
                move = null;
                _enemy.Energy = Math.Min(MaximumEnergy, _enemy.Energy + 15);
                LastMessage += " " + _enemy.Name + " attacked.";
            }
            ResolveMove(_enemy, _player, move, false);
            SealHitPhase(false);
            if (CheckKnockout()) return;
            if (TickBurns()) return;
            Decay(_player);
            Decay(_enemy);
            PlanEnemyIntent();
        }

        private void SnapshotPlayerPhase()
        {
            PlayerHpAfterPlayerAction = PlayerHp;
            EnemyHpAfterPlayerAction = EnemyHp;
            _playerStatusAfterPlayerAction=CaptureStatusFrame(_player);
            _enemyStatusAfterPlayerAction=CaptureStatusFrame(_enemy);
            SealHitPhase(true);
        }

        private void ResolveMove(Fighter caster, Fighter target, BattleSkill skill, bool player)
        {
            if (skill != null && skill.Effects != null) { ResolveEffectMove(caster, target, skill, player); return; }
            bool blocked = false;
            if (skill == null || IsDamaging(skill))
            {
                float chance = CriticalChanceAgainst(caster, target);
                bool critical = chance > 0f && _random.NextDouble() < chance;
                if (skill != null && skill.Behavior == SkillBehavior.Shatter) ClearShield(target);
                int casterBefore = caster.Hp;
                int damage = AbsorbAndHurt(target, Damage(caster, target, skill, critical), out int absorbed, caster);
                int reflected = casterBefore - caster.Hp;
                if (player) LastPlayerReflected = reflected; else LastEnemyReflected = reflected;
                if (reflected > 0) LastMessage += " The shield reflected " + reflected + " damage.";
                // A hit applies its existing modifiers first. Statuses installed by this
                // same move are applied below, so they never spend a hit immediately.
                if (damage > 0 || absorbed > 0)
                {
                    // Only a later resolved attack triggers poison; its extra damage is not another hit.
                    int poison = ApplyPoison(target);
                    if (player)
                    {
                        LastPlayerPoisonDamage = poison;
                        _lastEnemyPoisonOwnerIndex = _enemyPoisonOwnerIndex;
                    }
                    else LastEnemyPoisonDamage = poison;
                    ConsumeHitDurations(caster, target, absorbed);
                    ConsumeMark(target);
                }
                int healing = ApplyHitPassive(caster, damage);
                if (skill != null && skill.Behavior == SkillBehavior.Drain) healing += Heal(caster, damage / 5);
                if (player)
                {
                    LastPlayerDamage = damage;
                    LastPlayerShieldAbsorbed = absorbed;
                    LastPlayerCritical = critical;
                    LastPlayerHealing = healing;
                }
                else
                {
                    LastEnemyDamage = damage;
                    LastEnemyShieldAbsorbed = absorbed;
                    LastEnemyCritical = critical;
                    LastEnemyHealing = healing;
                }
                LastMessage += absorbed > 0 ? " Shield absorbed " + absorbed + "; " + damage + " damage." :
                    " " + damage + " damage.";
                if (critical) LastMessage += " Critical hit!";
                if (healing > 0) LastMessage += " " + caster.Name + " recovered " + healing + " HP.";
                if (skill != null)
                {
                    int effectiveness = caster.Rules.Effectiveness(skill.Element, target.Element);
                    LastMessage += effectiveness > 100 ? " Super effective!" : effectiveness < 100 ? " Resisted." : " Normal effectiveness.";
                }
                ApplyAttackStatus(caster, target, skill, damage, absorbed, player);
                return;
            }
            else if (skill.Kind == SkillKind.Debuff) blocked = ShieldBlocksDebuff(target, player);
            if (blocked && skill.Status != StatusKind.None)
            {
                LastMessage += " The shield blocked " + skill.Status + ".";
                return;
            }
            InstallSupport(caster, target, skill);
        }

        /// <summary>
        /// A debuff without a hit cannot get past an intact shield.
        /// </summary>
        private bool ShieldBlocksDebuff(Fighter target, bool player)
        {
            bool blocked = target.Shield > 0;
            if (player) LastPlayerDebuffBlocked = blocked;
            else LastEnemyDebuffBlocked = blocked;
            return blocked;
        }

        /// <summary>
        /// Installs or refreshes one category while preserving the monster's other active categories.
        /// </summary>
        private void InstallSupport(Fighter caster, Fighter target, BattleSkill skill)
        {
            if (skill.Kind == SkillKind.Debuff && !SupportApplicationSucceeds(caster, target, skill)) return;
            int duration = Math.Max(1, Math.Min(5, skill.DurationTurns));
            if (skill.Kind == SkillKind.Shield)
            {
                ClearShield(caster);
                caster.ShieldSkillId = skill.Id;
                caster.Shield = Saturate(Math.Max(1L, (long)caster.Stats.MaxHp * skill.ShieldHpPercent / 100));
                caster.ShieldHits = skill.DurationHits;
                caster.ShieldTurns = caster.ShieldHits > 0 ? 1 : duration;
                LastMessage += " A shield protects " + caster.Name + " for " + (caster.ShieldHits > 0 ? caster.ShieldHits + " absorbed hits." : duration + " turns.");
            }
            else if (skill.Status != StatusKind.None)
                InstallStatStatus(caster, target, skill);
        }

        private void InstallStatStatus(Fighter caster, Fighter target, BattleSkill skill)
        {
            var receiver = skill.AppliesBuff ? caster : target;
            if (skill.AppliesBuff)
            {
                ClearCategory(receiver, Buffs);
                receiver.BuffSkillId = skill.Id;
                receiver.BuffDefinition = skill;
            }
            else
            {
                ClearDebuff(receiver);
                receiver.DebuffSkillId = skill.Id;
                receiver.DebuffDefinition = skill;
            }
            int hits = skill.DurationHits;
            int turns = Math.Max(1, Math.Min(5, skill.DurationTurns));
            receiver.StatusHits[(int)skill.Status] = hits;
            receiver.StatusTurns[(int)skill.Status] = hits > 0 ? 1 : turns;
        }

        /// <summary>Resolve one proc per completed attack, after spending the existing hit budgets.</summary>
        private void ApplyAttackStatus(Fighter caster, Fighter target, BattleSkill skill, int damage, int absorbed, bool player)
        {
            if (skill == null || !skill.HasAttackStatus) return;
            if (damage <= 0)
            {
                if (absorbed > 0 && skill.AppliesDebuff)
                {
                    if (player) LastPlayerDebuffBlocked = true;
                    else LastEnemyDebuffBlocked = true;
                }
                return;
            }

            bool condition = skill.Effects?.Applies > ElementalCondition.None;
            if (skill.AppliesBuff && caster.Hp > 0 && RollStatus(skill.ApplicationChancePercent))
                InstallStatStatus(caster, target, skill);
            if (!skill.AppliesDebuff || target.Hp <= 0) return;

            // Some attacks already carry an elemental combo condition independently of their self buff.
            int chance = condition && skill.AppliesBuff ? 100 : skill.ApplicationChancePercent;
            if (skill.Kind == SkillKind.Debuff && caster.Rules.Effectiveness(skill.Element, target.Element) < 100)
                chance = chance * 75 / 100;
            bool applied = RollStatus(chance);
            if (player) LastPlayerDebuffApplied = applied;
            else LastEnemyDebuffApplied = applied;
            if (!applied) return;
            if (condition) ApplyCondition(target, skill);
            else InstallStatStatus(caster, target, skill);
        }

        private bool RollStatus(int chance) => chance >= 100 || _random.NextDouble() * 100 < chance;

        private bool SupportApplicationSucceeds(Fighter caster, Fighter target, BattleSkill skill)
        {
            int chance = skill.ApplicationChancePercent;
            if (caster.Rules.Effectiveness(skill.Element, target.Element) < 100) chance = chance * 75 / 100;
            bool applied = RollStatus(chance);
            if (caster == _player) LastPlayerDebuffApplied = applied;
            else LastEnemyDebuffApplied = applied;
            if (!applied) LastMessage += " " + target.Name + " resisted the status.";
            return applied;
        }

        // A monster has one slot in each of the Buff, Debuff and Shield categories.
        private static readonly StatusKind[] Buffs = { StatusKind.Empower, StatusKind.Guard, StatusKind.Focus };
        private static readonly StatusKind[] Debuffs = { StatusKind.Weaken, StatusKind.Poison, StatusKind.Sunder };

        private static void ClearShield(Fighter fighter)
        {
            fighter.Shield = fighter.ShieldHits = fighter.ShieldTurns = fighter.ShieldReflect = 0;
            fighter.ShieldSkillId = null;
        }

        private static void ClearDebuff(Fighter fighter)
        {
            ClearCategory(fighter, Debuffs);
            ClearCondition(fighter);
            fighter.DebuffSkillId = null;
            fighter.DebuffDefinition = null;
        }

        private static void ClearCategory(Fighter fighter, StatusKind[] category)
        {
            foreach (StatusKind status in category)
            {
                fighter.StatusTurns[(int)status] = 0;
                fighter.StatusHits[(int)status] = 0;
            }
        }

        private static int Damage(Fighter caster, Fighter target, BattleSkill skill, bool critical, int powerOverride = -1, int extraPiercePercent = 0, int defenceDivisor = 1)
        {
            if (powerOverride < 0 && skill?.Effects != null)
            {
                long totalPower = EffectPower(target, skill, out _, out _), totalDamage = 0;
                int hits = skill.Effects.Hits;
                for (int hit = 0; hit < hits; hit++)
                {
                    int share = (int)Math.Min(int.MaxValue, totalPower / hits + (hit == 0 ? totalPower % hits : 0));
                    totalDamage += Damage(caster, target, skill, critical, share, skill.Effects.PiercePercent, hits);
                }
                return Saturate(totalDamage);
            }
            int power = powerOverride >= 0 ? powerOverride : skill != null ? Math.Max(0, skill.PowerPercent) : 100;
            int effectiveness = skill != null ? caster.Rules.Effectiveness(skill.Element, target.Element) : 100;
            long raw = (long)Offence(caster) * power;
            long defence = Defence(target);
            // Frostbite turns a Piercing hit's half-defence into none; Rooted weakens defence against Direct strikes.
            if (skill != null && skill.Behavior == SkillBehavior.Piercing) defence = target.Condition == ElementalCondition.Frostbite ? 0 : defence / 2;
            if (skill != null && skill.Kind == SkillKind.Direct && target.Condition == ElementalCondition.Rooted) defence = (defence * 70L + 50L) / 100L;
            if (extraPiercePercent > 0) defence = defence * (100L - Math.Min(100, extraPiercePercent)) / 100L;
            // A multi-hit cast splits its total power and defence budget, rather than paying full defence on every strike.
            long damage = Math.Max(caster.Rules.minimumDamage, (raw + 50L) / 100L - defence * caster.Rules.defencePercent / (100L * defenceDivisor));
            damage = Math.Max(caster.Rules.minimumDamage, (damage * effectiveness + 50L) / 100L);
            if (skill != null && target.Condition == ElementalCondition.Soaked)
            {
                if (skill.Element == MapElement.Electric) damage = (damage * 130L + 50L) / 100L;
                else if (skill.Element == MapElement.Fire) damage = Math.Max(caster.Rules.minimumDamage, (damage * 80L + 50L) / 100L);
            }
            if (target.Passive == PassiveKind.Stonehide) damage = Math.Max(1L, (damage * 90L + 50L) / 100L);
            if (critical) damage = (damage * caster.Rules.criticalPercent + 50L) / 100L;
            return Saturate(damage);
        }

        /// <param name="attacker">Receives a reflecting shield's single, non-chaining reflection.</param>
        /// <param name="shieldPiercePercent">Share of the hit that passes straight through the shield.</param>
        private static int AbsorbAndHurt(Fighter target, int damage, out int absorbed, Fighter attacker = null, int shieldPiercePercent = 0)
        {
            int reflectPercent = target.ShieldReflect;
            int shieldable = shieldPiercePercent > 0 ? (int)((long)damage * (100 - Math.Min(100, shieldPiercePercent)) / 100L) : damage;
            absorbed = Math.Min(target.Shield, shieldable);
            target.Shield -= absorbed;
            if (target.Shield == 0) ClearShield(target);
            int dealt = Math.Min(target.Hp, damage - absorbed);
#if AEVARETH_ANDROID_CHEAT_TEST
            // Device-only immortal arena: both caster and defender still take
            // real damage/hit reactions, but their HP can never reach zero.
            dealt = Math.Min(dealt, Math.Max(0, target.Hp - 1));
#endif
            target.Hp -= dealt;
            if (attacker != null && attacker != target && absorbed > 0 && reflectPercent > 0 && attacker.Hp > 0)
                attacker.Hp -= Math.Min(attacker.Hp, Math.Max(1, (int)((long)absorbed * reflectPercent / 100L)));
            return dealt;
        }

        private static void ConsumeHitDurations(Fighter caster, Fighter target, int absorbed)
        {
            ConsumeStatusHit(caster, StatusKind.Empower);
            ConsumeStatusHit(caster, StatusKind.Focus);
            ConsumeStatusHit(caster, StatusKind.Weaken);
            ConsumeStatusHit(target, StatusKind.Guard);
            ConsumeStatusHit(target, StatusKind.Sunder);
            ConsumeStatusHit(target, StatusKind.Poison);
            if (target.ConditionHits > 0 && --target.ConditionHits == 0) ClearCondition(target);
            if (absorbed > 0 && target.ShieldHits > 0 && --target.ShieldHits == 0)
                ClearShield(target);
        }

        private static void ConsumeStatusHit(Fighter fighter, StatusKind status)
        {
            int index = (int)status;
            if (fighter.StatusHits[index] > 0 && --fighter.StatusHits[index] == 0)
                ExpireStatus(fighter, status);
        }

        private static int ApplyHitPassive(Fighter caster, int damage)
        {
            if (damage <= 0) return 0;

            int healing = caster.Passive == PassiveKind.Renewal ?
                Math.Min(caster.Rules.version==1?30:caster.Rules.renewalMaximumHeal, Saturate((long)caster.Stats.MaxHp * (caster.Rules.version==1?15:caster.Rules.renewalMaxHpPercent) / 100L)) :
                caster.Passive == PassiveKind.Siphon ? Saturate(((long)damage + 2L) / 5L) : 0;
            if(caster.Passive==PassiveKind.Renewal&&caster.Rules.version>=2)healing=Math.Min(healing,Saturate((long)damage*caster.Rules.renewalDamagePercent/100));
            return Heal(caster, healing);
        }

        private int ApplyPoison(Fighter target)
        {
            if (target.StatusTurns[(int)StatusKind.Poison] <= 0 || target.Hp <= 0) return 0;
            int damage = Math.Max(1, target.Stats.MaxHp / 20);
            if (target.Passive == PassiveKind.Stonehide) damage = Math.Max(1, Saturate(((long)damage * 90L + 50L) / 100L));
            int dealt = AbsorbAndHurt(target, damage, out int absorbed);
            LastMessage += " Poison dealt " + dealt + (absorbed > 0 ? " (" + absorbed + " shielded)." : ".");
            return dealt;
        }

        private bool CheckKnockout()
        {
            if (EnemyHp <= 0)
            {
                if (!AdvanceEnemyTeam())
                {
                    // Retain the final-opponent victory rule when both fighters faint together.
                    Victory = true;
                    LastMessage += " Victory! " + _enemy.Name + " was defeated.";
                    FinishBattle();
                    return true;
                }
                // Reflection or end-of-round damage can also defeat the player. Resolve that knockout
                // before checkpointing the next opponent, so a fainted fighter cannot remain active.
                if (PlayerHp > 0) return true;
            }
            if (PlayerHp > 0) return false;
            if (HasAvailableReplacement())
            {
                NeedsPlayerReplacement = true;
                LastMessage += " Your companion fainted. Choose another companion.";
                return true;
            }
            LastMessage += " Your companion needs to rest. Return to Lanternroot Farm for recovery.";
            FinishBattle();
            return true;
        }

        private void FinishBattle()
        {
            IsOver = true;
            _player.ClearStatuses();
            _enemy.ClearStatuses();
            if (_playerParty != null) foreach (var member in _playerParty) member.Fighter.ClearStatuses();
            if (_enemyTeam != null) foreach (var member in _enemyTeam) member.Fighter.ClearStatuses();
            EnemyIntentSkill = null;
            EnemyIntent = "Encounter complete";
        }

        private bool CanEnemyUse(BattleSkill skill) => _enemyUses[skill.Id] > 0;

        private void PlanEnemyIntent()
        {
            if(_rules.version==1){PlanLegacyEnemyIntent();return;}
            if(_rules.useUtilityTactics&&DifficultyTier>=2){PlanUtilityEnemyIntent();return;}
            BattleSkill best = null;
            int bestScore = 0;
            foreach (BattleSkill skill in _enemySkills)
            {
                if (!CanEnemyUse(skill)) continue;
                if (skill.Kind == SkillKind.Debuff && !skill.DealsDamage && _player.Shield > 0) continue;
                if (skill.Kind == SkillKind.Debuff && skill.SupportCriticalPoints < 0 && skill.SupportOffencePercent == 0 && CriticalChance(_player) <= 0) continue;
                int score;
                if (skill.Kind == SkillKind.Shield)
                    score = _enemy.Shield == 0 && (long)_enemy.Hp * 100 < (long)EnemyMaxHp * 45 ? 1000 : -1;
                else if (skill.Kind == SkillKind.Buff)
                    score = skill.Status != StatusKind.None && _enemy.StatusTurns[(int)skill.Status] == 0 && TurnNumber % 3 == 1 ? 500 : -1;
                else if (skill.Kind == SkillKind.Debuff)
                    score = skill.Status != StatusKind.None && _player.StatusTurns[(int)skill.Status] == 0 && TurnNumber % 3 == 2 ? 450 : -1;
                else
                    score = Math.Min(600, Damage(_enemy, _player, skill, false));
                int hit=IsDamaging(skill)?Damage(_enemy,_player,skill,false):0;
                if(hit>=(long)_player.Hp+_player.Shield)score=2000+Math.Min(hit,500);
                else if(Strategy==EnemyStrategy.Aggressive&&IsDamaging(skill))score+=180;
                else if(Strategy==EnemyStrategy.Guardian&&skill.Kind==SkillKind.Shield&&_enemy.Shield==0&&_enemy.Hp<(long)EnemyMaxHp*3/4)score+=550;
                else if(Strategy==EnemyStrategy.Controller&&skill.Kind==SkillKind.Debuff&&skill.Status!=StatusKind.None&&_player.StatusTurns[(int)skill.Status]==0)score+=400;
                else if(Strategy==EnemyStrategy.Adaptive)
                {
                    if(skill.Behavior==SkillBehavior.Shatter&&_player.Shield>0)score+=500;
                    if(skill.Behavior==SkillBehavior.Cleanse&&(_enemy.StatusTurns[(int)StatusKind.Poison]>0||_enemy.StatusTurns[(int)StatusKind.Weaken]>0))score+=900;
                    if(skill.Behavior==SkillBehavior.Drain&&_enemy.Hp<EnemyMaxHp/2)score+=150;
                }
                // A knockout stays the first priority; tactics and effects only rank the remaining choices.
                if (score < 2000)
                {
                    if (DifficultyTier >= 2) score = TacticalScore(skill, score);
                    if (skill.Effects != null) score += EffectScore(skill);
                    if (skill.HasAttackStatus) score += (int)Math.Round(90 * AttackStatUtility(skill, hit > _player.Shield ? 1 : 0));
                }
                if (score <= bestScore) continue;
                bestScore = score;
                best = skill;
            }
            EnemyIntentSkill = best;
            EnemyIntent = best != null ? best.DisplayName + " / " + _enemyUses[best.Id] + "/" + best.MaxUses + " uses" : "Quick strike";
        }

        private void PlanLegacyEnemyIntent()
        {
            BattleSkill best = null;
            int bestScore = 0;
            foreach (BattleSkill skill in _enemySkills)
            {
                if (!CanEnemyUse(skill)) continue;
                int score;
                if (skill.Kind == SkillKind.Shield)
                    score = _enemy.Shield == 0 && (long)_enemy.Hp * 100 < (long)EnemyMaxHp * 45 ? 1000 : -1;
                else if (skill.Kind == SkillKind.Buff)
                    // Version-1 checkpoints keep their original opponent choices exactly.
                    score = skill.Status != StatusKind.None && _enemy.StatusTurns[(int)skill.Status] == 0 && TurnNumber % 3 == 1 ? 500 : -1;
                else if (skill.Kind == SkillKind.Debuff)
                    score = skill.Status != StatusKind.None && _player.StatusTurns[(int)skill.Status] == 0 && TurnNumber % 3 == 2 ? 450 : -1;
                else
                    score = Math.Min(300, Damage(_enemy, _player, skill, false));
                if (score <= bestScore) continue;
                bestScore = score;
                best = skill;
            }
            EnemyIntentSkill = best;
            EnemyIntent = best != null ? best.DisplayName + " / " + _enemyUses[best.Id] + "/" + best.MaxUses + " uses" : "Quick strike";
        }

        private static int Offence(Fighter fighter)
        {
            long offence = fighter.Stats.Offence;
            if(fighter.Passive == PassiveKind.Momentum && (long)fighter.Hp*2>fighter.Stats.MaxHp) offence=(offence*110L+50L)/100L;
            var buff = ActiveSupport(fighter, fighter.BuffSkillId);
            var debuff = ActiveSupport(fighter, fighter.DebuffSkillId);
            int buffPercent = buff?.SupportOffencePercent ?? (fighter.StatusTurns[(int)StatusKind.Empower] > 0 ? 30 : 0);
            int debuffPercent = debuff?.SupportOffencePercent ?? (fighter.StatusTurns[(int)StatusKind.Weaken] > 0 ? -25 : 0);
            offence = (offence * (100 + buffPercent) + 50L) / 100L;
            offence = Math.Max(1L, (offence * (100 + debuffPercent) + 50L) / 100L);
            if (fighter.Passive == PassiveKind.LastStand && (long)fighter.Hp * 100L < (long)fighter.Stats.MaxHp * 35L)
                offence = (offence * 120L + 50L) / 100L;
            return Saturate(offence);
        }

        private static int Defence(Fighter fighter)
        {
            long defence = fighter.Stats.Defence;
            var buff = ActiveSupport(fighter, fighter.BuffSkillId);
            var debuff = ActiveSupport(fighter, fighter.DebuffSkillId);
            int buffPercent = buff?.SupportDefencePercent ?? (fighter.StatusTurns[(int)StatusKind.Guard] > 0 ? 50 : 0);
            int debuffPercent = debuff?.SupportDefencePercent ?? (fighter.StatusTurns[(int)StatusKind.Sunder] > 0 ? -25 : 0);
            defence = (defence * (100 + buffPercent) + 50L) / 100L;
            defence = (defence * (100 + debuffPercent) + 50L) / 100L;
            return Saturate(defence);
        }

        private static float CriticalChance(Fighter fighter) => Math.Min(0.75f, Math.Max(0f, fighter.Stats.CriticalChance +
            (fighter.Passive == PassiveKind.Precision ? 0.1f : 0f) +
            (ActiveSupport(fighter, fighter.BuffSkillId)?.SupportCriticalPoints / 100f ?? (fighter.StatusTurns[(int)StatusKind.Focus] > 0 ? 0.15f : 0f)) +
            (ActiveSupport(fighter, fighter.DebuffSkillId)?.SupportCriticalPoints / 100f ?? 0f) -
            (fighter.Condition == ElementalCondition.Shock ? 0.15f : 0f)));

        private static void Decay(Fighter fighter)
        {
            for (int i = 1; i < fighter.StatusTurns.Length; i++)
                if (fighter.StatusHits[i] == 0 && fighter.StatusTurns[i] > 0 && --fighter.StatusTurns[i] == 0)
                    ExpireStatus(fighter, (StatusKind)i);
            if (fighter.ShieldHits == 0 && fighter.ShieldTurns > 0 && --fighter.ShieldTurns == 0) ClearShield(fighter);
            if (fighter.ConditionHits == 0 && fighter.ConditionTurns > 0 && --fighter.ConditionTurns == 0) ClearCondition(fighter);
        }

        private static void ExpireStatus(Fighter fighter, StatusKind status)
        {
            fighter.StatusTurns[(int)status] = 0;
            if (status < StatusKind.Weaken)
            {
                fighter.BuffSkillId = null;
                fighter.BuffDefinition = null;
            }
            else
            {
                fighter.DebuffSkillId = null;
                fighter.DebuffDefinition = null;
            }
            fighter.DebuffDefinition = null;
        }

        private static BattleSkill ActiveSupport(Fighter fighter, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var skill = id == fighter.BuffSkillId ? fighter.BuffDefinition : fighter.DebuffDefinition;
            skill ??= BattleSkills.Find(id) ?? BattleSkillPipeline.Find(id);
            return skill != null && skill.HasSupportModifiers && skill.Status != StatusKind.None &&
                fighter.StatusTurns[(int)skill.Status] > 0 ? skill : null;
        }

        private static string StatusSummary(Fighter fighter)
        {
            string summary = fighter.Shield > 0 ? "SHIELD " + fighter.Shield + " (" + (fighter.ShieldHits > 0 ? fighter.ShieldHits + "h" : fighter.ShieldTurns + "t") + ")" : string.Empty;
            for (int i = 1; i < fighter.StatusTurns.Length; i++)
            {
                if (fighter.StatusTurns[i] <= 0) continue;
                summary += (summary.Length > 0 ? "  ·  " : string.Empty) + ((StatusKind)i).ToString().ToUpperInvariant() +
                    " " + (fighter.StatusHits[i] > 0 ? fighter.StatusHits[i] + "h" : fighter.StatusTurns[i] + "t");
            }
            return summary;
        }

        private static IReadOnlyList<BattleSkill> ValidateEquipment(IReadOnlyList<BattleSkill> equipped, int level,
            MonsterDefinition monster, MonsterStats stats, IReadOnlyList<InstanceSkillUnlock> instanceSkills)
        {
            if (equipped.Count == 0 || equipped.Count > 4) throw new ArgumentException("Equip one to four known moves.", nameof(equipped));
            var copy = new List<BattleSkill>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < equipped.Count; i++)
            {
                BattleSkill skill = equipped[i];
                if (skill == null) continue;
                if (!SkillLearning.Eligible(skill, monster, level, stats, instanceSkills: instanceSkills) || !ids.Add(skill.Id))
                    throw new ArgumentException("Equipment contains a locked, duplicate or unknown move.", nameof(equipped));
                copy.Add(skill);
            }
            if (copy.Count == 0) throw new ArgumentException("Equip at least one known move.", nameof(equipped));
            return copy.AsReadOnly();
        }

        private static IReadOnlyList<BattleSkill> DefaultEquipment(MonsterDefinition monster, int level, MonsterStats stats,
            IReadOnlyList<InstanceSkillUnlock> instanceSkills)
        {
            var result = new List<BattleSkill>();
            foreach (BattleSkill skill in SkillLearning.Generate(monster, level, stats, 0, instanceSkills))
            {
                if (result.Count == 4) break;
                result.Add(skill);
            }
            return result.AsReadOnly();
        }

        private static bool IsDamaging(BattleSkill skill) => skill != null && skill.DealsDamage;
        private static int Saturate(long value) => (int)Math.Max(0L, Math.Min(int.MaxValue, value));

        private static void ValidateMonster(MonsterDefinition monster, string parameter)
        {
            if (monster == null) throw new ArgumentNullException(parameter);
            if (monster.MaxHp <= 0 || monster.Attack <= 0)
                throw new ArgumentException("Battle monsters need positive health and attack.", parameter);
            Elements.EffectivenessPercent(monster.Element, monster.Element);
        }

        private sealed class Fighter
        {
            internal readonly string Name;
            internal readonly MapElement Element;
            internal readonly MonsterStats Stats;
            internal readonly PassiveKind Passive;
            internal readonly CombatRuleSnapshot Rules;
            internal readonly int[] StatusTurns = new int[Enum.GetValues(typeof(StatusKind)).Length];
            internal readonly int[] StatusHits = new int[Enum.GetValues(typeof(StatusKind)).Length];
            internal int Hp;
            internal int Energy = MaximumEnergy;
            internal int Shield;
            internal int ShieldTurns;
            internal int ShieldHits;
            /// <summary>The single elemental condition (shares the Debuff slot) and its remaining rounds.</summary>
            internal ElementalCondition Condition;
            internal int ConditionTurns;
            internal int ConditionHits;
            internal string BuffSkillId, DebuffSkillId, ShieldSkillId;
            internal BattleSkill BuffDefinition, DebuffDefinition;
            /// <summary>Share of absorbed damage the current shield reflects once (0 for ordinary shields).</summary>
            internal int ShieldReflect;

            internal Fighter(MonsterDefinition definition, MonsterStats stats,CombatRuleSnapshot rules,int stage)
            {
                Rules=rules;
                Name = definition.GetFormName(stage);
                Element = definition.Element;
                Passive = definition.Passive;
                Stats = stats;
                Hp = stats.MaxHp;
            }

            internal Fighter(Fighter source)
            {
                Name=source.Name;Element=source.Element;Stats=source.Stats;Passive=source.Passive;Rules=source.Rules;
                Array.Copy(source.StatusTurns,StatusTurns,StatusTurns.Length);
                Array.Copy(source.StatusHits,StatusHits,StatusHits.Length);
                Condition=source.Condition;ConditionTurns=source.ConditionTurns;ConditionHits=source.ConditionHits;ShieldReflect=source.ShieldReflect;
                BuffSkillId=source.BuffSkillId;DebuffSkillId=source.DebuffSkillId;ShieldSkillId=source.ShieldSkillId;
                BuffDefinition=source.BuffDefinition;DebuffDefinition=source.DebuffDefinition;
            }

            internal void ClearStatuses()
            {
                Array.Clear(StatusTurns, 0, StatusTurns.Length);
                Array.Clear(StatusHits, 0, StatusHits.Length);
                Shield = ShieldTurns = ShieldHits = ShieldReflect = 0;
                Condition = ElementalCondition.None;
                ConditionTurns = 0;
                ConditionHits = 0;
                BuffSkillId = DebuffSkillId = ShieldSkillId = null;
                BuffDefinition = DebuffDefinition = null;
            }
        }
    }
}
