using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>Deterministic turn rules independent of battle presentation.</summary>
    public sealed class BattleState
    {
        private const int MaximumEnergy = 60;
        private const int AttackEnergyRecovery = 15;
        private readonly string _playerName;
        private readonly string _enemyName;
        private readonly bool _isTrainer;
        private readonly Random _random;
        private readonly int _effectivenessPercent;

        public int PlayerHp { get; private set; }
        public int EnemyHp { get; private set; }
        public int PlayerMaxHp { get; }
        public int EnemyMaxHp { get; }
        public int PlayerLevel { get; }
        public int EnemyLevel { get; }
        public int PlayerAttack { get; }
        public int EnemyAttack { get; }
        public IReadOnlyList<BattleSkill> Skills { get; }
        public MapElement PlayerElement { get; }
        public MapElement EnemyElement { get; }
        public int PlayerEnergy { get; private set; }
        public int PlayerMaxEnergy => MaximumEnergy;
        public float SkillEffectiveness => _effectivenessPercent / 100f;
        public bool IsOver { get; private set; }
        public bool Victory { get; private set; }
        public bool Captured { get; private set; }
        public string LastMessage { get; private set; }

        public BattleState(MonsterDefinition player, MonsterDefinition enemy, bool isTrainer, int seed)
            : this(player, enemy, isTrainer, seed, 1, 1)
        {
        }

        public BattleState(MonsterDefinition player, MonsterDefinition enemy, bool isTrainer, int seed,
            int playerLevel, int enemyLevel)
        {
            ValidateMonster(player, nameof(player));
            ValidateMonster(enemy, nameof(enemy));
            _playerName = player.DisplayName;
            _enemyName = enemy.DisplayName;
            _isTrainer = isTrainer;
            _random = new Random(seed);
            PlayerElement = player.Element;
            EnemyElement = enemy.Element;
            Skills = BattleSkills.ForElement(PlayerElement);
            _effectivenessPercent = EffectivenessPercent(PlayerElement, EnemyElement);
            PlayerEnergy = MaximumEnergy;
            PlayerLevel = MonsterGrowth.ClampLevel(playerLevel);
            EnemyLevel = MonsterGrowth.ClampLevel(enemyLevel);
            PlayerAttack = MonsterGrowth.ScaleAttack(player.Attack, PlayerLevel);
            EnemyAttack = MonsterGrowth.ScaleAttack(enemy.Attack, EnemyLevel);
            PlayerHp = PlayerMaxHp = MonsterGrowth.ScaleMaxHp(player.MaxHp, PlayerLevel);
            EnemyHp = EnemyMaxHp = MonsterGrowth.ScaleMaxHp(enemy.MaxHp, EnemyLevel);
            LastMessage = _enemyName + " is ready!";
        }

        public void Attack(bool special)
        {
            if (special)
            {
                TryUseSkill(1);
                return;
            }
            if (IsOver)
                return;

            PlayerEnergy = Math.Min(MaximumEnergy, PlayerEnergy + AttackEnergyRecovery);
            ApplyDamage(PlayerAttack, _playerName + " attacked!");
        }

        public bool CanUseSkill(int index)
        {
            return !IsOver && index >= 0 && index < Skills.Count && PlayerEnergy >= Skills[index].EnergyCost;
        }

        public bool TryUseSkill(int index)
        {
            if (IsOver || index < 0 || index >= Skills.Count)
                return false;

            BattleSkill skill = Skills[index];
            if (PlayerEnergy < skill.EnergyCost)
            {
                LastMessage = "Not enough energy for " + skill.DisplayName + " (" + skill.EnergyCost +
                    " needed, " + PlayerEnergy + " available). Attack restores 15 energy.";
                return false;
            }

            int damage = PreviewSkillDamage(index);
            PlayerEnergy -= skill.EnergyCost;
            string effectiveness = _effectivenessPercent > 100 ? "Super effective!" :
                _effectivenessPercent < 100 ? "Resisted." : "Normal effectiveness.";
            ApplyDamage(damage, _playerName + " used " + skill.DisplayName + " for " + damage +
                " damage. " + effectiveness);
            return true;
        }

        public int PreviewSkillDamage(int index)
        {
            if (index < 0 || index >= Skills.Count)
                return 0;

            // Integer percentages retain exact half-up rounding and cannot overflow for valid int stats.
            long scaled = (long)PlayerAttack * Skills[index].PowerPercent * _effectivenessPercent;
            return (int)Math.Min(int.MaxValue, Math.Max(1L, (scaled + 5000L) / 10000L));
        }

        private void ApplyDamage(int damage, string message)
        {
            EnemyHp = Math.Max(0, EnemyHp - damage);
            LastMessage = message;
            if (EnemyHp == 0)
            {
                IsOver = true;
                Victory = true;
                LastMessage += " Victory! " + _enemyName + " was defeated.";
                return;
            }
            Retaliate();
        }

        public bool TryCapture()
        {
            if (IsOver)
                return false;
            if (_isTrainer)
            {
                LastMessage = "A trainer's companion cannot be captured.";
                return false;
            }

            double chance = 0.2 + 0.65 * (1.0 - (double)EnemyHp / EnemyMaxHp);
            if (_random.NextDouble() < chance)
            {
                Captured = Victory = IsOver = true;
                LastMessage = _enemyName + " joined your collection!";
                return true;
            }

            LastMessage = _enemyName + " escaped the capture!";
            Retaliate();
            return false;
        }

        public void Retreat()
        {
            if (IsOver)
                return;
            IsOver = true;
            LastMessage = "You retreated safely.";
        }

        private void Retaliate()
        {
            PlayerHp = Math.Max(0, PlayerHp - EnemyAttack);
            if (PlayerHp == 0)
            {
                IsOver = true;
                LastMessage += " Your companion needs to rest. Return to the map and try again.";
            }
            else
                LastMessage += " " + _enemyName + " dealt " + EnemyAttack + " damage.";
        }

        private static int EffectivenessPercent(MapElement attacker, MapElement defender)
        {
            if (!Enum.IsDefined(typeof(MapElement), defender))
                throw new ArgumentOutOfRangeException(nameof(defender), defender, "Unknown battle element.");
            if (attacker == defender)
                return 100;
            bool advantage = attacker == MapElement.Grass && defender == MapElement.Water ||
                attacker == MapElement.Water && defender == MapElement.Fire ||
                attacker == MapElement.Fire && defender == MapElement.Grass;
            return advantage ? 125 : 75;
        }

        private static void ValidateMonster(MonsterDefinition monster, string parameter)
        {
            if (monster == null)
                throw new ArgumentNullException(parameter);
            if (monster.MaxHp <= 0 || monster.Attack <= 0)
                throw new ArgumentException("Battle monsters need positive health and attack.", parameter);
        }
    }
}
