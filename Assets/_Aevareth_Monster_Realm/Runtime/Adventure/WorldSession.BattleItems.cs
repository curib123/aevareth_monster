using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public string BattleItemUseError(BattleState battle,ItemDefinition item)
        {
            if(battle==null||!ReferenceEquals(battle,_activeBattle)||Encounter==null||!ReferenceEquals(Encounter,_activeBattleEncounter)) return "This battle is unavailable.";
            if(item==null||!item.IsValid) return "This item is unavailable.";
            if(Progress.GetItemCount(item.Id)<=0) return "No items remaining.";
            return battle.ItemUseError(item);
        }
        public bool TryUseBattleItem(BattleState battle,ItemDefinition item,string transactionId)
        {
            if(item==null||Encounter==null) return CommerceFail("This battle item is unavailable.");
            string operation="battle-item:"+item.Id+":"+Encounter.Map.Id+":"+Encounter.Node.Id+":"+Encounter.CompanionId;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done)) return false;
            if(done) return true;
            string error=BattleItemUseError(battle,item);if(error.Length>0)return CommerceFail(error);
            BattleState preview=battle.CopyForTransaction();if(!preview.TryUseItem(item))return CommerceFail("This item cannot be used now.");
            WorldProgress updated=Progress.Copy();if(!updated.ChangeItem(item.Id,-1))return CommerceFail("No items remaining.");
            updated.RecordCommerceReceipt(transactionId,operation);
            return CommitBattleTurn(battle,preview,updated);
        }

        public bool TryBattleAttack(BattleState battle)
        {
            if(!ValidateBattleCommand(battle))return false;
            if(!HasPendingItemBattle){battle.Attack(false);return true;}
            var preview=battle.CopyForTransaction();preview.Attack(false);return CommitBattleTurn(battle,preview,Progress.Copy());
        }
        public bool TryBattleCapture(BattleState battle)
        {
            if(!ValidateBattleCommand(battle))return false;
            if(Encounter.IsTrainer)return CommerceFail("A trainer's companion cannot be captured.");
            if(!HasPendingItemBattle){battle.TryCapture();return true;}
            var preview=battle.CopyForTransaction();preview.TryCapture();return CommitBattleTurn(battle,preview,Progress.Copy());
        }
        public bool TryBattleRetreat(BattleState battle)
        {
            if(!ValidateBattleCommand(battle))return false;
            if(!HasPendingItemBattle){battle.Retreat();return true;}
            var preview=battle.CopyForTransaction();preview.Retreat();return CommitBattleTurn(battle,preview,Progress.Copy());
        }
        private bool ValidateBattleCommand(BattleState battle)
        {
            return battle!=null&&ReferenceEquals(battle,_activeBattle)&&ReferenceEquals(Encounter,_activeBattleEncounter)&&Encounter?.CompanionDefinition!=null&&!battle.IsOver ||
                CommerceFail("This battle action is unavailable.");
        }
        private bool TryCheckpointedSkill(BattleState battle,int slot)
        {
            if(!ValidateBattleCommand(battle)||!battle.CanUseSkill(slot))return CommerceFail("Choose a ready move.");
            var skill=battle.Skills[slot];
            if(Progress.GetSkillUses(Encounter.CompanionId,skill)!=battle.GetSkillUses(slot))return CommerceFail("Saved move uses changed. Resume the saved battle.");
            var preview=battle.CopyForTransaction();if(!preview.TryUseSkill(slot))return false;
            return CommitBattleTurn(battle,preview,Progress.Copy());
        }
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
                updated.PendingItemBattle=new ItemBattleCheckpoint{mapId=Encounter.Map.Id,nodeId=Encounter.Node.Id,enemyId=Encounter.Enemy.Id,
                    companionId=Encounter.CompanionId,starterId=Encounter.StarterId,state=preview.CaptureSnapshot()};
                if(!updated.PendingItemBattle.IsValid)return CommerceFail("This battle cannot be checkpointed safely.");
                if(!CommitCommerce(updated))return false;
            }
            battle.PublishTransaction(preview);RecoveryRevision++;return true;
        }

        public bool TryResumeItemBattle(MapDefinition[] maps,MonsterDefinition[] monsters,string starterId)
        {
            ItemBattleCheckpoint saved=Progress.PendingItemBattle;
            if(saved==null)return CommerceFail("There is no saved item battle to resume.");
            if(!saved.IsValid||saved.starterId!=starterId)return CommerceFail("The saved battle needs its original adventurer's first bond.");
            if(Encounter!=null&&ReferenceEquals(Encounter,_activeBattleEncounter)&&_activeBattle!=null)return true;
            MapDefinition map=null;MapNodeDefinition node=null;MonsterDefinition enemy=null;
            if(maps!=null)foreach(var candidate in maps)if(candidate!=null&&candidate.Id==saved.mapId){map=candidate;break;}
            if(map!=null&&map.Nodes!=null)foreach(var candidate in map.Nodes)if(candidate!=null&&candidate.Id==saved.nodeId){node=candidate;break;}
            if(monsters!=null)foreach(var candidate in monsters)if(candidate!=null&&candidate.Id==saved.enemyId){enemy=candidate;break;}
            MonsterDefinition companion=OwnedCommerceMonster(saved.companionId,starterId,monsters);
            if(map==null||node==null||enemy==null||companion==null||!IsWorldUnlocked(map)||Progress.GetMonsterLevel(companion.Id)!=saved.state.playerLevel)
                return CommerceFail("The saved battle's world or companions are unavailable. Your save is preserved.");
            var encounter=new EncounterContext(map,node,enemy);encounter.BindCompanion(companion.Id,starterId);encounter.CompanionDefinition=companion;
            if(encounter.IsTrainer!=saved.state.trainer)return CommerceFail("The saved battle's encounter rules changed. Your save is preserved.");
            EncounterContext previous=Encounter;Encounter=encounter;
            if(!IsValidPendingEncounter()){Encounter=previous;return CommerceFail("The saved battle's encounter is unavailable. Your save is preserved.");}
            try
            {
                BattleState restored=BattleState.RestoreSnapshot(saved.state,companion,enemy,Progress.GetMonsterStats(companion));
                _activeBattleEncounter=Encounter;_activeBattle=restored;_committedItemBattle=null;LastError=string.Empty;return true;
            }
            catch(ArgumentException error){Encounter=previous;return CommerceFail("The saved battle could not resume: "+error.Message);}
        }
    }
}
