using System;

namespace Aevareth.Adventure
{
    public enum BattleCommandKind { Attack, Skill, Retreat }
    public sealed partial class WorldSession
    {
        public bool TryExecuteBattleCommand(BattleState battle,BattleCommandKind kind,int skillSlot,string transactionId,int expectedTurn,bool deferPresentation=false)
        {
            if(battle==null||!ReferenceEquals(battle,_activeBattle)||!Enum.IsDefined(typeof(BattleCommandKind),kind)||expectedTurn<0)
                return CommerceFail("This battle command is unavailable.");
            var encounter=Encounter??_activeBattleEncounter;
            if(encounter==null)return CommerceFail("This battle is unavailable.");
            string operation="battle-command:"+encounter.InstanceId+":"+expectedTurn+":"+kind+":"+(kind==BattleCommandKind.Skill?skillSlot:-1);
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            if(!ValidateBattleCommand(battle)||expectedTurn!=battle.TurnNumber)return CommerceFail("This confirmation belongs to an earlier turn.");
            if(battle.NeedsPlayerReplacement)return CommerceFail("Choose another companion first.");
            if(kind==BattleCommandKind.Skill)
            {
                if(!battle.CanUseSkill(skillSlot))return CommerceFail("Choose a ready move.");
                var skill=battle.Skills[skillSlot];
                if(Progress.GetSkillUses(battle.PlayerMonster.Id,skill)!=battle.GetSkillUses(skillSlot))return CommerceFail("Saved move uses changed. Resume the saved battle.");
            }
            var preview=deferPresentation?battle.CreateCinematicPreview():battle.CopyForTransaction();
            if(kind==BattleCommandKind.Attack)preview.Attack(false);
            else if(kind==BattleCommandKind.Retreat)preview.Retreat();
            else if(!preview.TryUseSkill(skillSlot))return CommerceFail("This move is unavailable.");
            var updated=Progress.Copy();updated.RecordCommerceReceipt(transactionId,operation);
            return CommitBattleTurn(battle,preview,updated,deferPresentation);
        }

        /// <summary>Save a switch once before publishing it to the live encounter.</summary>
        public bool TrySwitchBattleMonster(BattleState battle,int targetIndex,string transactionId,int expectedTurn,bool deferPresentation=false)
        {
            if(battle==null||!ReferenceEquals(battle,_activeBattle)||expectedTurn<0)
                return CommerceFail("This battle switch is unavailable.");
            var encounter=Encounter??_activeBattleEncounter;
            if(encounter==null)return CommerceFail("This battle is unavailable.");
            string operation="battle-switch:"+encounter.InstanceId+":"+expectedTurn+":"+targetIndex;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            if(!ValidateBattleCommand(battle)||expectedTurn!=battle.TurnNumber)
                return CommerceFail("This confirmation belongs to an earlier turn.");
            if(!battle.CanSwitchPlayer(targetIndex))return CommerceFail("Choose a healthy equipped companion.");
            var preview=deferPresentation?battle.CreateCinematicPreview():battle.CopyForTransaction();
            if(!preview.TrySwitchPlayer(targetIndex))return CommerceFail("This companion cannot switch in.");
            var updated=Progress.Copy();updated.RecordCommerceReceipt(transactionId,operation);
            return CommitBattleTurn(battle,preview,updated,deferPresentation);
        }
    }
}
