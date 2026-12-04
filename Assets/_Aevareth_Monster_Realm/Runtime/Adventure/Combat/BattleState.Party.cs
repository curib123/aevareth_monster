using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>An already-owned companion and its committed state at the start of an encounter.</summary>
    public sealed class BattlePartyMember
    {
        public MonsterDefinition Definition { get; }
        public int Level { get; }
        public int Stage { get; }
        public int CurrentHp { get; }
        public MonsterStats Stats { get; }
        public IReadOnlyList<BattleSkill> Skills { get; }
        public IReadOnlyDictionary<string, int> RemainingUses { get; }
        internal IReadOnlyList<InstanceSkillUnlock> InstanceSkills { get; }

        public BattlePartyMember(MonsterDefinition definition, int level, int currentHp, MonsterStats stats,
            IReadOnlyList<BattleSkill> skills, IReadOnlyDictionary<string, int> remainingUses = null, int stage = 0,
            IReadOnlyList<InstanceSkillUnlock> instanceSkills = null)
        { Definition = definition; Level = level; Stage = definition != null ? definition.ResolveCompanionEvolutionStage(level, stage) : 0;
            CurrentHp = currentHp; Stats = stats; Skills = skills; RemainingUses = remainingUses; InstanceSkills = instanceSkills; }
    }

    /// <summary>Read-only live battle information for a party-selection presentation.</summary>
    public readonly struct BattlePartyMemberView
    {
        public MonsterDefinition Definition { get; }
        public string Id => Definition != null ? Definition.Id : string.Empty;
        public int Level { get; }
        public int Stage { get; }
        public int Hp { get; }
        public int MaxHp { get; }
        public int Energy { get; }
        public int Shield { get; }
        public string Status { get; }
        public bool IsActive { get; }
        public bool IsDefeated => Hp <= 0;
        internal BattlePartyMemberView(MonsterDefinition definition, int level, int hp, int maxHp, int energy,
            int shield, string status, bool active, int stage)
        { Definition = definition; Level = level; Stage = stage; Hp = hp; MaxHp = maxHp; Energy = energy; Shield = shield; Status = status; IsActive = active; }
    }

    /// <summary>Actual battle outcomes, not elapsed turns or switches.</summary>
    public readonly struct BattleContribution
    {
        public int DamageDealt { get; }
        public int DamageToShield { get; }
        public int DamageReceived { get; }
        public int ShieldAbsorbed { get; }
        public int HealingPerformed { get; }
        public int SupportActions { get; }
        public int MeaningfulActions { get; }
        internal BattleContribution(int dealt, int shieldDamage, int received, int absorbed, int healing, int support, int meaningful)
        { DamageDealt = dealt; DamageToShield = shieldDamage; DamageReceived = received; ShieldAbsorbed = absorbed; HealingPerformed = healing; SupportActions = support; MeaningfulActions = meaningful; }
    }

    public sealed partial class BattleState
    {
        private sealed class PartyFighter
        {
            internal MonsterDefinition Definition;
            internal int Level, Stage;
            internal Fighter Fighter;
            internal IReadOnlyList<BattleSkill> Skills;
            internal Dictionary<string, int> Uses;
            internal int DamageDealt, DamageToShield, DamageReceived, ShieldAbsorbed, HealingPerformed, SupportActions, MeaningfulActions, SupportMask;

            internal PartyFighter Copy() => new PartyFighter {
                Definition = Definition, Level = Level, Stage = Stage, Fighter = CopyFighter(Fighter), Skills = Skills,
                Uses = new Dictionary<string, int>(Uses, StringComparer.Ordinal),
                DamageDealt = DamageDealt, DamageToShield = DamageToShield,
                DamageReceived = DamageReceived, ShieldAbsorbed = ShieldAbsorbed, HealingPerformed = HealingPerformed,
                SupportActions = SupportActions, MeaningfulActions = MeaningfulActions, SupportMask = SupportMask };
        }

        private List<PartyFighter> _playerParty;
        public int ActivePlayerIndex { get; private set; }
        public bool NeedsPlayerReplacement { get; private set; }
        public int PlayerPartyCount => _playerParty != null ? _playerParty.Count : 1;
        public bool HasTrackedPlayerParty => _playerParty != null;
        public MonsterDefinition PlayerMonster => _playerDefinition;
        private int _enemyPoisonOwnerIndex = -1;

        public BattleContribution GetPartyContribution(int index)
        {
            if (index < 0 || index >= PlayerPartyCount) throw new ArgumentOutOfRangeException(nameof(index));
            if (_playerParty == null) return default;
            var slot = _playerParty[index];
            return new BattleContribution(slot.DamageDealt, slot.DamageToShield, slot.DamageReceived, slot.ShieldAbsorbed,
                slot.HealingPerformed, slot.SupportActions, slot.MeaningfulActions);
        }

        public BattlePartyMemberView GetPartyMember(int index)
        {
            if (index < 0 || index >= PlayerPartyCount) throw new ArgumentOutOfRangeException(nameof(index));
            if (_playerParty == null)
                return new BattlePartyMemberView(_playerDefinition, PlayerLevel, PlayerHp, PlayerMaxHp,
                    PlayerEnergy, PlayerShield, PlayerStatusSummary, true, PlayerStage);
            var slot = _playerParty[index];
            return new BattlePartyMemberView(slot.Definition, slot.Level, slot.Fighter.Hp, slot.Fighter.Stats.MaxHp,
                slot.Fighter.Energy, slot.Fighter.Shield, StatusSummary(slot.Fighter), index == ActivePlayerIndex, slot.Stage);
        }

        public IReadOnlyList<BattleSkill> GetPartySkills(int index)
        {
            if (index < 0 || index >= PlayerPartyCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _playerParty != null ? _playerParty[index].Skills : Skills;
        }

        public int GetPartySkillUses(int index, int skillIndex)
        {
            var skills = GetPartySkills(index);
            if (skillIndex < 0 || skillIndex >= skills.Count) throw new ArgumentOutOfRangeException(nameof(skillIndex));
            return _playerParty != null ? _playerParty[index].Uses[skills[skillIndex].Id] : _playerUses[skills[skillIndex].Id];
        }

        /// <summary>Configures the equipped party before the first action; the existing fighter is the lead.</summary>
        public void ConfigurePlayerParty(IReadOnlyList<BattlePartyMember> members)
        {
            if (_playerParty != null || IsOver || TurnNumber != 0)
                throw new InvalidOperationException("The battle party is already active.");
            if (members == null || members.Count < 1 || members.Count > 4)
                throw new ArgumentException("Equip one to four companions.", nameof(members));
            var slots = new List<PartyFighter>(members.Count);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < members.Count; i++)
            {
                var member = members[i];
                if (member == null || member.Definition == null || string.IsNullOrEmpty(member.Definition.Id) ||
                    !ids.Add(member.Definition.Id) || member.Level < 1 || member.Level > 100 ||
                    !ValidPartyStats(member.Stats) || member.CurrentHp < 0 || member.CurrentHp > member.Stats.MaxHp)
                    throw new ArgumentException("The party contains an invalid or duplicate companion.", nameof(members));
                ValidateMonster(member.Definition, nameof(members));
                if (i == 0)
                {
                    if (member.Definition.Id != _playerDefinition.Id || member.Level != PlayerLevel || member.Stage != PlayerStage || member.CurrentHp != PlayerHp ||
                        member.Stats.MaxHp != _player.Stats.MaxHp || member.Stats.Offence != _player.Stats.Offence ||
                        member.Stats.Defence != _player.Stats.Defence || member.Stats.CriticalChance != _player.Stats.CriticalChance)
                        throw new ArgumentException("The party lead must match the current battle fighter.", nameof(members));
                    slots.Add(new PartyFighter { Definition = _playerDefinition, Level = PlayerLevel, Stage = PlayerStage, Fighter = _player,
                        Skills = Skills, Uses = _playerUses });
                    continue;
                }
                var skills = ValidateEquipment(member.Skills ?? DefaultEquipment(member.Definition, member.Level, member.Stats, member.InstanceSkills),
                    member.Level, member.Definition, member.Stats, member.InstanceSkills);
                var fighter = new Fighter(member.Definition, member.Stats, _rules, member.Stage) { Hp = member.CurrentHp };
                var uses = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var skill in skills)
                {
                    int count = member.RemainingUses != null && member.RemainingUses.TryGetValue(skill.Id, out int saved) ? saved : skill.MaxUses;
                    if (count < 0 || count > skill.MaxUses) throw new ArgumentOutOfRangeException(nameof(members));
                    uses.Add(skill.Id, count);
                }
                slots.Add(new PartyFighter { Definition = member.Definition, Level = member.Level, Stage = member.Stage, Fighter = fighter,
                    Skills = skills, Uses = uses });
            }
            _playerParty = slots;
            ActivePlayerIndex = 0;
        }

        public bool CanSwitchPlayer(int index) => !IsOver && _playerParty != null && index >= 0 &&
            index < _playerParty.Count && index != ActivePlayerIndex && _playerParty[index].Fighter.Hp > 0;

        /// <summary>A voluntary switch takes a turn; replacing a fainted fighter does not.</summary>
        public bool TrySwitchPlayer(int index)
        {
            if (!CanSwitchPlayer(index)) return false;
            bool forced = NeedsPlayerReplacement;
            if (forced) ClearLastTurn(); else BeginTurn();
            ActivatePartyFighter(index);
            NeedsPlayerReplacement = false;
            LastMessage = _player.Name + " joined the battle.";
            if (forced) { SnapshotPlayerPhase(); PlanEnemyIntent(); }
            else { CompleteTurn(); RecordPartyOutcome(index, false, 0); }
            return true;
        }

        private void RecordPartyOutcome(int actorIndex, bool acted, int supportKind)
        {
            if (_playerParty == null || actorIndex < 0 || actorIndex >= _playerParty.Count) return;
            var actor = _playerParty[actorIndex];
            actor.DamageDealt = Saturate((long)actor.DamageDealt + LastPlayerDamage);
            actor.DamageToShield = Saturate((long)actor.DamageToShield + LastPlayerShieldAbsorbed);
            actor.HealingPerformed = Saturate((long)actor.HealingPerformed + LastPlayerHealing);
            var defender = _playerParty[ActivePlayerIndex];
            if (LastEnemyReflected > 0)
            {
                defender.DamageDealt = Saturate((long)defender.DamageDealt + LastEnemyReflected);
                defender.MeaningfulActions = Saturate((long)defender.MeaningfulActions + 1);
            }
            defender.DamageReceived = Saturate((long)defender.DamageReceived + LastEnemyDamage + LastEnemyPoisonDamage);
            defender.ShieldAbsorbed = Saturate((long)defender.ShieldAbsorbed + LastEnemyShieldAbsorbed);
            if (LastPlayerPoisonDamage > 0 && _lastEnemyPoisonOwnerIndex >= 0 && _lastEnemyPoisonOwnerIndex < _playerParty.Count)
            {
                var poisoner = _playerParty[_lastEnemyPoisonOwnerIndex];
                poisoner.DamageDealt = Saturate((long)poisoner.DamageDealt + LastPlayerPoisonDamage);
            }
            bool newSupport = supportKind != 0 && (actor.SupportMask & supportKind) == 0;
            if (newSupport) { actor.SupportMask |= supportKind; actor.SupportActions++; }
            if (acted && (LastPlayerDamage > 0 || LastPlayerShieldAbsorbed > 0 || LastPlayerHealing > 0 || newSupport))
                actor.MeaningfulActions = Saturate((long)actor.MeaningfulActions + 1);
        }

        private void RecordSuccessfulCapture(int actorIndex)
        {
            if (!Captured || _playerParty == null || actorIndex < 0 || actorIndex >= _playerParty.Count) return;
            var actor = _playerParty[actorIndex];
            actor.MeaningfulActions = Saturate((long)actor.MeaningfulActions + 1);
        }

        private bool HasAvailableReplacement()
        {
            if (_playerParty == null) return false;
            for (int i = 0; i < _playerParty.Count; i++)
                if (i != ActivePlayerIndex && _playerParty[i].Fighter.Hp > 0) return true;
            return false;
        }

        private static bool ValidPartyStats(MonsterStats stats) => stats.MaxHp>0&&stats.Offence>0&&stats.Defence>=0&&
            !float.IsNaN(stats.CriticalChance)&&!float.IsInfinity(stats.CriticalChance)&&stats.CriticalChance>=0f&&stats.CriticalChance<=.5f;

        private void ActivatePartyFighter(int index)
        {
            var slot = _playerParty[index];
            ActivePlayerIndex = index; _playerDefinition = slot.Definition; PlayerLevel = slot.Level; PlayerStage = slot.Stage;
            _player = slot.Fighter; Skills = slot.Skills; _playerUses = slot.Uses;
        }
    }
}
