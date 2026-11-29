using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        private static CommerceCatalog _fallbackCommerce;
        private static ItemDefinition CanonicalItem(string id)
        {
            var catalog=CommerceCatalog.Load();
            var found=catalog!=null&&catalog.IsValid?catalog.FindItem(id):null;
            if(found!=null&&found.IsValid&&(found.Effect!=ItemEffect.Capture||found.IsPrism))return found;
            if(_fallbackCommerce==null)_fallbackCommerce=CommerceCatalog.CreateDefaults();
            return _fallbackCommerce.FindItem(id);
        }
        public bool TryInitializePrisms(CommerceCatalog catalog,MapElement starterElement)
        {
            if(!ValidPrismCatalog(catalog)||!Elements.IsValid(starterElement))return CommerceFail("The Prism catalog is unavailable.");
            // An accepted legacy checkpoint resolves under its original rules first.
            if(HasPendingBattle||Encounter!=null||IsTravelling)return true;
            var updated=Progress.Copy();bool changed=false;
            int sigils=updated.GetItemCount(ItemIds.CaptureSigil);
            int capacity=int.MaxValue-updated.GetItemCount(ItemIds.Prism(MapElement.Grass));
            int exchange=Math.Min(sigils,capacity);
            if(exchange>0){updated.ChangeItem(ItemIds.CaptureSigil,-exchange);updated.ChangeItem(ItemIds.Prism(MapElement.Grass),exchange);changed=true;}
            const string kit="prisms:starter-kit:v1";
            if(LoadedSaveVersion==0&&!updated.HasCommerceClaim(kit))
            {
                long total=PrismTotal(updated);int add=(int)Math.Max(0,GameBalance.Current.FreePrismFloor-total);
                if(add>0&&!updated.ChangeItem(ItemIds.Prism(starterElement),add))return CommerceFail("The starter Prisms could not be stored.");
                updated.ClaimCommerce(kit);changed=true;
            }
            return !changed||CommitCommerce(updated);
        }
        public bool TryResupplyPrisms(CommerceCatalog catalog,string prismId,string transactionId)
        {
            if(!ValidPrismCatalog(catalog))return CommerceFail("The Prism catalog is unavailable.");
            var prism=catalog.FindItem(prismId);if(prism==null||!prism.IsPrism)return CommerceFail("Choose an elemental Prism.");
            string operation="prism-resupply:"+prismId;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            if(!CanManageCommerce())return false;
            var updated=Progress.Copy();int amount=(int)Math.Max(0,GameBalance.Current.FreePrismFloor-PrismTotal(updated));
            if(amount>0&&!updated.ChangeItem(prismId,amount))return CommerceFail("These Prisms could not be stored.");
            updated.RecordCommerceReceipt(transactionId,operation);return CommitCommerce(updated);
        }
        /// <summary>Recorded with the journey's first successful Prism capture, in the same atomic save.</summary>
        public const string TutorialCaptureClaim="tutorial:first-capture:v1";
        /// <summary>
        /// Set by the journey owner while the first-capture lesson can run (never persisted in the world document).
        /// With <see cref="TutorialCaptureClaim"/> it bounds the lesson's target to the journey's first capture.
        /// </summary>
        public bool TutorialCaptureOffered { get; set; }
        public bool HasUsedTutorialCapture=>Progress.HasCommerceClaim(TutorialCaptureClaim);
        /// <summary>The lesson's target opens with every Prism's real chance above this; the throw then follows that chance.</summary>
        public const double TutorialCaptureChance=.5;
        public const string AlreadyOwnedError="Already owned.";
        /// <summary>
        /// The first-capture lesson's target: an owed, unused lesson and a wild, unowned opponent outside capture challenges.
        /// </summary>
        public bool IsTutorialCaptureTarget(BattleState battle) =>
            battle!=null&&ReferenceEquals(battle,_activeBattle)&&!battle.IsOver&&TutorialCaptureTarget(battle);
        private bool TutorialCaptureTarget(BattleState battle)
        {
            if(!TutorialCaptureOffered||HasUsedTutorialCapture)return false;
            var encounter=Encounter??_activeBattleEncounter;
            if(encounter==null||encounter.IsTrainer||encounter.Node==null||encounter.Node.Trigger!=NodeTrigger.Wild||encounter.Node.RequiresCapture)return false;
            var enemy=battle.EnemyMonster??encounter.Enemy;
            return enemy!=null&&!enemy.IsRetired&&enemy.Kind==MonsterKind.Wild&&!OwnsOpponent(battle);
        }
        /// <summary>Opens the lesson's target wounded so any Prism, or failing that a matching one, beats the tutorial chance.</summary>
        private void OpenTutorialCaptureTarget(BattleState battle)
        {
            if(PrismTotal(Progress)<=0||!TutorialCaptureTarget(battle))return;
            MapElement other=battle.EnemyElement==MapElement.Grass?MapElement.Fire:MapElement.Grass;
            if(!battle.OpenWithCaptureChance(other,TutorialCaptureChance))battle.OpenWithCaptureChance(battle.EnemyElement,TutorialCaptureChance);
        }
        /// <summary>A monster already in the collection (starter or captured) can never be captured again.</summary>
        private bool OwnsOpponent(BattleState battle)
        {
            var enemy=battle?.EnemyMonster??(Encounter??_activeBattleEncounter)?.Enemy;
            string starter=(Encounter??_activeBattleEncounter)?.StarterId;
            return enemy!=null&&(enemy.Id==starter||WasCaptured(enemy.Id));
        }
        public double PrismCaptureChance(BattleState battle,ItemDefinition item)
        {
            var canonical=item==null?null:CanonicalItem(item.Id);
            return battle!=null&&ReferenceEquals(battle,_activeBattle)&&canonical!=null&&canonical.IsPrism&&!OwnsOpponent(battle)?
                battle.PrismChance(canonical.PrismElement):0;
        }
        public bool TryCapturePrism(BattleState battle,string prismId,string transactionId,int expectedTurn)
        {
            var item=CanonicalItem(prismId);
            if(item==null||!item.IsPrism||battle==null)return CommerceFail("Choose an elemental Prism for this battle.");
            var encounter=Encounter??_activeBattleEncounter;
            if(encounter==null||!ReferenceEquals(battle,_activeBattle))return CommerceFail("This battle is unavailable.");
            string legacyOperation="battle-item:"+item.Id+":"+encounter.InstanceId+":"+expectedTurn;
            string operation=legacyOperation+":-1";
            // Accepted receipts from before targeted battle items omitted the target suffix.
            if(ValidCommerceToken(transactionId)&&Progress.FindCommerceReceipt(transactionId,out string previous)&&previous==legacyOperation)
                operation=legacyOperation;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done))return false;if(done)return true;
            if(expectedTurn!=battle.TurnNumber)return CommerceFail("This capture confirmation belongs to an earlier turn.");
            return TryUseBattleItem(battle,item,transactionId);
        }
        private static long PrismTotal(WorldProgress progress)
        {long total=0;foreach(var element in Elements.All)total+=progress.GetItemCount(ItemIds.Prism(element));return total;}
        private static bool ValidPrismCatalog(CommerceCatalog catalog)
        {
            if(catalog==null||!catalog.IsValid)return false;
            foreach(var element in Elements.All){var item=catalog.PrismFor(element);if(item==null||!item.IsPrism||item.PrismElement!=element)return false;}
            return true;
        }
    }
}
