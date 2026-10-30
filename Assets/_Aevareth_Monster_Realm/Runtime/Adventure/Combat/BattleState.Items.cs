using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class ItemBattleCheckpoint
    {
        public string mapId,nodeId,enemyId,companionId,starterId,encounterId;
        public BattleSnapshot state;
        public bool IsValid => Token(mapId)&&Token(nodeId)&&Token(enemyId)&&Token(companionId)&&Token(starterId)&&state!=null&&state.IsValid&&(state.version==1||Token(encounterId));
        private static bool Token(string value) => !string.IsNullOrEmpty(value)&&value.Length<=128;
        public ItemBattleCheckpoint Copy() => new ItemBattleCheckpoint{mapId=mapId,nodeId=nodeId,enemyId=enemyId,companionId=companionId,starterId=starterId,encounterId=encounterId,state=state?.Copy()};
    }
    [Serializable]
    public sealed class BattleFighterSnapshot
    {
        public int hp,energy,shield,shieldTurns;
        public int[] statuses;
        internal BattleFighterSnapshot Copy() => new BattleFighterSnapshot{hp=hp,energy=energy,shield=shield,shieldTurns=shieldTurns,statuses=statuses==null?null:(int[])statuses.Clone()};
        internal bool IsValid
        {
            get
            {
                if(hp<=0||energy<0||energy>60||shield<0||shieldTurns<0||shieldTurns>5||statuses==null||statuses.Length!=Enum.GetValues(typeof(StatusKind)).Length) return false;
                foreach(int turns in statuses) if(turns<0||turns>5) return false;
                return true;
            }
        }
    }
    [Serializable]
    public sealed class BattleMoveSnapshot
    {
        public string id;
        public int uses,cooldown;
        internal BattleMoveSnapshot Copy() => new BattleMoveSnapshot{id=id,uses=uses,cooldown=cooldown};
    }
    [Serializable]
    public sealed class BattleStatsSnapshot
    {
        public int hp,offence,defence;public float critical;
        public bool IsValid=>hp>0&&offence>0&&defence>=0&&!float.IsNaN(critical)&&!float.IsInfinity(critical)&&critical>=0&&critical<=.5f;
        internal MonsterStats Stats=>new MonsterStats(hp,offence,defence,critical);
        internal BattleStatsSnapshot Copy()=>(BattleStatsSnapshot)MemberwiseClone();
        internal static BattleStatsSnapshot From(MonsterStats stats)=>new BattleStatsSnapshot{hp=stats.MaxHp,offence=stats.Offence,defence=stats.Defence,critical=stats.CriticalChance};
    }
    [Serializable]
    public sealed class BattleSnapshot
    {
        public int version=2,seed,randomPosition,turn,playerLevel,enemyLevel,enemySkillSeed;
        public int strategy,difficultyTier,rarity;
        public float captureResistance=1;
        public bool legendary;
        public BattleStatsSnapshot playerStats,enemyStats;
        public CombatRuleSnapshot rules;
        public bool trainer;
        public string message;
        public BattleFighterSnapshot player,enemy;
        public BattleMoveSnapshot[] playerMoves,enemyMoves;
        public bool IsValid => (version==1||version==2)&&
            (version==1||(strategy>=0&&strategy<=4&&difficultyTier>=0&&difficultyTier<=5&&rarity>=0&&rarity<=2&&!float.IsNaN(captureResistance)&&!float.IsInfinity(captureResistance)&&captureResistance>=0&&captureResistance<=3&&playerStats!=null&&playerStats.IsValid&&enemyStats!=null&&enemyStats.IsValid&&rules!=null&&rules.IsValid))&&randomPosition>=0&&randomPosition<=1000000&&turn>=0&&playerLevel>=1&&playerLevel<=100&&enemyLevel>=1&&enemyLevel<=100&&enemySkillSeed>=0&&
            player!=null&&player.IsValid&&enemy!=null&&enemy.IsValid&&ValidMoves(playerMoves,4)&&ValidMoves(enemyMoves,0);
        private static bool ValidMoves(BattleMoveSnapshot[] moves,int required)
        {
            if(moves==null||moves.Length>120||(required>0&&moves.Length!=required)) return false;
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var move in moves) if(move==null||string.IsNullOrEmpty(move.id)||move.id.Length>128||move.uses<0||move.cooldown<0||move.cooldown>100||!ids.Add(move.id)) return false;
            return true;
        }
        public BattleSnapshot Copy()
        {
            var copy=(BattleSnapshot)MemberwiseClone();copy.player=player?.Copy();copy.enemy=enemy?.Copy();copy.playerStats=playerStats?.Copy();copy.enemyStats=enemyStats?.Copy();copy.rules=rules?.Copy();
            copy.playerMoves=CopyMoves(playerMoves);copy.enemyMoves=CopyMoves(enemyMoves);return copy;
        }
        private static BattleMoveSnapshot[] CopyMoves(BattleMoveSnapshot[] source)
        { if(source==null)return null;var copy=new BattleMoveSnapshot[source.Length];for(int i=0;i<source.Length;i++)copy[i]=source[i]?.Copy();return copy; }
    }

    public sealed partial class BattleState
    {
        // A fork shares an immutable random tape, but has its own cursor. Failed save
        // previews never consume the live cursor and retain System.Random(seed)'s stream.
        private sealed class BattleRandom
        {
            private sealed class Tape
            {
                internal readonly int Seed;
                internal readonly Random Source;
                internal readonly List<double> Values=new List<double>();
                internal Tape(int seed){Seed=seed;Source=new Random(seed);}
            }
            private readonly Tape _tape;
            internal int Position { get; private set; }
            internal int Seed => _tape.Seed;
            internal BattleRandom(int seed){_tape=new Tape(seed);}
            private BattleRandom(Tape tape,int position){_tape=tape;Position=position;}
            internal double NextDouble()
            {
                if(Position==_tape.Values.Count)_tape.Values.Add(_tape.Source.NextDouble());
                return _tape.Values[Position++];
            }
            internal BattleRandom Copy()=>new BattleRandom(_tape,Position);
            internal static BattleRandom Restore(int seed,int position)
            {var random=new BattleRandom(seed);for(int i=0;i<position;i++)random.NextDouble();return random;}
        }

        public string ItemUseError(ItemDefinition item)
        {
            if(item==null||!item.IsValid) return "This item is unavailable.";
            if(IsOver) return "This battle has ended.";
            switch(item.Effect)
            {
                case ItemEffect.Heal:return PlayerHp<=0?"This potion cannot revive a fainted monster.":PlayerHp>=PlayerMaxHp?"Your companion already has full HP.":string.Empty;
                case ItemEffect.Capture:return !item.IsPrism?"Choose an elemental Prism.":_isTrainer?"A trainer's companion cannot be captured.":string.Empty;
                case ItemEffect.Empower:return GetStatusTurns(false,StatusKind.Empower)>0?"Empower is already active.":string.Empty;
                case ItemEffect.Weaken:return GetStatusTurns(true,StatusKind.Weaken)>0?"Weaken is already active.":string.Empty;
                default:return "This item is unavailable.";
            }
        }
        internal bool TryUseItem(ItemDefinition item)
        {
            if(ItemUseError(item).Length>0)return false;
            if(item.Effect==ItemEffect.Capture)
            { ResolveCapture(PrismChance(item.PrismElement));return true; }
            BeginTurn();LastMessage=_player.Name+" used "+item.DisplayName+".";
            if(item.Effect==ItemEffect.Heal)
            {
                int amount=(int)Math.Min(PlayerMaxHp-PlayerHp,Math.Max(1L,((long)PlayerMaxHp*item.Percent+99)/100));
                _player.Hp+=amount;LastPlayerHealing=amount;LastMessage+=" Restored "+amount+" HP.";
            }
            else if(item.Effect==ItemEffect.Empower)_player.StatusTurns[(int)StatusKind.Empower]=item.DurationTurns;
            else if(item.Effect==ItemEffect.Weaken)_enemy.StatusTurns[(int)StatusKind.Weaken]=item.DurationTurns;
            CompleteTurn();return true;
        }
        internal BattleState CopyForTransaction()
        {
            var copy=(BattleState)MemberwiseClone();copy._player=CopyFighter(_player);copy._enemy=CopyFighter(_enemy);copy._random=_random.Copy();
            copy._playerCooldowns=new Dictionary<string,int>(_playerCooldowns,StringComparer.Ordinal);copy._enemyCooldowns=new Dictionary<string,int>(_enemyCooldowns,StringComparer.Ordinal);
            copy._playerUses=new Dictionary<string,int>(_playerUses,StringComparer.Ordinal);copy._enemyUses=new Dictionary<string,int>(_enemyUses,StringComparer.Ordinal);return copy;
        }
        private static Fighter CopyFighter(Fighter source)
        {return new Fighter(source){Hp=source.Hp,Energy=source.Energy,Shield=source.Shield,ShieldTurns=source.ShieldTurns};}
        internal void PublishTransaction(BattleState source)
        {
            _player=source._player;_enemy=source._enemy;_random=source._random;
            _playerCooldowns=source._playerCooldowns;_enemyCooldowns=source._enemyCooldowns;_playerUses=source._playerUses;_enemyUses=source._enemyUses;
            IsOver=source.IsOver;Victory=source.Victory;Captured=source.Captured;LastMessage=source.LastMessage;TurnNumber=source.TurnNumber;
            EnemyIntent=source.EnemyIntent;EnemyIntentSkill=source.EnemyIntentSkill;LastPlayerSkill=source.LastPlayerSkill;LastEnemySkill=source.LastEnemySkill;
            LastEnemyActed=source.LastEnemyActed;LastPlayerCritical=source.LastPlayerCritical;LastEnemyCritical=source.LastEnemyCritical;
            LastPlayerDamage=source.LastPlayerDamage;LastEnemyDamage=source.LastEnemyDamage;LastPlayerShieldAbsorbed=source.LastPlayerShieldAbsorbed;LastEnemyShieldAbsorbed=source.LastEnemyShieldAbsorbed;
            LastPlayerHealing=source.LastPlayerHealing;LastEnemyHealing=source.LastEnemyHealing;LastPlayerPoisonDamage=source.LastPlayerPoisonDamage;LastEnemyPoisonDamage=source.LastEnemyPoisonDamage;
            PlayerHpAfterPlayerAction=source.PlayerHpAfterPlayerAction;EnemyHpAfterPlayerAction=source.EnemyHpAfterPlayerAction;
        }
        internal BattleSnapshot CaptureSnapshot()
        {
            return new BattleSnapshot{seed=_random.Seed,randomPosition=_random.Position,turn=TurnNumber,playerLevel=PlayerLevel,enemyLevel=EnemyLevel,enemySkillSeed=EnemySkillSeed,
                trainer=_isTrainer,message=LastMessage,player=SnapshotFighter(_player),enemy=SnapshotFighter(_enemy),
                strategy=(int)Strategy,difficultyTier=DifficultyTier,rarity=EnemyRarity,captureResistance=CaptureResistance,legendary=Legendary,
                playerStats=BattleStatsSnapshot.From(_player.Stats),enemyStats=BattleStatsSnapshot.From(_enemy.Stats),rules=_rules.Copy(),
                playerMoves=SnapshotMoves(Skills,_playerUses,_playerCooldowns),enemyMoves=SnapshotMoves(_enemySkills,_enemyUses,_enemyCooldowns)};
        }
        private static BattleFighterSnapshot SnapshotFighter(Fighter fighter)=>new BattleFighterSnapshot{hp=fighter.Hp,energy=fighter.Energy,shield=fighter.Shield,shieldTurns=fighter.ShieldTurns,statuses=(int[])fighter.StatusTurns.Clone()};
        private static BattleMoveSnapshot[] SnapshotMoves(IReadOnlyList<BattleSkill> skills,Dictionary<string,int> uses,Dictionary<string,int> cooldowns)
        {var moves=new BattleMoveSnapshot[skills.Count];for(int i=0;i<skills.Count;i++)moves[i]=new BattleMoveSnapshot{id=skills[i].Id,uses=uses[skills[i].Id],cooldown=cooldowns[skills[i].Id]};return moves;}
        internal static BattleState RestoreSnapshot(BattleSnapshot state,MonsterDefinition player,MonsterDefinition enemy,MonsterStats stats)
        {
            if(state==null||!state.IsValid)throw new ArgumentException("This battle checkpoint is invalid.");
            var skills=new List<BattleSkill>();foreach(var move in state.playerMoves){var skill=BattleSkills.Find(move.id);if(skill==null)throw new ArgumentException("A saved battle move is unavailable.");skills.Add(skill);}
            var enemyEquipment=new List<BattleSkill>();foreach(var move in state.enemyMoves){var skill=BattleSkills.Find(move.id);if(skill==null)throw new ArgumentException("A saved enemy move is unavailable.");enemyEquipment.Add(skill);}
            MonsterStats frozen=state.version>=2?state.playerStats.Stats:stats;
            var battle=new BattleState(player,enemy,state.trainer,state.seed,state.playerLevel,state.enemyLevel,Math.Min(state.player.hp,frozen.MaxHp),frozen,skills,null,state.enemySkillSeed,
                state.version>=2?(MonsterStats?)state.enemyStats.Stats:MonsterStats.LegacyFor(enemy,state.enemyLevel,default),
                state.version>=2?(EnemyStrategy)state.strategy:EnemyStrategy.Balanced,state.difficultyTier,state.version>=2?state.captureResistance:1,state.legendary,state.version>=2?state.rules:new CombatRuleSnapshot{version=1},true,enemyEquipment,true);
            if(state.version>=2)battle.EnemyRarity=state.rarity;
            RestoreFighter(state.player,battle._player);RestoreFighter(state.enemy,battle._enemy);
            RestoreMoves(state.playerMoves,battle.Skills,battle._playerUses,battle._playerCooldowns);RestoreMoves(state.enemyMoves,battle._enemySkills,battle._enemyUses,battle._enemyCooldowns);
            battle._random=BattleRandom.Restore(state.seed,state.randomPosition);battle.TurnNumber=state.turn;battle.LastMessage=state.message;
            battle.SnapshotPlayerPhase();battle.PlanEnemyIntent();return battle;
        }
        private static void RestoreFighter(BattleFighterSnapshot snapshot,Fighter fighter)
        {
            if(snapshot.hp>fighter.Stats.MaxHp)throw new ArgumentException("Saved battle health exceeds the companion's maximum.");
            fighter.Hp=snapshot.hp;fighter.Energy=snapshot.energy;fighter.Shield=snapshot.shield;fighter.ShieldTurns=snapshot.shieldTurns;Array.Copy(snapshot.statuses,fighter.StatusTurns,fighter.StatusTurns.Length);
        }
        private static void RestoreMoves(BattleMoveSnapshot[] saved,IReadOnlyList<BattleSkill> skills,Dictionary<string,int> uses,Dictionary<string,int> cooldowns)
        {
            if(saved.Length!=skills.Count)throw new ArgumentException("Saved battle moves have changed.");
            foreach(var move in saved)
            {
                BattleSkill found=null;foreach(var skill in skills)if(skill.Id==move.id){found=skill;break;}
                if(found==null||move.uses>found.MaxUses)throw new ArgumentException("Saved battle moves are unavailable.");
                uses[move.id]=move.uses;cooldowns[move.id]=move.cooldown;
            }
        }
    }
}
