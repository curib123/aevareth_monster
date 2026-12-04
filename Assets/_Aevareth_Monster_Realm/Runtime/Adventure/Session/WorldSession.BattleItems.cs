using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public bool TryClearRemovedRosterBattle(string starterId, MonsterDefinition[] catalog)
        {
            var saved = Progress.PendingItemBattle;
            if (saved == null || saved.starterId != starterId || Encounter != null) return true;
            bool removed = IsRetiredMonster(saved.enemyId, catalog) || IsRetiredMonster(saved.companionId, catalog) ||
                (saved.state.playerParty != null && Array.Exists(saved.state.playerParty, member => IsRetiredMonster(member?.monsterId, catalog))) ||
                (saved.state.enemyTeam != null && Array.Exists(saved.state.enemyTeam, member => IsRetiredMonster(member?.monsterId, catalog)));
            if (!removed) return true;
            var updated = Progress.Copy();
            updated.PendingItemBattle = null;
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        public string BattleItemUseError(BattleState battle,ItemDefinition item) =>
            BattleItemUseError(battle,item,battle?.ActivePlayerIndex??0);
        public string BattleItemUseError(BattleState battle,ItemDefinition item,int targetIndex)
        {
            if(battle==null||!ReferenceEquals(battle,_activeBattle)||Encounter==null||!ReferenceEquals(Encounter,_activeBattleEncounter)) return "This battle is unavailable.";
            if(battle.HasPendingHitPlayback)return "The current battle turn is still being presented.";
            var canonical=item==null?null:CanonicalItem(item.Id);
            if(canonical==null||!canonical.IsValid)return "This item is unavailable.";
            if(canonical.Effect==ItemEffect.Capture && OwnsOpponent(battle))return AlreadyOwnedError;
            if(Progress.GetItemCount(canonical.Id)<=0)return "No items remaining.";
            string error=battle.ItemUseError(canonical,targetIndex);
            if(error.Length>0)return error;
            return canonical.Effect==ItemEffect.Capture ?
                CollectionCapacityError(Encounter.Enemy,Encounter.StarterId,_battleCollectionCatalog) : string.Empty;
        }
        public bool TryUseBattleItem(BattleState battle,ItemDefinition item,string transactionId) =>
            TryUseBattleItem(battle,item,battle?.ActivePlayerIndex??0,transactionId,battle?.TurnNumber??0);
        public bool TryUseBattleItem(BattleState battle,ItemDefinition item,int targetIndex,string transactionId,int expectedTurn,bool deferPresentation=false)
        {
            item=item==null?null:CanonicalItem(item.Id);
            if(item==null||Encounter==null||battle==null||expectedTurn<0)return CommerceFail("This battle item is unavailable.");
            int targetKey=item.TargetsCompanion?targetIndex:-1;
            string prefix="battle-item:"+item.Id+":"+Encounter.InstanceId+":";
            string operation=prefix+expectedTurn+":"+targetKey;
            // A retried accepted command returns its receipt even though the live turn advanced.
            if(ValidCommerceToken(transactionId)&&Progress.FindCommerceReceipt(transactionId,out string previous)&&previous.StartsWith(prefix,StringComparison.Ordinal))
            {
                string suffix=previous.Substring(prefix.Length);
                bool targetedReceipt=suffix.IndexOf(':')>=0;
                if(targetedReceipt&&previous.EndsWith(":"+targetKey,StringComparison.Ordinal)||
                    !targetedReceipt&&int.TryParse(suffix,out _)&&(targetKey==-1||targetKey==battle.ActivePlayerIndex))operation=previous;
            }
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            if(expectedTurn!=battle.TurnNumber)return CommerceFail("This confirmation belongs to an earlier turn.");
            string error=BattleItemUseError(battle,item,targetIndex);if(error.Length>0)return CommerceFail(error);
            var preview=deferPresentation?battle.CreateCinematicPreview():battle.CopyForTransaction();
            if(!preview.TryUseItem(item,targetIndex))return CommerceFail("This item cannot be used now.");
            var updated=Progress.Copy();if(!updated.ChangeItem(item.Id,-1))return CommerceFail("No items remaining.");
            if(item.Effect==ItemEffect.Capture && Encounter.Enemy.Kind==MonsterKind.Divine)
            {
                updated.RecordDivineCaptureAttempt(Encounter.Enemy.Id,preview.Captured);
                preview.SetDivineCaptureFailures(updated.GetDivineCaptureFailures(Encounter.Enemy.Id));
            }
            updated.RecordCommerceReceipt(transactionId,operation);return CommitBattleTurn(battle,preview,updated,deferPresentation);
        }

        public bool TryBattleAttack(BattleState battle,bool deferPresentation=false)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Attack,-1,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0,deferPresentation); }
        public bool TryBattleCapture(BattleState battle)
        { return CommerceFail("Choose an elemental Prism from your inventory to attempt capture."); }
        public bool TryBattleRetreat(BattleState battle)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Retreat,-1,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0); }
        private bool ValidateBattleCommand(BattleState battle)
        {
            return battle!=null&&!battle.HasPendingHitPlayback&&ReferenceEquals(battle,_activeBattle)&&ReferenceEquals(Encounter,_activeBattleEncounter)&&Encounter?.CompanionDefinition!=null&&!battle.IsOver ||
                CommerceFail("This battle action is unavailable.");
        }
        private bool TryCheckpointedSkill(BattleState battle,int slot)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Skill,slot,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0); }
        private bool CommitBattleTurn(BattleState battle,BattleState preview,WorldProgress updated,bool deferPresentation=false)
        {
            if(preview.LastEnemyReplaced && preview.EnemyMonster!=null)updated.SeeMonster(preview.EnemyMonster.Id);
            if(preview.IsOver)
            {
                if(!ResolveEncounterCore(preview.Victory,preview.Captured,preview,updated))return false;
                _committedItemBattle=battle;
            }
            else
            {
                PersistBattleParty(updated,preview,false);
                updated.PendingItemBattle=MakeBattleCheckpoint(preview);
                if(!updated.PendingItemBattle.IsValid)return CommerceFail("This battle cannot be checkpointed safely.");
                if(!CommitCommerce(updated,true))return false;
            }
            if(deferPresentation&&preview.HasMultiHitOutcome)battle.BeginHitPlayback(preview);
            else battle.PublishTransaction(preview);
            if(!preview.IsOver)RecoveryRevision++;
            return true;
        }

        internal bool TryPublishBattleHit(BattleState battle,bool enemy,int index) => battle!=null &&
            (ReferenceEquals(battle,_activeBattle)||ReferenceEquals(battle,_committedItemBattle)) && battle.TryPublishHit(enemy,index);

        internal void CompleteBattleHitPlayback(BattleState battle)
        {
            if(battle!=null&&(ReferenceEquals(battle,_activeBattle)||ReferenceEquals(battle,_committedItemBattle)))battle.CompleteHitPlayback();
        }

        private ItemBattleCheckpoint MakeBattleCheckpoint(BattleState battle)=>new ItemBattleCheckpoint{mapId=Encounter.Map.Id,nodeId=Encounter.Node.Id,enemyId=Encounter.Enemy.Id,
            companionId=battle.PlayerMonster.Id,starterId=Encounter.StarterId,encounterId=Encounter.InstanceId,scenarioOccurrenceId=Encounter.ScenarioOccurrenceId,
            endlessOccurrenceId=Encounter.EndlessOccurrenceId,
            legacyCampaignBalance=Progress.PendingItemBattle?.legacyCampaignBalance==true &&
                Progress.PendingItemBattle.mapId==Encounter.Map.Id && Progress.PendingItemBattle.nodeId==Encounter.Node.Id,
            state=battle.CaptureSnapshot()};

        private void PersistBattleParty(WorldProgress progress,BattleState battle,bool finished)
        {
            for(int index=0;index<battle.PlayerPartyCount;index++)
            {
                var member=battle.GetPartyMember(index);var monster=member.Definition;
                if(monster==null)throw new InvalidOperationException("A battle companion is unavailable.");
                var skills=battle.GetPartySkills(index);
                for(int slot=0;slot<skills.Count;slot++)
                {
                    var skill=skills[slot];
                    progress.SetSkillSpent(monster.Id,skill,skill.MaxUses-battle.GetPartySkillUses(index,slot));
                }
                int maximum=progress.GetMonsterStats(monster).MaxHp;
                bool evolved=finished&&progress.GetMonsterStage(monster)!=Progress.GetMonsterStage(monster);
                if(member.Hp<=0)
                {
                    progress.SetMonsterHp(monster.Id,0);
                    progress.SetRecovery(monster.Id,RecoveryNow,0,true);
                }
                else if(evolved)progress.PreserveEvolvedHealth(monster,member.Hp,member.MaxHp,RecoveryNow);
                else progress.SetMonsterHp(monster.Id,(int)Math.Min(maximum,(long)member.Hp+Math.Max(0,maximum-member.MaxHp)));
                if(finished)progress.ReconcileRecovery(monster,RecoveryNow);
                else progress.SetRecovery(monster.Id,RecoveryNow,progress.RecoveryFraction(monster.Id),true);
            }
        }

        public bool TryResumeItemBattle(MapDefinition[] maps,MonsterDefinition[] monsters,string starterId)
        {
            ItemBattleCheckpoint saved=Progress.PendingItemBattle;
            if(saved==null)return CommerceFail("There is no saved battle to resume.");
            if(!saved.IsValid||saved.starterId!=starterId)return CommerceFail("The saved battle needs its original adventurer's first bond.");
            if(Encounter!=null&&ReferenceEquals(Encounter,_activeBattleEncounter)&&_activeBattle!=null)return true;
            MapDefinition map=null;MapNodeDefinition node=null;MonsterDefinition enemy=null;
            if(maps!=null)foreach(var candidate in maps)if(candidate!=null&&candidate.Id==saved.mapId){map=candidate;break;}
            if(map!=null&&map.Nodes!=null)foreach(var candidate in map.Nodes)if(candidate!=null&&candidate.Id==saved.nodeId){node=candidate;break;}
            if(monsters!=null)foreach(var candidate in monsters)if(candidate!=null&&candidate.Id==saved.enemyId){enemy=candidate;break;}
            MonsterDefinition companion=OwnedCommerceMonster(saved.companionId,starterId,monsters);
            if(map==null||node==null||node.IsRetired||enemy==null||enemy.IsRetired||companion==null||!IsWorldUnlocked(map)||Progress.GetMonsterLevel(companion.Id)!=saved.state.playerLevel)
                return CommerceFail("The saved battle's world or companions are unavailable. Your save is preserved.");
            if(saved.legacyCampaignBalance&&saved.state.formVersion==0)
                saved=RestoreLegacyBattleForms(saved,enemy,companion,monsters);
            if(saved.state.formVersion==1 && Progress.GetMonsterStage(companion)!=saved.state.playerStage)
                return CommerceFail("The saved battle's companion form changed. Your save is preserved.");
            if(saved.state.divineCaptureFailures!=Progress.GetDivineCaptureFailures(enemy.Id))
                return CommerceFail("The saved capture protection does not match this battle. Your save is preserved.");
            if(!ValidateEndlessCheckpoint(map,node,saved))
                return CommerceFail("The saved convergence encounter changed. Your save is preserved.");
            bool endless = IsEndlessSlot(map, node);
            if (endless && !saved.state.trainer && !IsEndlessCandidate(enemy, node.RequiresCapture ? MonsterKind.Divine : MonsterKind.Wild))
                return CommerceFail("The saved convergence opponent is unavailable. Your save is preserved.");
            int encounterLevel=saved.state.enemyLevel;
            if(saved.state.version==3&&saved.state.trainer&&!ValidateSavedTrainerTeam(map,node,saved,monsters,out encounterLevel))
                return CommerceFail("The saved trainer team is unavailable or changed. Your save is preserved.");
            if(saved.state.version==3)
            {
                var active=saved.state.playerParty[saved.state.activePlayerIndex];
                if(active.monsterId!=saved.companionId)return CommerceFail("The saved battle's active companion is inconsistent. Your save is preserved.");
                var equipped=new HashSet<string>(StringComparer.Ordinal);
                // Recovery can wake a reserve while the battle is suspended. The checkpoint owns its roster.
                foreach(var member in GetEquippedMonsters(starterId,monsters))
                    equipped.Add(member.Id);
                foreach(var entry in saved.state.playerParty)
                {
                    var member=OwnedCommerceMonster(entry.monsterId,starterId,monsters);
                    if(member==null||!equipped.Remove(entry.monsterId)||Progress.GetMonsterLevel(member.Id)!=entry.level||
                        saved.state.formVersion==1&&Progress.GetMonsterStage(member)!=entry.stage)
                        return CommerceFail("A saved battle companion is unavailable. Your save is preserved.");
                }
            }
            _battleCollectionCatalog=monsters;
            int savedStage=saved.state.formVersion==1
                ? saved.state.enemyTeam!=null&&saved.state.enemyTeam.Length>0?saved.state.enemyTeam[0].stage:saved.state.enemyStage
                : 0;
            if(savedStage!=0&&(!enemy.HasEvolutionStage(savedStage)||
                !endless&&node.Trigger==NodeTrigger.Wild&&!CanRestoreCheckpointWildForm(saved,enemy,encounterLevel,savedStage)))
                return CommerceFail("The saved battle's opponent form is unavailable. Your save is preserved.");
            var encounter=new EncounterContext(map,node,enemy,encounterLevel,saved.scenarioOccurrenceId,savedStage,restoringSavedForm:endless||saved.legacyCampaignBalance);encounter.InstanceId=string.IsNullOrEmpty(saved.encounterId)?"legacy-"+SkillLearning.Seed(saved.state.seed,saved.mapId+"/"+saved.nodeId):saved.encounterId;encounter.BindCompanion(companion.Id,starterId);encounter.CompanionDefinition=companion;
            encounter.EndlessOccurrenceId=saved.endlessOccurrenceId;
            if(encounter.IsTrainer!=saved.state.trainer)return CommerceFail("The saved battle's encounter rules changed. Your save is preserved.");
            if(saved.state.hasEnemyInstanceSkills&&!CanRollEncounterSkills(encounter))
                return CommerceFail("The saved battle's opponent progression is unavailable. Your save is preserved.");
            EncounterContext previous=Encounter;Encounter=encounter;
            if(!IsValidPendingEncounter()){Encounter=previous;return CommerceFail("The saved battle's encounter is unavailable. Your save is preserved.");}
            try
            {
                MonsterStats compatible=saved.state.version==1?MonsterStats.LegacyFor(companion,saved.state.playerLevel,Progress.GetAllocation(companion.Id)):Progress.GetMonsterStats(companion);
                BattleState restored=saved.state.version==3
                    ? BattleState.RestorePartySnapshotWithInstanceSkills(saved.state,enemy,monsters,Progress.GetInstanceSkillUnlocks)
                    : BattleState.RestoreSnapshotWithInstanceSkills(saved.state,companion,enemy,compatible,Progress.GetInstanceSkillUnlocks(companion.Id));
                restored.ReconcileRestoredSkillUses(Progress,saved.state);
                _activeBattleEncounter=Encounter;_activeBattle=restored;_committedItemBattle=null;LastError=string.Empty;return true;
            }
            catch(ArgumentException error){Encounter=previous;return CommerceFail("The saved battle could not resume: "+error.Message);}
        }

        private bool ValidateSavedTrainerTeam(MapDefinition map,MapNodeDefinition node,ItemBattleCheckpoint checkpoint,
            MonsterDefinition[] monsters,out int firstLevel)
        {
            firstLevel=checkpoint.state.enemyLevel;
            var saved=checkpoint.state.enemyTeam;
            if (IsEndlessSlot(map,node))
            {
                if (saved == null || saved.Length == 0 || saved[0].monsterId != checkpoint.enemyId) return false;
                for (int i = 0; i < saved.Length; i++)
                {
                    var member = saved[i];
                    var monster = FindWildPreviewMonster(monsters, member.monsterId);
                    int seed = i == 0 ? SkillLearning.Seed(checkpoint.state.seed, member.monsterId) :
                        TrainerMemberSeed(checkpoint.state.seed, member.monsterId, i);
                    if (monster == null || monster.IsRetired || !monster.HasEvolutionStage(member.stage) || member.skillSeed != seed)
                        return false;
                }
                firstLevel = saved[0].level;
                return true;
            }
            if(node==null||!TryGetEncounterTeam(map,node,out var team,out _)||team.Length==0)return false;
            if(team[0].Monster.Id!=checkpoint.enemyId)return false;
            firstLevel=team[0].Level;
            if(saved==null||saved.Length==0)
            {
                if(checkpoint.legacyCampaignBalance)firstLevel=checkpoint.state.enemyLevel;
                return team.Length==1&&checkpoint.state.enemyLevel==firstLevel;
            }
            // Adding reserves to a trainer or campaign Guardian keeps an already-started solo fight intact.
            // RestorePartySnapshot retains that accepted roster; later encounters use the authored team.
            bool gainedReserves = saved.Length == 1 && team.Length > 1;
            bool expandedGuardian = gainedReserves && IsCampaignBossEncounter(map, node);
            if (saved.Length != team.Length && !expandedGuardian && !(gainedReserves && node.Trigger == NodeTrigger.Trainer)) return false;
            bool retainedSoloGuardianTier = expandedGuardian && saved[0]?.difficultyTier == 0;
            // Verdant's single Guardian used the Guardian strategy before its opening encounter was retuned.
            bool retainedVerdantStrategy = map.Id == "verdant-reach" && node.Id == "guardian" && node.Trigger == NodeTrigger.Boss &&
                node.TrainerMonster?.Id == "tuskroot" && node.Strategy == EnemyStrategy.Adaptive && saved.Length == 1 && team.Length == 1 &&
                checkpoint.enemyId == "tuskroot" && saved[0]?.strategy == (int)EnemyStrategy.Guardian;
            int difficulty=Math.Max(0,Math.Min(5,EncounterDifficulty(map,node)));
            int strategy=(int)EncounterStrategy(map,node);
            for(int i=0;i<saved.Length;i++)
            {
                var member=saved[i];
                int seed=i==0?SkillLearning.Seed(checkpoint.state.seed,team[i].Monster.Id):TrainerMemberSeed(checkpoint.state.seed,team[i].Monster.Id,i);
                if(member==null||member.monsterId!=team[i].Monster.Id||member.skillSeed!=seed||
                    checkpoint.state.formVersion==1&&!team[i].Monster.HasEvolutionStage(member.stage)||
                    !checkpoint.legacyCampaignBalance && (member.level!=team[i].Level||
                    (member.strategy!=strategy&&!retainedVerdantStrategy)||
                    (member.difficultyTier!=difficulty&&!retainedSoloGuardianTier)))return false;
            }
            if(checkpoint.legacyCampaignBalance)firstLevel=saved[0].level;
            return true;
        }

        private static bool CanRestoreCheckpointWildForm(ItemBattleCheckpoint checkpoint,MonsterDefinition monster,int level,int stage) =>
            monster.CanRestoreWildEvolutionStage(level,stage) || checkpoint.legacyCampaignBalance && monster.HasEvolutionStage(stage) &&
            stage<=LegacyCheckpointStage(monster,level);

        private static int LegacyCheckpointStage(MonsterDefinition monster,int level) =>
            monster.LockedEvolutionStage>0 ? monster.GetEvolutionStage(level) :
            Math.Min(Math.Max(1,monster.EvolutionFront?.Length??1),MonsterGrowth.LegacyEvolutionStageForLevel(level));

        private ItemBattleCheckpoint RestoreLegacyBattleForms(ItemBattleCheckpoint checkpoint,MonsterDefinition enemy,
            MonsterDefinition companion,MonsterDefinition[] catalog)
        {
            var copy=checkpoint.Copy();var state=copy.state;
            state.formVersion=1;state.playerStage=Progress.GetMonsterStage(companion);state.enemyStage=LegacyCheckpointStage(enemy,state.enemyLevel);
            foreach(var member in state.playerParty??Array.Empty<BattlePartyFighterSnapshot>())
            {
                var monster=FindWildPreviewMonster(catalog,member.monsterId);
                if(monster!=null)member.stage=Progress.GetMonsterStage(monster);
            }
            foreach(var member in state.enemyTeam??Array.Empty<BattleEnemyFighterSnapshot>())
            {
                var monster=FindWildPreviewMonster(catalog,member.monsterId);
                if(monster!=null)member.stage=LegacyCheckpointStage(monster,member.level);
            }
            if(state.enemyTeam!=null&&state.enemyTeam.Length>0)state.enemyStage=state.enemyTeam[state.activeEnemyIndex].stage;
            return copy;
        }

    }
}
