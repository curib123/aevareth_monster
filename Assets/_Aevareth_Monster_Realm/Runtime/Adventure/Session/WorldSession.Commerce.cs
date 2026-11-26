using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class ItemData { public string itemId; public int count; }
        [Serializable] private sealed class CommerceTransactionData { public string id, operation; }
        public bool HasPendingItemBattle => Progress.PendingItemBattle != null;
        private BattleState _committedItemBattle;

        public bool TryPurchaseItem(CommerceCatalog catalog,string itemId,int quantity,string transactionId)
        {
            ItemDefinition item=catalog!=null&&catalog.IsValid?catalog.FindItem(itemId):null;
            if(item==null || quantity<=0) return CommerceFail("Choose a valid item and quantity.");
            string operation="buy-item:"+itemId+":"+quantity;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done)) return false;
            if(done) return true;
            if(!CanManageCommerce()) return false;
            long cost=(long)item.Price*quantity;
            bool crystalPriced=item.PriceCurrency==Currency.Crystals;
            var updated=Progress.Copy();
            if(cost>int.MaxValue || !(crystalPriced?updated.SpendCrystals(cost):updated.SpendCoins(cost)))
                return CommerceFail(crystalPriced?"Not enough crystals for this purchase.":"Not enough coins for this purchase.");
            // The bag holds a limited stack of each item; older, larger stacks are kept but cannot grow.
            if((long)updated.GetItemCount(itemId)+quantity>GameBalance.Current.MaxItemStack)
                return CommerceFail("Your bag can carry at most "+GameBalance.Current.MaxItemStack+" of each item.");
            if(!updated.ChangeItem(itemId,quantity)) return CommerceFail("This item quantity is too large.");
            updated.RecordCommerceReceipt(transactionId,operation);
            return CommitCommerce(updated);
        }

        public string MonsterPurchaseError(CommerceCatalog catalog,MonsterDefinition monster,string starterId,MapDefinition[] maps,MonsterDefinition[] monsters=null)
        {
            if(catalog==null || !catalog.IsValid || monster==null || monster.IsRetired || !ValidMonsterId(monster.Id)) return "This companion is unavailable.";
            if(monster.Type==MonsterType.Legendary || monster.Type==MonsterType.AncientGuardian)
                return "This companion cannot be purchased.";
            if(monster.Type==MonsterType.Rare &&
               ((monster.AcquisitionMethods & MonsterAcquisitionMethods.Shop)==0 || monster.ShopPriceOverride<0 ||
                monster.AcquiredLevelOverride<0 || monster.AcquiredLevelOverride>MonsterGrowth.MaxLevel))
                return "This companion is not available in the shop.";
            if(monster.Type!=MonsterType.Common && monster.Type!=MonsterType.Rare)
                return "This companion is unavailable.";
            if(monster.Id==starterId || WasCaptured(monster.Id)) return "Already owned.";
            string capacity=CollectionCapacityError(monster,starterId,monsters??CollectionCatalogFromMaps(maps,monster));
            if(capacity.Length>0) return capacity;
            // Rare shop offers are configured independently from wild discovery.
            if(monster.Type==MonsterType.Common)
            {
                if(!Progress.HasSeenMonster(monster.Id)) return "Discover this companion first.";
                bool habitat=false;
                if(maps!=null) foreach(var map in maps)
                {
                    if(map==null || map.EncounterPool==null || !IsWorldUnlocked(map)) continue;
                    foreach(var native in map.EncounterPool) if(native!=null && native.Id==monster.Id) { habitat=true;break; }
                    if(habitat) break;
                }
                if(!habitat) return "Unlock this companion's habitat first.";
            }
            if(Progress.GetMonsterExperience(monster.Id)>0 || Progress.GetAllocation(monster.Id).Total>0)
                return "Existing companion progress needs recovery before purchase.";
            return string.Empty;
        }

        public bool TryPurchaseMonster(CommerceCatalog catalog,MonsterDefinition monster,string starterId,MapDefinition[] maps,string transactionId,MonsterDefinition[] monsters=null)
        {
            if(monster==null) return CommerceFail("Choose a companion.");
            string operation="buy-monster:"+monster.Id;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done)) return false;
            if(done) return true;
            if(!CanManageCommerce()) return false;
            string error=MonsterPurchaseError(catalog,monster,starterId,maps,monsters);
            if(error.Length>0) return CommerceFail(error);
            var updated=Progress.Copy();
            bool monsterCrystalPriced=catalog.MonsterPriceCurrencyFor(monster)==Currency.Crystals;
            if(!(monsterCrystalPriced?updated.SpendCrystals(catalog.MonsterPriceFor(monster)):updated.SpendCoins(catalog.MonsterPriceFor(monster))))
                return CommerceFail(monsterCrystalPriced?"Not enough crystals for this companion.":"Not enough coins for this companion.");
            if(!updated.Capture(monster.Id)) return CommerceFail("Already owned.");
            updated.InitializeMonsterExperience(monster.Id,catalog.MonsterPurchaseLevelFor(monster));
            if(!updated.HasRandomSkills(monster.Id)) updated.SetSkillSeed(monster.Id,SkillLearning.Seed(updated.SkillSeed,monster.Id));
            updated.MaterializeSkills(monster);
            updated.SetMonsterHp(monster.Id,updated.GetMonsterStats(monster).MaxHp);
            updated.ReconcileRecovery(monster, RecoveryNow);
            updated.RecordCommerceReceipt(transactionId,operation);
            return CommitCommerce(updated);
        }

        public string InventoryItemUseError(ItemDefinition item,string monsterId,string starterId,MonsterDefinition[] monsters)
        {
            if(item?.Effect==ItemEffect.LearnSkill) return "Use this item from the companion's Skills tab.";
            if(item?.Effect==ItemEffect.DrawTicket) return "Redeem this ticket at the Wayfarer Draw Hub.";
            if(IsMonsterItem(item?.Id)) return MonsterItemUseError(item,monsterId,starterId,monsters);
            if(item==null || !item.IsValid || item.Effect!=ItemEffect.Heal&&item.Effect!=ItemEffect.Revive&&item.Effect!=ItemEffect.RestoreSkills) return "Use this item during battle.";
            if(Progress.GetItemCount(item.Id)<=0) return "No items remaining.";
            if(IsTravelling || Encounter!=null || HasPendingItemBattle) return "Finish the current journey action first.";
            MonsterDefinition target=OwnedCommerceMonster(monsterId,starterId,monsters);
            if(target==null) return "Choose an owned monster.";
            return InventoryHealthUseError(item, target, Progress);
        }

        private string InventoryHealthUseError(ItemDefinition item, MonsterDefinition target, WorldProgress progress)
        {
            int hp=progress.GetMonsterHp(target);
            if(item.Effect==ItemEffect.Revive) return hp>0?"This monster has not fainted.":string.Empty;
            if(item.Effect==ItemEffect.RestoreSkills)
                return hp<=0?"Revive this monster before restoring its skills.":HasFullSkillUses(target)?"All of this monster's skills already have full uses.":string.Empty;
            return hp<=0?"This potion cannot revive a fainted monster.":hp>=progress.GetMonsterStats(target).MaxHp?"This monster already has full HP.":string.Empty;
        }

        public bool TryUseInventoryItem(CommerceCatalog catalog,string itemId,string monsterId,string starterId,MonsterDefinition[] monsters,string transactionId)
        {
            if(IsMonsterItem(itemId)) return TryUseMonsterItem(catalog,itemId,monsterId,starterId,monsters,transactionId);
            ItemDefinition item=catalog!=null&&catalog.IsValid?catalog.FindItem(itemId):null;
            string operation="use-item:"+itemId+":"+monsterId;
            if(!CheckCommerceReceipt(transactionId,operation,out bool done)) return false;
            if(done) return true;
            string error=InventoryItemUseError(item,monsterId,starterId,monsters);
            if(error.Length>0) return CommerceFail(error);
            var monster=OwnedCommerceMonster(monsterId,starterId,monsters);
            var updated=Progress.Copy();
            long now = RecoveryNow;
            updated.AdvanceRecovery(monster, now, false, null);
            error = InventoryHealthUseError(item, monster, updated);
            if (error.Length > 0) return CommerceFail(error);
            int maximum=updated.GetMonsterStats(monster).MaxHp;
            if(item.Effect==ItemEffect.RestoreSkills)
            {
                foreach(var skill in updated.GetEquippedSkills(monster)) if(skill!=null)
                    updated.SetSkillSpent(monsterId,skill,Math.Max(0,skill.MaxUses-updated.GetSkillUses(monsterId,skill)-item.SkillUsesRestored(skill)));
                if(item.Percent>=100) updated.RestoreSkillUses(monsterId);   // a full renewal also clears learned skills that are not equipped
            }
            else
            {
                int healing=(int)Math.Max(1L,((long)maximum*item.Percent+99L)/100L);
                long restored=item.Effect==ItemEffect.Revive?healing:(long)updated.GetMonsterHp(monster)+healing;
                updated.SetMonsterHp(monsterId,(int)Math.Min(maximum,restored));
            }
            if(!updated.ChangeItem(itemId,-1)) return CommerceFail("No items remaining.");
            updated.ReconcileRecovery(monster, now);
            updated.RecordCommerceReceipt(transactionId,operation);
            if (!CommitCommerce(updated)) return false;
            RecoveryRevision++;
            return true;
        }

        private bool HasFullSkillUses(MonsterDefinition monster)
        {
            foreach(var skill in Progress.GetEquippedSkills(monster)) if(skill!=null&&Progress.GetSkillUses(monster.Id,skill)<skill.MaxUses) return false;
            return true;
        }
        private MonsterDefinition OwnedCommerceMonster(string id,string starterId,MonsterDefinition[] monsters)
        { foreach(var monster in GetOwnedMonsters(starterId,monsters)) if(monster.Id==id) return monster; return null; }
        private bool CanManageCommerce()
        { return !IsTravelling&&Encounter==null&&!HasPendingItemBattle || CommerceFail("Finish the current journey action first."); }
        private bool CommerceFail(string error) { LastError=error;return false; }
        private bool CommitCommerce(WorldProgress updated, bool battleCheckpoint=false)
        { if(!TrySave(updated,battleCheckpoint:battleCheckpoint)) return false;Progress=updated;return true; }

        private bool CheckCommerceReceipt(string id,string operation,out bool done)
        {
            done=false;
            if(!ValidCommerceToken(id) || operation.Length>512) return CommerceFail("This transaction needs a valid confirmation.");
            if(!Progress.FindCommerceReceipt(id,out string previous)) return true;
            if(previous!=operation) return CommerceFail("This confirmation belongs to another transaction.");
            LastError=string.Empty;done=true;return true;
        }
        private static bool ValidCommerceToken(string value)
        {
            if(string.IsNullOrEmpty(value)||value.Length>128) return false;
            foreach(char c in value) if(!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'&&c!='.'&&c!=':'&&c!='/'&&c!='%') return false;
            return true;
        }
        // JsonUtility serializes null inline classes as empty default objects.
        // An explicit presence flag distinguishes absence from a real checkpoint.
        private static ItemBattleCheckpoint ReadPendingItemBattle(ProgressData data) =>
            data.hasPendingItemBattle || !string.IsNullOrEmpty(data.pendingItemBattle?.mapId) ? data.pendingItemBattle : null;
        private static bool ValidCommerce(ItemData[] inventory,CommerceTransactionData[] transactions,string[] claims,ItemBattleCheckpoint pending)
        {
            var ids=new HashSet<string>(StringComparer.Ordinal);
            if(inventory!=null) foreach(var row in inventory)
                if(row==null||!ValidMonsterId(row.itemId)||row.count<0||!ids.Add(row.itemId)) return false;
            ids.Clear();
            if(transactions!=null) foreach(var row in transactions)
                if(row==null||!ValidCommerceToken(row.id)||string.IsNullOrEmpty(row.operation)||row.operation.Length>512||!ids.Add(row.id)) return false;
            ids.Clear();
            if(claims!=null) foreach(string claim in claims) if(!ValidCommerceClaim(claim)||!ids.Add(claim)) return false;
            return pending==null||pending.IsValid;
        }
        private static bool ValidCommerceClaim(string value)
        {
            if (ValidCommerceToken(value)) return true;
            if (string.IsNullOrEmpty(value) || value.Length > 512 ||
                !(value.StartsWith("scenario-reward:", StringComparison.Ordinal) || value.StartsWith("activity-reward:", StringComparison.Ordinal) ||
                  value.StartsWith("node-reward:", StringComparison.Ordinal))) return false;
            foreach (char c in value) if (!char.IsLetterOrDigit(c) && c != '-' && c != '_' && c != '.' && c != ':' && c != '/' && c != '%') return false;
            return true;
        }
        private static IEnumerable<KeyValuePair<string,int>> ReadInventory(ItemData[] rows)
        { if(rows!=null) foreach(var row in rows) if(!ItemIds.IsRetiredEvolutionRelic(row.itemId)) yield return new KeyValuePair<string,int>(row.itemId,row.count); }
        private static IEnumerable<KeyValuePair<string,string>> ReadCommerceTransactions(CommerceTransactionData[] rows)
        { if(rows!=null) foreach(var row in rows) yield return new KeyValuePair<string,string>(row.id,row.operation); }
        private static ItemData[] ToInventory(WorldProgress progress)
        { var rows=new List<ItemData>();foreach(var item in progress.Inventory) rows.Add(new ItemData{itemId=item.Key,count=item.Value});return rows.ToArray(); }
        private static CommerceTransactionData[] ToCommerceTransactions(WorldProgress progress)
        { var rows=new List<CommerceTransactionData>();foreach(var item in progress.CommerceTransactions) rows.Add(new CommerceTransactionData{id=item.Key,operation=item.Value});return rows.ToArray(); }
    }
}
