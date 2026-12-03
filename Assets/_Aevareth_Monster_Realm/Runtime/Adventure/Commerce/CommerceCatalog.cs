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
        internal static bool CanListMonster(MonsterDefinition monster) => monster != null && !monster.IsRetired &&
            (monster.Kind == MonsterKind.Wild && monster.AcquisitionMethods == MonsterAcquisitionMethods.Legacy ||
             (monster.AcquisitionMethods & (MonsterAcquisitionMethods.WildEncounter | MonsterAcquisitionMethods.Shop)) != 0);
        internal static bool HasConfiguredShopOffer(MonsterDefinition monster) => monster != null &&
            (monster.AcquisitionMethods & MonsterAcquisitionMethods.Shop) != 0;
        public int MonsterPriceFor(MonsterDefinition monster) =>
            HasConfiguredShopOffer(monster) && monster.ShopPriceOverride > 0
                ? monster.ShopPriceOverride : _monsterPrice;
        /// <summary>The flat default companion price is always Coins; a configured shop offer can override the currency.</summary>
        public Currency MonsterPriceCurrencyFor(MonsterDefinition monster) =>
            HasConfiguredShopOffer(monster) && monster.ShopPriceOverride > 0
                ? monster.ShopPriceCurrency : Currency.Coins;
        public int MonsterPurchaseLevelFor(MonsterDefinition monster) =>
            HasConfiguredShopOffer(monster) && monster.AcquiredLevelOverride > 0 &&
            monster.AcquiredLevelOverride <= MonsterGrowth.MaxLevel ? monster.AcquiredLevelOverride : 1;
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
                new ItemDefinition { Id=ItemIds.VitalDraught, DisplayName="Vital Draught", Description="Restore 25% maximum HP to a living monster.", Price=20, Effect=ItemEffect.Heal, Percent=25 },

                new ItemDefinition { Id=ItemIds.EmpowerTonic, DisplayName="Empower Tonic", Description="Increase a companion's offence by 30% for 3 turns in battle.", Price=30, Effect=ItemEffect.Empower, Percent=30, DurationTurns=3 },
                new ItemDefinition { Id=ItemIds.WeakeningVial, DisplayName="Weakening Vial", Description="Reduce an enemy's offence by 25% for 3 turns in battle.", Price=30, Effect=ItemEffect.Weaken, Percent=25, DurationTurns=3 },
                new ItemDefinition { Id=ItemIds.GreaterVitalDraught, DisplayName="Greater Vital Draught", Description="Restore 50% maximum HP to a living monster.", Price=45, Effect=ItemEffect.Heal, Percent=50 },
                new ItemDefinition { Id=ItemIds.EmpowerElixir, DisplayName="Empower Elixir", Description="Increase a companion's offence by 30% for 5 turns in battle.", Price=55, Effect=ItemEffect.Empower, Percent=30, DurationTurns=5 },
                new ItemDefinition { Id=ItemIds.WeakeningFlask, DisplayName="Weakening Flask", Description="Reduce an enemy's offence by 25% for 5 turns in battle.", Price=55, Effect=ItemEffect.Weaken, Percent=25, DurationTurns=5 },
                new ItemDefinition { Id=ItemIds.RevivalPotion, DisplayName="Revival Potion", Description="Revive a fainted monster with 100% of its maximum HP.", Price=110, Effect=ItemEffect.Revive, Percent=100 },
                new ItemDefinition { Id=ItemIds.SkillRenewalElixir, DisplayName="Skill Renewal Elixir", Description="Fully restore the uses of every skill a living monster knows.", Price=60, Effect=ItemEffect.RestoreSkills, Percent=100 },
                new ItemDefinition { Id=ItemIds.FieldRecoveryKit, DisplayName="Field Recovery Kit", Description="Revive one companion and fully restore its HP and skill uses outside battle.", Price=180, Effect=ItemEffect.FullRecovery, Percent=100 },
                new ItemDefinition { Id=ItemIds.RevivalDraught, DisplayName="Revival Draught", Description="Revive a fainted monster with 50% of its maximum HP.", Price=60, Effect=ItemEffect.Revive, Percent=50 },
                new ItemDefinition { Id=ItemIds.SkillRenewalTonic, DisplayName="Skill Renewal Tonic", Description="Restore half of the uses of every skill a living monster knows.", Price=30, Effect=ItemEffect.RestoreSkills, Percent=50 },
                new ItemDefinition { Id=ItemIds.SupremeVitalDraught, DisplayName="Supreme Vital Draught", Description="Restore 100% maximum HP to a living monster.", Price=90, Effect=ItemEffect.Heal, Percent=100 },
                new ItemDefinition { Id=ItemIds.PurifyingDraught, DisplayName="Purifying Draught", Description="Remove Poison, Weaken and Sunder from a companion in battle.", Price=25, Effect=ItemEffect.Cleanse, Percent=100 },
                new ItemDefinition { Id=ItemIds.AegisTonic, DisplayName="Aegis Tonic", Description="Shield a companion for 30% of its maximum HP for 3 turns in battle.", Price=35, Effect=ItemEffect.Shield, Percent=30, DurationTurns=3 },
                new ItemDefinition { Id=ItemIds.AegisElixir, DisplayName="Aegis Elixir", Description="Shield a companion for 30% of its maximum HP for 5 turns in battle. Priced in Crystals.", Price=GameBalance.Current.AegisElixirPrice, PriceCurrency=Currency.Crystals, Effect=ItemEffect.Shield, Percent=30, DurationTurns=5 },
                new ItemDefinition { Id=ItemIds.LearnSkillItem, DisplayName="Skill Memory Tome", Description="Learn or equip one unlocked skill from a companion's Skills tab.", Price=150, Effect=ItemEffect.LearnSkill, Percent=1 },
                new ItemDefinition { Id=ItemIds.GrowthBerry, DisplayName="Growth Berry", Description="Grants 25% of this companion's current level EXP span.", Price=60, Effect=ItemEffect.MonsterExperience, Percent=25 },
                new ItemDefinition { Id=ItemIds.SpiritFruit, DisplayName="Spirit Fruit", Description="Grants 50% of this companion's current level EXP span.", Price=130, Effect=ItemEffect.MonsterExperience, Percent=50 },
                new ItemDefinition { Id=ItemIds.ElderNectar, DisplayName="Elder Nectar", Description="Grants 100% of this companion's current level EXP span.", Price=280, Effect=ItemEffect.MonsterExperience, Percent=100 },
                new ItemDefinition { Id=ItemIds.AstralFeast, DisplayName="Astral Feast", Description="Grants 200% of this companion's current level EXP span.", Price=600, Effect=ItemEffect.MonsterExperience, Percent=200 },
                new ItemDefinition { Id=WayfarerDrawCatalog.DrawTicketId, DisplayName="Draw Ticket", Description="Redeem at the Wayfarer Draw Hub for one Item, Monster, or Mixed Draw.", Price=180, Effect=ItemEffect.DrawTicket, Percent=1 },
                new ItemDefinition { Id=ItemIds.TrainingResetSeed, DisplayName="Training Reset Seed", Description="Refund a companion's spent stat points so you can redistribute them.", Price=100, Effect=ItemEffect.ResetTraining, Percent=1 }
            };
            var products=new List<ItemDefinition>(catalog._items);
            foreach(var element in Elements.All)products.Add(new ItemDefinition{Id=ItemIds.Prism(element),DisplayName=Elements.DisplayName(element)+" Prism",Description="Attempt to capture a wild monster, with a higher chance against "+Elements.DisplayName(element)+" monsters.",Price=GameBalance.Current.PrismPrice,Effect=ItemEffect.Capture,Percent=1,IsPrism=true,PrismElement=element});
            catalog._items=products.ToArray();
            return catalog;
        }
#if UNITY_EDITOR
        public void AddMissingItem(ItemDefinition item)
        {
            if (item == null || !item.IsValid || FindItem(item.Id) != null) return;
            System.Array.Resize(ref _items, _items.Length + 1);
            _items[_items.Length - 1] = item;
        }

        public void AddMissingDefaults(CommerceCatalog defaults)
        {
            var items=new List<ItemDefinition>(_items);
            foreach(var item in defaults.Items)if(FindItem(item.Id)==null)items.Add(item);
            _items=items.ToArray();
        }
#endif
    }
}
