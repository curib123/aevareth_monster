using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class ItemBattleCheckpoint
    {
        public string mapId,nodeId,enemyId,companionId,starterId,encounterId;
        public string scenarioOccurrenceId;
        public string endlessOccurrenceId;
        // Set only while migrating an accepted pre-rebalance checkpoint; cleared with that battle.
        public bool legacyCampaignBalance;
        public BattleSnapshot state;
        public bool IsValid => Token(mapId)&&Token(nodeId)&&Token(enemyId)&&Token(companionId)&&Token(starterId)&&state!=null&&state.IsValid&&(state.version==1||Token(encounterId))&&WorldProgress.ValidScenarioId(scenarioOccurrenceId,true)&&WorldProgress.ValidScenarioId(endlessOccurrenceId,true);
        private static bool Token(string value) => !string.IsNullOrEmpty(value)&&value.Length<=128;
        public ItemBattleCheckpoint Copy() => new ItemBattleCheckpoint{mapId=mapId,nodeId=nodeId,enemyId=enemyId,companionId=companionId,starterId=starterId,encounterId=encounterId,scenarioOccurrenceId=scenarioOccurrenceId,endlessOccurrenceId=endlessOccurrenceId,legacyCampaignBalance=legacyCampaignBalance,state=state?.Copy()};
    }
    [Serializable]
    public sealed class BattleFighterSnapshot
    {
        public int hp,energy,shield,shieldTurns;
        public int[] statuses;
        // Missing fields in older saves represent the original turn-only rules.
        public int shieldHits;
        public int[] statusHits;
        // Missing in older saves: no elemental condition and an ordinary shield.
        public int condition,conditionTurns,shieldReflect;
        public int conditionHits;
        // Older checkpoints stored the only active source in supportSkillId.
        public string supportSkillId, debuffSkillId, shieldSkillId;
        internal BattleFighterSnapshot Copy() => new BattleFighterSnapshot{hp=hp,energy=energy,shield=shield,shieldTurns=shieldTurns,statuses=statuses==null?null:(int[])statuses.Clone(),shieldHits=shieldHits,statusHits=statusHits==null?null:(int[])statusHits.Clone(),
            condition=condition,conditionTurns=conditionTurns,shieldReflect=shieldReflect,conditionHits=conditionHits,
            supportSkillId=supportSkillId,debuffSkillId=debuffSkillId,shieldSkillId=shieldSkillId};
        internal bool IsValid => Valid(false);
        internal bool Valid(bool allowFainted)
        {
            if(hp<0||(!allowFainted&&hp==0)||energy<0||energy>60||shield<0||shieldTurns<0||shieldTurns>5||statuses==null||statuses.Length!=Enum.GetValues(typeof(StatusKind)).Length) return false;
            foreach(int turns in statuses) if(turns<0||turns>5) return false;
            if(shieldHits<0||shieldHits>100||(shieldHits>0&&(shield<=0||shieldTurns!=1)))return false;
            if(!Enum.IsDefined(typeof(ElementalCondition),condition)||conditionTurns<0||conditionTurns>SkillEffects.MaxConditionTurns||
                (condition==0)!=(conditionTurns==0)||shieldReflect<0||shieldReflect>40||(shieldReflect>0&&shield<=0))return false;
            if(statusHits!=null)
            {
                if(statusHits.Length!=statuses.Length||statusHits[0]!=0)return false;
                for(int i=1;i<statusHits.Length;i++)
                    if(statusHits[i]<0||statusHits[i]>100||(statusHits[i]>0&&statuses[i]!=1))return false;
            }
            if (conditionHits < 0 || conditionHits > SkillEffects.MaxConditionTurns || conditionHits > 0 && condition == 0 ||
                supportSkillId?.Length > 128 || debuffSkillId?.Length > 128 || shieldSkillId?.Length > 128) return false;
            return true;
        }
    }
    [Serializable]
    public sealed class BattleMoveSnapshot
    {
        public string id;
        public int uses;
        public int maxUses;
        internal BattleMoveSnapshot Copy() => new BattleMoveSnapshot{id=id,uses=uses,maxUses=maxUses};
    }
    [Serializable]
    public struct BattleSkillUnlockSnapshot
    {
        public string id;
        public int level;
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
    public sealed class BattlePartyFighterSnapshot
    {
        public string monsterId;
        public int level,stage;
        public BattleStatsSnapshot stats;
        public BattleFighterSnapshot fighter;
        public BattleMoveSnapshot[] moves;
        public int damageDealt,damageToShield,damageReceived,shieldAbsorbed,healingPerformed,supportActions,meaningfulActions,supportMask;
        internal bool IsValid => !string.IsNullOrEmpty(monsterId) && monsterId.Length <= 128 && level >= 1 && level <= 100 && stage >= 0 && stage <= 5 &&
            stats != null && stats.IsValid && fighter != null && fighter.Valid(true) && fighter.hp <= stats.hp &&
            moves != null && moves.Length > 0 && moves.Length <= 4 && BattleSnapshot.ValidMoves(moves, 0) &&
            damageDealt>=0&&damageToShield>=0&&damageReceived>=0&&shieldAbsorbed>=0&&healingPerformed>=0&&supportActions>=0&&supportActions<=3&&
            meaningfulActions>=0&&supportMask>=0&&supportMask<=7&&
            supportActions==((supportMask&1)!=0?1:0)+((supportMask&2)!=0?1:0)+((supportMask&4)!=0?1:0);
        internal BattlePartyFighterSnapshot Copy() => new BattlePartyFighterSnapshot { monsterId = monsterId, level = level, stage = stage,
            stats = stats?.Copy(), fighter = fighter?.Copy(), moves = BattleSnapshot.CopyMoves(moves),damageDealt=damageDealt,damageToShield=damageToShield,
            damageReceived=damageReceived,shieldAbsorbed=shieldAbsorbed,healingPerformed=healingPerformed,
            supportActions=supportActions,meaningfulActions=meaningfulActions,supportMask=supportMask };
    }
    [Serializable]
    public sealed class BattleEnemyFighterSnapshot
    {
        public string monsterId;
        public int level,stage,skillSeed,strategy,difficultyTier;
        public float captureResistance;
        public BattleStatsSnapshot stats;
        public BattleFighterSnapshot fighter;
        public BattleMoveSnapshot[] moves;
        internal bool IsValid => !string.IsNullOrEmpty(monsterId)&&monsterId.Length<=128&&level>=1&&level<=100&&stage>=0&&stage<=5&&skillSeed>=0&&
            strategy>=0&&strategy<=4&&difficultyTier>=0&&difficultyTier<=5&&
            !float.IsNaN(captureResistance)&&!float.IsInfinity(captureResistance)&&captureResistance>=0&&captureResistance<=3&&
            stats!=null&&stats.IsValid&&fighter!=null&&fighter.Valid(true)&&fighter.hp<=stats.hp&&BattleSnapshot.ValidMoves(moves,0);
        internal BattleEnemyFighterSnapshot Copy()=>new BattleEnemyFighterSnapshot{monsterId=monsterId,level=level,stage=stage,skillSeed=skillSeed,
            strategy=strategy,difficultyTier=difficultyTier,captureResistance=captureResistance,
            stats=stats?.Copy(),fighter=fighter?.Copy(),moves=BattleSnapshot.CopyMoves(moves)};
    }
    [Serializable]
    public sealed class BattleSnapshot
    {
        public int version=2,seed,randomPosition,turn,playerLevel,enemyLevel,enemySkillSeed;
        // Separate from the single/party checkpoint format; zero is a legacy level-derived form.
        public int formVersion,playerStage,enemyStage;
        public int strategy,difficultyTier;
        public int divineCaptureFailures;
        public int endlessChallenge;
        public float captureResistance=1;
        public BattleStatsSnapshot playerStats,enemyStats;
        public CombatRuleSnapshot rules;
        public bool trainer;
        public string message;
        public BattleFighterSnapshot player,enemy;
        public BattleMoveSnapshot[] playerMoves,enemyMoves;
        public bool hasEnemyInstanceSkills;
        public BattleSkillUnlockSnapshot[] enemyInstanceSkills;
        public BattlePartyFighterSnapshot[] playerParty;
        public int activePlayerIndex;
        public int enemyPoisonOwnerIndex=-1;
        public bool needsPlayerReplacement;
        public BattleEnemyFighterSnapshot[] enemyTeam;
        public int activeEnemyIndex;
        public bool IsValid => (version==1||version==2||version==3)&&ValidStage(playerStage)&&ValidStage(enemyStage)&&
            divineCaptureFailures>=0&&divineCaptureFailures<=WorldProgress.MaximumDivineCaptureFailures&&
            endlessChallenge>=0&&endlessChallenge<=(int)EndlessChallengeKind.Rearguard&&
            (version==1||(strategy>=0&&strategy<=4&&difficultyTier>=0&&difficultyTier<=5&&!float.IsNaN(captureResistance)&&!float.IsInfinity(captureResistance)&&captureResistance>=0&&captureResistance<=3&&playerStats!=null&&playerStats.IsValid&&enemyStats!=null&&enemyStats.IsValid&&rules!=null&&rules.IsValid))&&randomPosition>=0&&randomPosition<=1000000&&turn>=0&&playerLevel>=1&&playerLevel<=100&&enemyLevel>=1&&enemyLevel<=100&&enemySkillSeed>=0&&
            player!=null&&player.Valid(version==3&&needsPlayerReplacement)&&enemy!=null&&enemy.IsValid&&
            ValidMoves(playerMoves,0)&&playerMoves.Length>0&&ValidMoves(enemyMoves,0)&&ValidEnemyInstanceSkills()&&
            (version!=3||(ValidParty()&&ValidEnemyTeam()));
        internal void ClampRemovedForms()
        {
            int maximum = MonsterGrowth.MaxEvolutionStage;
            playerStage = Math.Min(playerStage, maximum);
            enemyStage = Math.Min(enemyStage, maximum);
            if (playerParty != null)
                foreach (var member in playerParty)
                    if (member != null) member.stage = Math.Min(member.stage, maximum);
            if (enemyTeam != null)
                foreach (var member in enemyTeam)
                    if (member != null) member.stage = Math.Min(member.stage, maximum);
        }

        private bool ValidStage(int stage) => formVersion == 0 ? stage == 0 : formVersion == 1 && stage >= 1 && stage <= 5;
        private bool ValidEnemyInstanceSkills()
        {
            int count = enemyInstanceSkills?.Length ?? 0;
            if (!hasEnemyInstanceSkills) return count == 0;
            if (trainer || count > ElementalLearnsets.MaximumInstanceSkills) return false;
            int previousLevel = 0;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
            {
                var unlock = enemyInstanceSkills[i];
                if (string.IsNullOrWhiteSpace(unlock.id) || unlock.id.Length > 128 || !ids.Add(unlock.id) ||
                    unlock.level <= previousLevel || !SkillLearning.ValidMilestone(unlock.level))
                    return false;
                foreach (char character in unlock.id)
                    if (char.IsControl(character)) return false;
                previousLevel = unlock.level;
            }
            return true;
        }
        private bool ValidEnemyTeam()
        {
            if(enemyTeam==null||enemyTeam.Length==0)return activeEnemyIndex==0;
            if(!trainer||enemyTeam.Length<1||enemyTeam.Length>4||activeEnemyIndex<0||activeEnemyIndex>=enemyTeam.Length)return false;
            for(int i=0;i<enemyTeam.Length;i++)
            {
                var member=enemyTeam[i];if(member==null||!member.IsValid||!ValidStage(member.stage))return false;
                if(i<activeEnemyIndex&&member.fighter.hp!=0)return false;
                if(i>=activeEnemyIndex&&member.fighter.hp<=0)return false;
            }
            var active=enemyTeam[activeEnemyIndex];
            return SameFighter(active.fighter,enemy)&&SameStats(active.stats,enemyStats)&&SameMoves(active.moves,enemyMoves)&&
                active.level==enemyLevel&&active.stage==enemyStage&&active.skillSeed==enemySkillSeed&&active.strategy==strategy&&active.difficultyTier==difficultyTier&&
                active.captureResistance==captureResistance;
        }
        private bool ValidParty()
        {
            if(playerParty==null||playerParty.Length<1||playerParty.Length>4||activePlayerIndex<0||activePlayerIndex>=playerParty.Length||
                enemyPoisonOwnerIndex < -1 || enemyPoisonOwnerIndex>=playerParty.Length)return false;
            var ids=new HashSet<string>(StringComparer.Ordinal);bool replacement=false;
            for(int i=0;i<playerParty.Length;i++)
            {
                var member=playerParty[i];if(member==null||!member.IsValid||!ValidStage(member.stage)||!ids.Add(member.monsterId))return false;
                if(i!=activePlayerIndex&&member.fighter.hp>0)replacement=true;
            }
            var active=playerParty[activePlayerIndex];
            return SameFighter(active.fighter,player) && SameStats(active.stats,playerStats) && SameMoves(active.moves,playerMoves) && active.level==playerLevel && active.stage==playerStage &&
                (needsPlayerReplacement ? player.hp==0&&replacement : player.hp>0);
        }
        private static bool SameStats(BattleStatsSnapshot a,BattleStatsSnapshot b) => a!=null&&b!=null&&a.hp==b.hp&&
            a.offence==b.offence&&a.defence==b.defence&&a.critical==b.critical;
        private static bool SameFighter(BattleFighterSnapshot a,BattleFighterSnapshot b)
        {
            if(a==null||b==null||a.hp!=b.hp||a.energy!=b.energy||a.shield!=b.shield||a.shieldTurns!=b.shieldTurns||a.shieldHits!=b.shieldHits||
                a.condition!=b.condition||a.conditionTurns!=b.conditionTurns||a.shieldReflect!=b.shieldReflect||
                a.conditionHits!=b.conditionHits||a.supportSkillId!=b.supportSkillId||a.debuffSkillId!=b.debuffSkillId||a.shieldSkillId!=b.shieldSkillId||
                a.statuses==null||b.statuses==null||a.statuses.Length!=b.statuses.Length)return false;
            for(int i=0;i<a.statuses.Length;i++)if(a.statuses[i]!=b.statuses[i]||
                (a.statusHits==null?0:a.statusHits[i])!=(b.statusHits==null?0:b.statusHits[i]))return false;
            return true;
        }
        private static bool SameMoves(BattleMoveSnapshot[] a,BattleMoveSnapshot[] b)
        {
            if(a==null||b==null||a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)if(a[i]==null||b[i]==null||a[i].id!=b[i].id||a[i].uses!=b[i].uses||a[i].maxUses!=b[i].maxUses)return false;
            return true;
        }
        internal static bool ValidMoves(BattleMoveSnapshot[] moves,int required)
        {
            if(moves==null||moves.Length>120||(required>0&&moves.Length!=required)) return false;
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var move in moves) if(move==null||string.IsNullOrEmpty(move.id)||move.id.Length>128||move.uses<0||move.maxUses<0||move.maxUses>99||
                move.maxUses>0&&move.uses>move.maxUses||!ids.Add(move.id)) return false;
            return true;
        }
        public BattleSnapshot Copy()
        {
            var copy=(BattleSnapshot)MemberwiseClone();copy.player=player?.Copy();copy.enemy=enemy?.Copy();copy.playerStats=playerStats?.Copy();copy.enemyStats=enemyStats?.Copy();copy.rules=rules?.Copy();
            copy.playerMoves=CopyMoves(playerMoves);copy.enemyMoves=CopyMoves(enemyMoves);
            copy.enemyInstanceSkills = enemyInstanceSkills == null ? null : (BattleSkillUnlockSnapshot[])enemyInstanceSkills.Clone();
            if(playerParty!=null){copy.playerParty=new BattlePartyFighterSnapshot[playerParty.Length];for(int i=0;i<playerParty.Length;i++)copy.playerParty[i]=playerParty[i]?.Copy();}
            if(enemyTeam!=null){copy.enemyTeam=new BattleEnemyFighterSnapshot[enemyTeam.Length];for(int i=0;i<enemyTeam.Length;i++)copy.enemyTeam[i]=enemyTeam[i]?.Copy();}return copy;
        }
        internal static BattleMoveSnapshot[] CopyMoves(BattleMoveSnapshot[] source)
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

        public const string NotFaintedError="This companion has not fainted.";
        public const string SkillsFullError="This companion's skills already have full uses.";
        public const string NoHarmfulEffectError="This companion has no harmful effect to remove.";

        private string PrismUseError(ItemDefinition item)
        {
            if (!item.IsPrism) return "Choose an elemental Prism.";
            if (_isTrainer) return "A trainer's companion cannot be captured.";
            if (IsRemovedOpponent) return "This companion is unavailable.";
            if (EnemyHp <= 0) return "Only a living monster can be captured.";
            return string.Empty;
        }

        public string ItemUseError(ItemDefinition item) => ItemUseError(item,ActivePlayerIndex);
        public string ItemUseError(ItemDefinition item,int targetPartyIndex)
        {
            if(item==null||!item.IsValid) return "This item is unavailable.";
            if(item.Effect==ItemEffect.LearnSkill) return "Use this item from the companion's Skills tab.";
            if(item.IsFieldOnly) return "Use this item outside battle.";
            if(IsOver) return "This battle has ended.";
            if(NeedsPlayerReplacement) return "Choose another companion first.";
            Fighter target=null;
            if(item.TargetsCompanion)
            {
                if(targetPartyIndex<0||targetPartyIndex>=PlayerPartyCount)return "Choose an equipped companion.";
                target=_playerParty!=null?_playerParty[targetPartyIndex].Fighter:_player;
                if(item.Effect==ItemEffect.Revive){if(target.Hp>0)return NotFaintedError;}
                else if(target.Hp<=0)return "This item cannot revive a fainted monster.";
            }
            switch(item.Effect)
            {
                case ItemEffect.Revive:return string.Empty;
                case ItemEffect.RestoreSkills:return HasFullSkillUses(targetPartyIndex)?SkillsFullError:string.Empty;
                case ItemEffect.Cleanse:return HasHarmfulStatus(target)?string.Empty:NoHarmfulEffectError;
                case ItemEffect.Shield:return target.Shield>0?"A shield is already active.":string.Empty;
                case ItemEffect.Heal:return target.Hp>=target.Stats.MaxHp?"Your companion already has full HP.":string.Empty;
                case ItemEffect.Capture:return PrismUseError(item);
                case ItemEffect.Empower:return target.StatusTurns[(int)StatusKind.Empower]>0?"Empower is already active.":string.Empty;
                case ItemEffect.Weaken:return _enemy.Shield>0?"The opponent's shield would block Weaken.":
                    _enemy.StatusTurns[(int)StatusKind.Weaken]>0?"Weaken is already active.":string.Empty;
                default:return "This item is unavailable.";
            }
        }
        /// <summary>Before the first turn, lowers the opponent to the highest HP at which a <paramref name="prism"/> throw's real
        /// chance exceeds <paramref name="minimum"/>. Returns false, leaving HP unchanged, when no living HP reaches it.</summary>
        internal bool OpenWithCaptureChance(MapElement prism,double minimum)
        {
            if(TurnNumber!=0||IsOver)return false;
            int opening=_enemy.Hp;
            while(_enemy.Hp>1&&PrismChance(prism)<=minimum)_enemy.Hp--;
            if(PrismChance(prism)>minimum)return true;
            _enemy.Hp=opening;return false;
        }
        internal bool TryUseItem(ItemDefinition item) => TryUseItem(item,ActivePlayerIndex);
        internal bool TryUseItem(ItemDefinition item,int targetPartyIndex)
        {
            if(ItemUseError(item,targetPartyIndex).Length>0)return false;
            int actor=ActivePlayerIndex;
            if(item.Effect==ItemEffect.Capture)
            {
                ResolveCapture(PrismChance(item.PrismElement));
                RecordPartyOutcome(actor,false,0);RecordSuccessfulCapture(actor);return true;
            }
            BeginTurn();LastMessage=_player.Name+" used "+item.DisplayName+".";
            Fighter target=item.TargetsCompanion?
                (_playerParty!=null?_playerParty[targetPartyIndex].Fighter:_player):null;
            if(item.Effect==ItemEffect.Heal)
            {
                int amount=(int)Math.Min(target.Stats.MaxHp-target.Hp,Math.Max(1L,((long)target.Stats.MaxHp*item.Percent+99)/100));
                target.Hp+=amount;LastPlayerHealing=amount;LastMessage+=" Restored "+amount+" HP to "+target.Name+".";
            }
            else if(item.Effect==ItemEffect.Revive)
            {
                // A revived companion returns at the item's full percentage with no lingering effects, and counts as healing.
                int amount=(int)Math.Min(target.Stats.MaxHp,Math.Max(1L,((long)target.Stats.MaxHp*item.Percent+99)/100));
                target.ClearStatuses();target.Hp=amount;target.Energy=MaximumEnergy;
                LastPlayerHealing=amount;LastMessage+=" "+target.Name+" was revived with "+amount+" HP.";
            }
            else if(item.Effect==ItemEffect.RestoreSkills)
            {
                RestoreSkillUses(targetPartyIndex,item);
                LastMessage+=" "+target.Name+"'s skills were fully restored.";
            }
            else if(item.Effect==ItemEffect.Cleanse)
            {
                ClearDebuff(target);
                LastMessage+=" "+target.Name+" was cleansed.";
            }
            else if(item.Effect==ItemEffect.Shield)
            {
                ClearShield(target);
                target.ShieldSkillId=item.Id;
                target.Shield=Saturate(Math.Max(1L,(long)target.Stats.MaxHp*item.Percent/100));
                target.ShieldHits=0;target.ShieldTurns=item.DurationTurns;
                LastMessage+=" A shield protects "+target.Name+" for "+item.DurationTurns+(item.DurationTurns==1?" turn.":" turns.");
            }
            else if(item.Effect==ItemEffect.Empower)
            {
                ClearCategory(target, Buffs);
                target.BuffSkillId=item.Id;
                target.StatusTurns[(int)StatusKind.Empower]=item.DurationTurns;
                target.StatusHits[(int)StatusKind.Empower]=0;
                LastMessage+=" "+target.Name+" gained Empower.";
            }
            else if(item.Effect==ItemEffect.Weaken)
            {
                ClearDebuff(_enemy);
                _enemy.DebuffSkillId=item.Id;
                _enemy.StatusTurns[(int)StatusKind.Weaken]=item.DurationTurns;
            }
            int support=item.Effect==ItemEffect.Empower?2:item.Effect==ItemEffect.Weaken?4:item.Effect==ItemEffect.Shield?1:0;
            CompleteTurn();RecordPartyOutcome(actor,true,support);return true;
        }
        private bool HasFullSkillUses(int partyIndex)
        {
            var skills=_playerParty!=null?_playerParty[partyIndex].Skills:Skills;
            var uses=_playerParty!=null?_playerParty[partyIndex].Uses:_playerUses;
            foreach(var skill in skills)if(uses[skill.Id]<skill.MaxUses)return false;
            return true;
        }
        private void RestoreSkillUses(int partyIndex,ItemDefinition item)
        {
            var skills=_playerParty!=null?_playerParty[partyIndex].Skills:Skills;
            var uses=_playerParty!=null?_playerParty[partyIndex].Uses:_playerUses;
            foreach(var skill in skills)uses[skill.Id]=Math.Min(skill.MaxUses,uses[skill.Id]+item.SkillUsesRestored(skill));
        }
        private static bool HasHarmfulStatus(Fighter fighter)=>fighter.Condition!=ElementalCondition.None||fighter.StatusTurns[(int)StatusKind.Poison]>0||
            fighter.StatusTurns[(int)StatusKind.Weaken]>0||fighter.StatusTurns[(int)StatusKind.Sunder]>0;
        internal BattleState CopyForTransaction()
        {
            var copy=(BattleState)MemberwiseClone();copy._player=CopyFighter(_player);copy._enemy=CopyFighter(_enemy);copy._random=_random.Copy();
            copy._captureHits=false;copy._playerHitFrames=copy._enemyHitFrames=null;copy._hitOutcome=null;
            copy._playerUses=new Dictionary<string,int>(_playerUses,StringComparer.Ordinal);copy._enemyUses=new Dictionary<string,int>(_enemyUses,StringComparer.Ordinal);
            if(_playerParty!=null)
            {
                copy._playerParty=new List<PartyFighter>(_playerParty.Count);
                foreach(var slot in _playerParty)copy._playerParty.Add(slot.Copy());
                copy.ActivatePartyFighter(ActivePlayerIndex);
            }
            if(_enemyTeam!=null)
            {
                copy._enemyTeam=new List<EnemyFighter>(_enemyTeam.Count);
                foreach(var slot in _enemyTeam)copy._enemyTeam.Add(slot.Copy());
                copy.ActivateEnemyFighter(ActiveEnemyIndex);
            }
            return copy;
        }
        private static Fighter CopyFighter(Fighter source)
        {return new Fighter(source){Hp=source.Hp,Energy=source.Energy,Shield=source.Shield,ShieldTurns=source.ShieldTurns,ShieldHits=source.ShieldHits};}
        internal void PublishTransaction(BattleState source)
        {
            _player=source._player;_enemy=source._enemy;_random=source._random;
            _playerUses=source._playerUses;_enemyUses=source._enemyUses;
            _playerParty=source._playerParty;_playerDefinition=source._playerDefinition;PlayerLevel=source.PlayerLevel;PlayerStage=source.PlayerStage;Skills=source.Skills;
            ActivePlayerIndex=source.ActivePlayerIndex;NeedsPlayerReplacement=source.NeedsPlayerReplacement;_enemyPoisonOwnerIndex=source._enemyPoisonOwnerIndex;
            _enemyTeam=source._enemyTeam;_enemyDefinition=source._enemyDefinition;ActiveEnemyIndex=source.ActiveEnemyIndex;
            EnemyLevel=source.EnemyLevel;EnemyStage=source.EnemyStage;EnemySkillSeed=source.EnemySkillSeed;Strategy=source.Strategy;DifficultyTier=source.DifficultyTier;
            CaptureResistance=source.CaptureResistance;DivineCaptureFailures=source.DivineCaptureFailures;Challenge=source.Challenge;_enemySkills=source._enemySkills;
            LastEnemyReplaced=source.LastEnemyReplaced;LastDefeatedEnemy=source.LastDefeatedEnemy;_lastEnemyPoisonOwnerIndex=source._lastEnemyPoisonOwnerIndex;
            IsOver=source.IsOver;Victory=source.Victory;Captured=source.Captured;LastMessage=source.LastMessage;TurnNumber=source.TurnNumber;
            EnemyIntent=source.EnemyIntent;EnemyIntentSkill=source.EnemyIntentSkill;LastPlayerSkill=source.LastPlayerSkill;LastEnemySkill=source.LastEnemySkill;
            LastEnemyActed=source.LastEnemyActed;LastPlayerCritical=source.LastPlayerCritical;LastEnemyCritical=source.LastEnemyCritical;
            LastPlayerDamage=source.LastPlayerDamage;LastEnemyDamage=source.LastEnemyDamage;LastPlayerShieldAbsorbed=source.LastPlayerShieldAbsorbed;LastEnemyShieldAbsorbed=source.LastEnemyShieldAbsorbed;
            LastPlayerHealing=source.LastPlayerHealing;LastEnemyHealing=source.LastEnemyHealing;LastPlayerPoisonDamage=source.LastPlayerPoisonDamage;LastEnemyPoisonDamage=source.LastEnemyPoisonDamage;
            LastPlayerHits=source.LastPlayerHits;LastEnemyHits=source.LastEnemyHits;LastPlayerCombo=source.LastPlayerCombo;LastEnemyCombo=source.LastEnemyCombo;
            LastPlayerDebuffBlocked = source.LastPlayerDebuffBlocked; LastEnemyDebuffBlocked = source.LastEnemyDebuffBlocked;
            LastPlayerDebuffApplied = source.LastPlayerDebuffApplied; LastEnemyDebuffApplied = source.LastEnemyDebuffApplied;
            LastPlayerReflected=source.LastPlayerReflected;LastEnemyReflected=source.LastEnemyReflected;LastPlayerBurnDamage=source.LastPlayerBurnDamage;
            LastEnemyBurnDamage=source.LastEnemyBurnDamage;LastPlayerDisrupted=source.LastPlayerDisrupted;LastEnemyDisrupted=source.LastEnemyDisrupted;
            PlayerHpAfterPlayerAction=source.PlayerHpAfterPlayerAction;EnemyHpAfterPlayerAction=source.EnemyHpAfterPlayerAction;
            _playerStatusAfterPlayerAction=source._playerStatusAfterPlayerAction;_enemyStatusAfterPlayerAction=source._enemyStatusAfterPlayerAction;
        }
        internal BattleSnapshot CaptureSnapshot()
        {
            var snapshot=new BattleSnapshot{seed=_random.Seed,randomPosition=_random.Position,turn=TurnNumber,playerLevel=PlayerLevel,enemyLevel=EnemyLevel,enemySkillSeed=EnemySkillSeed,
                formVersion=1,playerStage=PlayerStage,enemyStage=EnemyStage,
                trainer=_isTrainer,message=LastMessage,player=SnapshotFighter(_player),enemy=SnapshotFighter(_enemy),
                strategy=(int)Strategy,difficultyTier=DifficultyTier,captureResistance=CaptureResistance,divineCaptureFailures=DivineCaptureFailures,endlessChallenge=(int)Challenge,
                playerStats=BattleStatsSnapshot.From(_player.Stats),enemyStats=BattleStatsSnapshot.From(_enemy.Stats),rules=_rules.Copy(),
                playerMoves=SnapshotMoves(Skills,_playerUses),enemyMoves=SnapshotMoves(_enemySkills,_enemyUses)};
            if (EnemyInstanceSkillUnlocks != null)
            {
                snapshot.hasEnemyInstanceSkills = true;
                snapshot.enemyInstanceSkills = new BattleSkillUnlockSnapshot[EnemyInstanceSkillUnlocks.Count];
                for (int i = 0; i < snapshot.enemyInstanceSkills.Length; i++)
                {
                    var unlock = EnemyInstanceSkillUnlocks[i];
                    snapshot.enemyInstanceSkills[i] = new BattleSkillUnlockSnapshot { id = unlock.SkillId, level = unlock.Level };
                }
            }
            if(_playerParty!=null)
            {
                snapshot.version=3;snapshot.activePlayerIndex=ActivePlayerIndex;snapshot.needsPlayerReplacement=NeedsPlayerReplacement;snapshot.enemyPoisonOwnerIndex=_enemyPoisonOwnerIndex;
                snapshot.playerParty=new BattlePartyFighterSnapshot[_playerParty.Count];
                for(int i=0;i<_playerParty.Count;i++)
                {
                    var slot=_playerParty[i];snapshot.playerParty[i]=new BattlePartyFighterSnapshot{monsterId=slot.Definition.Id,level=slot.Level,stage=slot.Stage,
                        stats=BattleStatsSnapshot.From(slot.Fighter.Stats),fighter=SnapshotFighter(slot.Fighter),moves=SnapshotMoves(slot.Skills,slot.Uses),
                        damageDealt=slot.DamageDealt,damageToShield=slot.DamageToShield,damageReceived=slot.DamageReceived,shieldAbsorbed=slot.ShieldAbsorbed,healingPerformed=slot.HealingPerformed,
                        supportActions=slot.SupportActions,meaningfulActions=slot.MeaningfulActions,supportMask=slot.SupportMask};
                }
            }
            if(_enemyTeam!=null)
            {
                snapshot.activeEnemyIndex=ActiveEnemyIndex;snapshot.enemyTeam=new BattleEnemyFighterSnapshot[_enemyTeam.Count];
                for(int i=0;i<_enemyTeam.Count;i++)
                {
                    var slot=_enemyTeam[i];snapshot.enemyTeam[i]=new BattleEnemyFighterSnapshot{monsterId=slot.Definition.Id,level=slot.Level,stage=slot.Stage,skillSeed=slot.SkillSeed,
                        strategy=(int)slot.Strategy,difficultyTier=slot.DifficultyTier,captureResistance=slot.CaptureResistance,
                        stats=BattleStatsSnapshot.From(slot.Fighter.Stats),fighter=SnapshotFighter(slot.Fighter),moves=SnapshotMoves(slot.Skills,slot.Uses)};
                }
            }
            return snapshot;
        }
        private static BattleFighterSnapshot SnapshotFighter(Fighter fighter)=>new BattleFighterSnapshot{hp=fighter.Hp,energy=fighter.Energy,shield=fighter.Shield,shieldTurns=fighter.ShieldTurns,statuses=(int[])fighter.StatusTurns.Clone(),shieldHits=fighter.ShieldHits,statusHits=(int[])fighter.StatusHits.Clone(),
            condition=(int)fighter.Condition,conditionTurns=fighter.ConditionTurns,shieldReflect=fighter.ShieldReflect,
            conditionHits=fighter.ConditionHits,supportSkillId=fighter.BuffSkillId,debuffSkillId=fighter.DebuffSkillId,
            shieldSkillId=fighter.ShieldSkillId};
        private static BattleMoveSnapshot[] SnapshotMoves(IReadOnlyList<BattleSkill> skills,Dictionary<string,int> uses)
        {var moves=new BattleMoveSnapshot[skills.Count];for(int i=0;i<skills.Count;i++)moves[i]=new BattleMoveSnapshot{id=skills[i].Id,uses=uses[skills[i].Id],maxUses=skills[i].MaxUses};return moves;}
        internal static BattleState RestoreSnapshot(BattleSnapshot state,MonsterDefinition player,MonsterDefinition enemy,MonsterStats stats) =>
            RestoreSnapshotWithInstanceSkills(state,player,enemy,stats,null);

        internal static BattleState RestoreSnapshotWithInstanceSkills(BattleSnapshot state,MonsterDefinition player,MonsterDefinition enemy,MonsterStats stats,
            IReadOnlyList<InstanceSkillUnlock> playerInstanceSkills)
        {
            if(state==null||!state.IsValid)throw new ArgumentException("This battle checkpoint is invalid.");
            if(state.version==3)throw new ArgumentException("A party checkpoint requires all saved party companions.");
            MonsterStats frozen=state.version>=2?state.playerStats.Stats:stats;
            var skills=SavedSkills(state.playerMoves,player,state.playerLevel,frozen,playerInstanceSkills);
            var enemyStats=state.version>=2?state.enemyStats.Stats:MonsterStats.LegacyFor(enemy,state.enemyLevel,default);
            var enemyInstanceSkills=RestoreEnemyInstanceSkills(state);
            var enemyEquipment=SavedSkills(state.enemyMoves,enemy,state.enemyLevel,enemyStats,enemyInstanceSkills);
            var battle=new BattleState(player,enemy,state.trainer,state.seed,state.playerLevel,state.enemyLevel,Math.Min(state.player.hp,frozen.MaxHp),frozen,skills,null,state.enemySkillSeed,
                state.version>=2?(MonsterStats?)state.enemyStats.Stats:MonsterStats.LegacyFor(enemy,state.enemyLevel,default),
                state.version>=2?(EnemyStrategy)state.strategy:EnemyStrategy.Balanced,state.difficultyTier,state.version>=2?state.captureResistance:1,state.version>=2?state.rules:new CombatRuleSnapshot{version=1},true,enemyEquipment,true,
                playerStage:state.playerStage,enemyStage:state.enemyStage,playerInstanceSkills:playerInstanceSkills,enemyInstanceSkills:enemyInstanceSkills);
            RestoreFighter(state.player,battle._player);RestoreFighter(state.enemy,battle._enemy);
            RestoreMoves(state.playerMoves,battle.Skills,battle._playerUses);RestoreMoves(state.enemyMoves,battle._enemySkills,battle._enemyUses);
            battle._random=BattleRandom.Restore(state.seed,state.randomPosition);battle.TurnNumber=state.turn;battle.LastMessage=state.message;
            battle.SetDivineCaptureFailures(state.divineCaptureFailures);
            battle.Challenge=(EndlessChallengeKind)state.endlessChallenge;
            battle.SnapshotPlayerPhase();battle.PlanEnemyIntent();return battle;
        }
        internal static BattleState RestorePartySnapshot(BattleSnapshot state,MonsterDefinition enemy,IReadOnlyList<MonsterDefinition> definitions) =>
            RestorePartySnapshotWithInstanceSkills(state,enemy,definitions,null);

        internal static BattleState RestorePartySnapshotWithInstanceSkills(BattleSnapshot state,MonsterDefinition enemy,IReadOnlyList<MonsterDefinition> definitions,
            Func<string, IReadOnlyList<InstanceSkillUnlock>> instanceSkillsFor)
        {
            if(state==null||state.version!=3||!state.IsValid||definitions==null)
                throw new ArgumentException("This party checkpoint is invalid.");
            var byId=new Dictionary<string,MonsterDefinition>(StringComparer.Ordinal);
            foreach(var definition in definitions)
                if(definition!=null&&!string.IsNullOrEmpty(definition.Id)&&!byId.ContainsKey(definition.Id))byId.Add(definition.Id,definition);
            var active=state.playerParty[state.activePlayerIndex];
            if(!byId.TryGetValue(active.monsterId,out var activeDefinition))throw new ArgumentException("A saved party companion is unavailable.");
            MonsterDefinition activeEnemy=enemy;
            if(state.enemyTeam!=null&&state.enemyTeam.Length>0)
            {
                if(enemy==null||state.enemyTeam[0].monsterId!=enemy.Id)throw new ArgumentException("The saved trainer no longer matches the encounter.");
                var id=state.enemyTeam[state.activeEnemyIndex].monsterId;
                if(id==enemy.Id)activeEnemy=enemy;
                else if(!byId.TryGetValue(id,out activeEnemy))throw new ArgumentException("A saved trainer companion is unavailable.");
            }
            var activeInstanceSkills=instanceSkillsFor?.Invoke(active.monsterId);
            var activeSkills=SavedSkills(active.moves,activeDefinition,active.level,active.stats.Stats,activeInstanceSkills);
            var enemyInstanceSkills=RestoreEnemyInstanceSkills(state);
            var enemySkills=SavedSkills(state.enemyMoves,activeEnemy,state.enemyLevel,state.enemyStats.Stats,enemyInstanceSkills);
            var battle=new BattleState(activeDefinition,activeEnemy,state.trainer,state.seed,active.level,state.enemyLevel,
                Math.Max(1,active.fighter.hp),active.stats.Stats,activeSkills,null,state.enemySkillSeed,state.enemyStats.Stats,
                (EnemyStrategy)state.strategy,state.difficultyTier,state.captureResistance,state.rules,true,enemySkills,true,
                playerStage:state.playerStage,enemyStage:state.enemyStage,playerInstanceSkills:activeInstanceSkills,enemyInstanceSkills:enemyInstanceSkills);
            RestoreFighter(state.enemy,battle._enemy);
            RestoreMoves(state.enemyMoves,battle._enemySkills,battle._enemyUses);
            battle._playerParty=new List<PartyFighter>(state.playerParty.Length);
            foreach(var saved in state.playerParty)
            {
                if(!byId.TryGetValue(saved.monsterId,out var definition))throw new ArgumentException("A saved party companion is unavailable.");
                ValidateMonster(definition,nameof(definitions));
                int stage=definition.ResolveCompanionEvolutionStage(saved.level,saved.stage);
                var fighter=new Fighter(definition,saved.stats.Stats,battle._rules,stage);RestoreFighter(saved.fighter,fighter);
                var skills=SavedSkills(saved.moves,definition,saved.level,saved.stats.Stats,instanceSkillsFor?.Invoke(saved.monsterId));
                var uses=new Dictionary<string,int>(StringComparer.Ordinal);
                foreach(var skill in skills)uses.Add(skill.Id,skill.MaxUses);
                RestoreMoves(saved.moves,skills,uses);
                battle._playerParty.Add(new PartyFighter{Definition=definition,Level=saved.level,Stage=stage,Fighter=fighter,Skills=skills,Uses=uses,
                    DamageDealt=saved.damageDealt,DamageToShield=saved.damageToShield,DamageReceived=saved.damageReceived,ShieldAbsorbed=saved.shieldAbsorbed,HealingPerformed=saved.healingPerformed,
                    SupportActions=saved.supportActions,MeaningfulActions=saved.meaningfulActions,SupportMask=saved.supportMask});
            }
            battle.ActivatePartyFighter(state.activePlayerIndex);battle.NeedsPlayerReplacement=state.needsPlayerReplacement;
            battle._enemyPoisonOwnerIndex=state.enemyPoisonOwnerIndex;
            if(state.enemyTeam!=null&&state.enemyTeam.Length>0)
            {
                battle._enemyTeam=new List<EnemyFighter>(state.enemyTeam.Length);
                foreach(var saved in state.enemyTeam)
                {
                    MonsterDefinition definition;
                    if(saved.monsterId==enemy.Id)definition=enemy;
                    else if(!byId.TryGetValue(saved.monsterId,out definition))throw new ArgumentException("A saved trainer companion is unavailable.");
                    ValidateMonster(definition,nameof(definitions));
                    int stage=definition.ResolveEvolutionStage(saved.level,saved.stage);
                    var fighter=new Fighter(definition,saved.stats.Stats,battle._rules,stage);RestoreFighter(saved.fighter,fighter);
                    var skills=SavedSkills(saved.moves,definition,saved.level,saved.stats.Stats);var uses=new Dictionary<string,int>(StringComparer.Ordinal);
                    foreach(var skill in skills)uses.Add(skill.Id,skill.MaxUses);
                    RestoreMoves(saved.moves,skills,uses);
                    battle._enemyTeam.Add(new EnemyFighter{Definition=definition,Level=saved.level,Stage=stage,SkillSeed=saved.skillSeed,Strategy=(EnemyStrategy)saved.strategy,
                        DifficultyTier=saved.difficultyTier,CaptureResistance=saved.captureResistance,
                        Fighter=fighter,Skills=skills,Uses=uses});
                }
                battle.ActivateEnemyFighter(state.activeEnemyIndex);
            }
            battle._random=BattleRandom.Restore(state.seed,state.randomPosition);battle.TurnNumber=state.turn;battle.LastMessage=state.message;
            battle.SetDivineCaptureFailures(state.divineCaptureFailures);
            battle.Challenge=(EndlessChallengeKind)state.endlessChallenge;
            battle.SnapshotPlayerPhase();battle.PlanEnemyIntent();return battle;
        }
        private static IReadOnlyList<InstanceSkillUnlock> RestoreEnemyInstanceSkills(BattleSnapshot state)
        {
            if (!state.hasEnemyInstanceSkills) return null;
            var unlocks = new InstanceSkillUnlock[state.enemyInstanceSkills?.Length ?? 0];
            for (int i = 0; i < unlocks.Length; i++)
            {
                var saved = state.enemyInstanceSkills[i];
                unlocks[i] = new InstanceSkillUnlock(saved.id, saved.level);
            }
            return unlocks;
        }
        private static IReadOnlyList<BattleSkill> SavedSkills(BattleMoveSnapshot[] saved,MonsterDefinition monster,int level,MonsterStats stats,
            IReadOnlyList<InstanceSkillUnlock> instanceSkills = null)
        {
            var skills=new List<BattleSkill>();
            int slotCount = Math.Min(4, saved.Length);
            foreach(var move in saved)
            {
                if (skills.Count == slotCount) break;
                var skill=BattleSkills.Find(BattleSkills.MigrateRetiredId(move.id));
                if(SkillLearning.Eligible(skill,monster,level,stats,instanceSkills:instanceSkills)&&!skills.Contains(skill))skills.Add(skill);
            }
            if (skills.Count < slotCount)
                foreach(var skill in SkillLearning.Generate(monster,level,stats,0,instanceSkills))
                {
                    if (skills.Count == slotCount) break;
                    if (!skills.Contains(skill)) skills.Add(skill);
                }
            return skills.AsReadOnly();
        }
        internal void ReconcileRestoredSkillUses(WorldProgress progress,BattleSnapshot snapshot)
        {
            if(_playerParty==null)
            {
                ReconcileRestoredSkillUses(progress,_playerDefinition,Skills,_playerUses,snapshot.playerMoves);
                return;
            }
            for(int i=0;i<_playerParty.Count;i++)
            {
                var member=_playerParty[i];
                ReconcileRestoredSkillUses(progress,member.Definition,member.Skills,member.Uses,snapshot.playerParty[i].moves);
            }
        }
        private static void ReconcileRestoredSkillUses(WorldProgress progress,MonsterDefinition monster,IReadOnlyList<BattleSkill> skills,
            Dictionary<string,int> uses,BattleMoveSnapshot[] saved)
        {
            foreach(var skill in skills)
            {
                bool existed=false;foreach(var move in saved)if(BattleSkills.MigrateRetiredId(move.id)==skill.Id){existed=true;break;}
                if(!existed)uses[skill.Id]=progress.GetSkillUses(monster.Id,skill);
            }
        }
        private static void RestoreFighter(BattleFighterSnapshot snapshot,Fighter fighter)
        {
            if(snapshot.hp>fighter.Stats.MaxHp)throw new ArgumentException("Saved battle health exceeds the companion's maximum.");
            fighter.Hp=snapshot.hp;fighter.Energy=snapshot.energy;fighter.Shield=snapshot.shield;fighter.ShieldTurns=snapshot.shieldTurns;fighter.ShieldHits=snapshot.shieldHits;
            Array.Copy(snapshot.statuses,fighter.StatusTurns,fighter.StatusTurns.Length);
            Array.Clear(fighter.StatusHits,0,fighter.StatusHits.Length);
            if(snapshot.statusHits!=null)Array.Copy(snapshot.statusHits,fighter.StatusHits,fighter.StatusHits.Length);
            fighter.Condition=(ElementalCondition)snapshot.condition;fighter.ConditionTurns=snapshot.conditionTurns;fighter.ShieldReflect=snapshot.shieldReflect;
            fighter.ConditionHits=snapshot.conditionHits;
            string source = snapshot.supportSkillId;
            fighter.DebuffSkillId = snapshot.debuffSkillId;
            fighter.ShieldSkillId = BattleSkills.MigrateRetiredId(snapshot.shieldSkillId);
            fighter.BuffDefinition = fighter.DebuffDefinition = null;
            var legacy = BattleSkills.Find(source) ?? BattleSkillPipeline.Find(source);
            if (legacy?.Kind == SkillKind.Shield) fighter.ShieldSkillId ??= source;
            else if (legacy?.AppliesDebuff == true && !legacy.AppliesBuff) fighter.DebuffSkillId ??= source;
            else fighter.BuffSkillId = source;
            fighter.BuffSkillId = KeepStatusInCategory(fighter, Buffs, fighter.BuffSkillId);
            if (fighter.Condition != ElementalCondition.None) ClearCategory(fighter, Debuffs);
            else fighter.DebuffSkillId = KeepStatusInCategory(fighter, Debuffs, fighter.DebuffSkillId);
            if (fighter.Shield <= 0) ClearShield(fighter);
        }

        private static string KeepStatusInCategory(Fighter fighter, StatusKind[] category, string source)
        {
            var preferred = (BattleSkills.Find(source) ?? BattleSkillPipeline.Find(source))?.Status ?? StatusKind.None;
            if (Array.IndexOf(category, preferred) < 0 || fighter.StatusTurns[(int)preferred] <= 0)
            {
                preferred = StatusKind.None;
                foreach (var status in category)
                    if (fighter.StatusTurns[(int)status] > 0) { preferred = status; break; }
            }
            foreach (var status in category)
                if (status != preferred) fighter.StatusTurns[(int)status] = fighter.StatusHits[(int)status] = 0;
            return preferred == StatusKind.None ? null : source;
        }
        private static void RestoreMoves(BattleMoveSnapshot[] saved,IReadOnlyList<BattleSkill> skills,Dictionary<string,int> uses)
        {
            foreach(var move in saved)
            {
                string id=BattleSkills.MigrateRetiredId(move.id);
                BattleSkill found=null;foreach(var skill in skills)if(skill.Id==id){found=skill;break;}
                if(found==null)continue;
                int oldCap=move.maxUses>0?move.maxUses:BattleSkills.MaximumUsesBeforeArsenal(move.id);
                if(move.uses>oldCap)throw new ArgumentException("Saved battle uses exceed their original cap.");
                int remaining=Math.Max(0,found.MaxUses-(oldCap-move.uses));
                uses[id]=Math.Min(uses[id],remaining);
            }
        }
    }
}
