using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Aevareth.Adventure
{
    public sealed partial class WorldProgress
    {
        private readonly Dictionary<string,int> _inventory = new Dictionary<string,int>(StringComparer.Ordinal);
        private readonly Dictionary<string,string> _commerceTransactions = new Dictionary<string,string>(StringComparer.Ordinal);
        private readonly HashSet<string> _commerceClaims = new HashSet<string>(StringComparer.Ordinal);
        private IReadOnlyDictionary<string,int> _inventoryView;
        internal string CommerceError { get; private set; }
        internal ItemBattleCheckpoint PendingItemBattle { get; set; }
        public IReadOnlyDictionary<string,int> Inventory => _inventoryView ?? (_inventoryView = new ReadOnlyDictionary<string,int>(_inventory));
        public int GetItemCount(string id) => !string.IsNullOrEmpty(id) && _inventory.TryGetValue(id,out int count) ? count : 0;

        private void InitializeCommerce(IEnumerable<KeyValuePair<string,int>> items,
            IEnumerable<KeyValuePair<string,string>> transactions, IEnumerable<string> claims, ItemBattleCheckpoint battle)
        {
            if(items != null) foreach(var item in items) _inventory.Add(item.Key,item.Value);
            if(transactions != null) foreach(var transaction in transactions) _commerceTransactions.Add(transaction.Key,transaction.Value);
            if(claims != null) foreach(var claim in claims) _commerceClaims.Add(claim);
            PendingItemBattle = battle?.Copy();
        }
        internal bool ChangeItem(string id,int delta)
        {
            long count=(long)GetItemCount(id)+delta;
            if(count<0 || count>int.MaxValue) return false;
            _inventory[id]=(int)count;return true;
        }
        internal bool SpendCoins(long price)
        {
            if(price<=0 || price>Coins) return false;
            Coins-=(int)price;return true;
        }
        internal bool FindCommerceReceipt(string id,out string operation) => _commerceTransactions.TryGetValue(id,out operation);
        internal void RecordCommerceReceipt(string id,string operation) => _commerceTransactions.Add(id,operation);
        internal IEnumerable<KeyValuePair<string,string>> CommerceTransactions => _commerceTransactions;
        internal IEnumerable<string> CommerceClaims => _commerceClaims;

        internal void GrantNodeCommerceReward(MapDefinition map,MapNodeDefinition node)
        {
            if(node.Trigger==NodeTrigger.Treasure) GrantCommerceReward("treasure:"+NodeKey(map.Id,node.Id),ItemIds.VitalDraught);
            else if(node.Trigger==NodeTrigger.Boss) GrantCommerceReward("guardian:"+NodeKey(map.Id,node.Id),ItemIds.CaptureSigil);
        }
        private void GrantCommerceReward(string source,string item)
        {
            if(_commerceClaims.Contains(source)) return;
            if(!ChangeItem(item,1)) { CommerceError="Make room for this item before collecting the reward.";return; }
            _commerceClaims.Add(source);
        }
        private void GrantCommerceStoryReward(string flag)
        {
            if(flag!="lanterns-beacon-restored" || HasStoryFlag(flag)) return;
            const string source="quest:lanterns-beacon-restored";
            if(_commerceClaims.Contains(source)) return;
            if(!ChangeItem(ItemIds.EmpowerTonic,1) || !ChangeItem(ItemIds.WeakeningVial,1))
            { CommerceError="Make room for these items before collecting the reward.";return; }
            _commerceClaims.Add(source);
        }
    }
}
