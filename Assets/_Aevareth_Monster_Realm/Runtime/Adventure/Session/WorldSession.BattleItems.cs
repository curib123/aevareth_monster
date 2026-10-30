using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public string BattleItemUseError(BattleState battle,ItemDefinition item)
        {
            if(battle==null||!ReferenceEquals(battle,_activeBattle)||Encounter==null||!ReferenceEquals(Encounter,_activeBattleEncounter)) return "This battle is unavailable.";
            var canonical=item==null?null:CanonicalItem(item.Id);
            if(canonical==null||!canonical.IsValid)return "This item is unavailable.";
            if(Progress.GetItemCount(canonical.Id)<=0)return "No items remaining.";
            return battle.ItemUseError(canonical);
        }
        public bool TryUseBattleItem(BattleState battle,ItemDefinition item,string transactionId)
        {
            item=item==null?null:CanonicalItem(item.Id);
            if(item==null||Encounter==null)return CommerceFail("This battle item is unavailable.");
            string prefix="battle-item:"+item.Id+":"+Encounter.InstanceId+":";
            string operation=prefix+(battle!=null?battle.TurnNumber:0);
            // A retried accepted command returns its receipt even though the live turn advanced.
            if(ValidCommerceToken(transactionId)&&Progress.FindCommerceReceipt(transactionId,out string previous)&&previous.StartsWith(prefix,StringComparison.Ordinal))operation=previous;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            string error=BattleItemUseError(battle,item);if(error.Length>0)return CommerceFail(error);
            var preview=battle.CopyForTransaction();if(!preview.TryUseItem(item))return CommerceFail("This item cannot be used now.");
            var updated=Progress.Copy();if(!updated.ChangeItem(item.Id,-1))return CommerceFail("No items remaining.");
            updated.RecordCommerceReceipt(transactionId,operation);return CommitBattleTurn(battle,preview,updated);
        }

        public bool TryBattleAttack(BattleState battle)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Attack,-1,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0); }
        public bool TryBattleCapture(BattleState battle)
        { return CommerceFail("Choose an elemental Prism from your inventory to attempt capture."); }
        public bool TryBattleRetreat(BattleState battle)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Retreat,-1,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0); }
        private bool ValidateBattleCommand(BattleState battle)
        {
            return battle!=null&&ReferenceEquals(battle,_activeBattle)&&ReferenceEquals(Encounter,_activeBattleEncounter)&&Encounter?.CompanionDefinition!=null&&!battle.IsOver ||
                CommerceFail("This battle action is unavailable.");
        }
        private bool TryCheckpointedSkill(BattleState battle,int slot)
        { return TryExecuteBattleCommand(battle,BattleCommandKind.Skill,slot,Guid.NewGuid().ToString("N"),battle?.TurnNumber??0); }
        private bool CommitBattleTurn(BattleState battle,BattleState preview,WorldProgress updated)
        {
            if(preview.IsOver)
            {
                if(!ResolveEncounterCore(preview.Victory,preview.Captured,preview,updated))return false;
                _committedItemBattle=battle;
            }
            else
            {
                var monster=Encounter.CompanionDefinition;
                updated.SetMonsterHp(monster.Id,preview.PlayerHp);
                foreach(var skill in preview.Skills)
                {
                    int slot=0;for(;slot<preview.Skills.Count;slot++)if(preview.Skills[slot].Id==skill.Id)break;
                    updated.SetSkillSpent(monster.Id,skill,Math.Max(skill.MaxUses-updated.GetSkillUses(monster.Id,skill),skill.MaxUses-preview.GetSkillUses(slot)));
                }
                updated.SetRecovery(monster.Id,RecoveryNow,updated.RecoveryFraction(monster.Id),true);
                updated.PendingItemBattle=MakeBattleCheckpoint(preview);
                if(!updated.PendingItemBattle.IsValid)return CommerceFail("This battle cannot be checkpointed safely.");
                if(!CommitCommerce(updated,true))return false;
            }
            battle.PublishTransaction(preview);RecoveryRevision++;return true;
        }

        private ItemBattleCheckpoint MakeBattleCheckpoint(BattleState battle)=>new ItemBattleCheckpoint{mapId=Encounter.Map.Id,nodeId=Encounter.Node.Id,enemyId=Encounter.Enemy.Id,
            companionId=Encounter.CompanionId,starterId=Encounter.StarterId,encounterId=Encounter.InstanceId,state=battle.CaptureSnapshot()};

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
            if(map==null||node==null||enemy==null||companion==null||!IsWorldUnlocked(map)||Progress.GetMonsterLevel(companion.Id)!=saved.state.playerLevel)
                return CommerceFail("The saved battle's world or companions are unavailable. Your save is preserved.");
            var encounter=new EncounterContext(map,node,enemy,saved.state.enemyLevel);encounter.InstanceId=string.IsNullOrEmpty(saved.encounterId)?"legacy-"+SkillLearning.Seed(saved.state.seed,saved.mapId+"/"+saved.nodeId):saved.encounterId;encounter.BindCompanion(companion.Id,starterId);encounter.CompanionDefinition=companion;
            if(encounter.IsTrainer!=saved.state.trainer)return CommerceFail("The saved battle's encounter rules changed. Your save is preserved.");
            EncounterContext previous=Encounter;Encounter=encounter;
            if(!IsValidPendingEncounter()){Encounter=previous;return CommerceFail("The saved battle's encounter is unavailable. Your save is preserved.");}
            try
            {
                MonsterStats compatible=saved.state.version==1?MonsterStats.LegacyFor(companion,saved.state.playerLevel,Progress.GetAllocation(companion.Id)):Progress.GetMonsterStats(companion);
                BattleState restored=BattleState.RestoreSnapshot(saved.state,companion,enemy,compatible);
                _activeBattleEncounter=Encounter;_activeBattle=restored;_committedItemBattle=null;LastError=string.Empty;return true;
            }
            catch(ArgumentException error){Encounter=previous;return CommerceFail("The saved battle could not resume: "+error.Message);}
        }
    }
}
