using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.Adventure
{
    [CreateAssetMenu(menuName="Aevareth/Commerce Catalog")]
    public sealed class CommerceCatalog : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Commerce/CommerceCatalog";
        [SerializeField] private ItemDefinition[] _items = System.Array.Empty<ItemDefinition>();
        [SerializeField] private int _monsterPrice = 250;
        public IReadOnlyList<ItemDefinition> Items => _items;
        public int MonsterPrice => _monsterPrice;
        public ItemDefinition PrismFor(MapElement element)=>FindItem(ItemIds.Prism(element));
        public static CommerceCatalog Load() => Resources.Load<CommerceCatalog>(ResourcePath);
        public ItemDefinition FindItem(string id)
        {
            if (_items != null) foreach (var item in _items) if (item != null && item.Id == id) return item;
            return null;
        }
        public bool IsValid
        {
            get
            {
                if (_items == null || _monsterPrice <= 0) return false;
                var ids = new HashSet<string>(System.StringComparer.Ordinal);
                foreach (var item in _items) if (item == null || !item.IsValid || !ids.Add(item.Id)) return false;
                return true;
            }
        }
        public static CommerceCatalog CreateDefaults()
        {
            var catalog = CreateInstance<CommerceCatalog>();
            catalog._items = new[]
            {
                new ItemDefinition { Id=ItemIds.VitalDraught, DisplayName="Vital Draught", Description="Restore 25% max HP. Cannot revive a fainted monster.", Price=20, Effect=ItemEffect.Heal, Percent=25 },

                new ItemDefinition { Id=ItemIds.EmpowerTonic, DisplayName="Empower Tonic", Description="Gain 30% offence for 3 turns.", Price=30, Effect=ItemEffect.Empower, Percent=30, DurationTurns=3 },
                new ItemDefinition { Id=ItemIds.WeakeningVial, DisplayName="Weakening Vial", Description="Lower enemy offence by 25% for 3 turns.", Price=30, Effect=ItemEffect.Weaken, Percent=25, DurationTurns=3 },
                new ItemDefinition { Id=ItemIds.GreaterVitalDraught, DisplayName="Greater Vital Draught", Description="Restore 50% max HP. Cannot revive a fainted monster.", Price=45, Effect=ItemEffect.Heal, Percent=50 },
                new ItemDefinition { Id=ItemIds.EmpowerElixir, DisplayName="Empower Elixir", Description="Gain 30% offence for 5 turns.", Price=55, Effect=ItemEffect.Empower, Percent=30, DurationTurns=5 },
                new ItemDefinition { Id=ItemIds.WeakeningFlask, DisplayName="Weakening Flask", Description="Lower enemy offence by 25% for 5 turns.", Price=55, Effect=ItemEffect.Weaken, Percent=25, DurationTurns=5 }
            };
            var products=new List<ItemDefinition>(catalog._items);
            foreach(var element in Elements.All)products.Add(new ItemDefinition{Id=ItemIds.Prism(element),DisplayName=Elements.DisplayName(element)+" Prism",Description="Capture any wild companion. A matching element improves the chance; weakening the target helps.",Price=GameBalance.Current.PrismPrice,Effect=ItemEffect.Capture,Percent=1,IsPrism=true,PrismElement=element});
            catalog._items=products.ToArray();
            return catalog;
        }
#if UNITY_EDITOR
        public void AddMissingDefaults(CommerceCatalog defaults)
        {
            var items=new List<ItemDefinition>(_items);
            foreach(var item in defaults.Items)if(FindItem(item.Id)==null)items.Add(item);
            _items=items.ToArray();
        }
#endif
    }
}
