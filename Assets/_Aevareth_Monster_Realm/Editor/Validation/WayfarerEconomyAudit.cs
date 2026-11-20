using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Measures purchasing power against wallets earned by the existing campaign strategies.</summary>
    public static class WayfarerEconomyAudit
    {
        private static readonly (string Id, int Price)[] CoinTargets =
        {
            (ItemIds.GrowthBerry, 60), (ItemIds.SpiritFruit, 130), (ItemIds.ElderNectar, 280), (ItemIds.AstralFeast, 600),
            (WayfarerDrawCatalog.DrawTicketId, 180), (ItemIds.TrainingResetSeed, 100), (ItemIds.LearnSkillItem, 150)
        };

        [Serializable]
        private sealed class Audit
        {
            public string Scope, Unity, TestSession;
            public int RepeatWildCoins, MaxItemStack;
            public Price[] Shop;
            public RunResult[] Runs;
        }

        [Serializable]
        private sealed class Price
        {
            public string Id, Name;
            public int Coins, ExperiencePercentOfLevelSpan, RepeatWildWins;
            public float CoinsPerFullLevelSpan;
        }

        [Serializable]
        private sealed class RunResult
        {
            public RealmCampaignStrategyAudit.Report Campaign;
            public WorldPurchasingPower[] PurchasingPower;
        }

        [Serializable]
        private sealed class WorldPurchasingPower
        {
            public string World;
            public int CoinBalance, CrystalBalance, ShopCoinsSpentSoFar;
            public ItemPower[] Items;
            public DrawPower[] Draws;
        }

        [Serializable]
        private sealed class ItemPower
        {
            public string Item;
            public int Owned, AffordableWithCoinsAndBagSpace;
            public int AffordableExperiencePercentOfLevelSpan;
        }

        [Serializable]
        private sealed class DrawPower
        {
            public string Mode;
            public int CrystalCost, TicketCost, CoinEquivalentViaPurchasedTickets;
            public int AffordableWithCrystals, AffordableWithOwnedTickets, AffordableWithOwnedAndPurchasedTickets;
        }

        public static void Run()
        {
            string output = RealmBalanceAudit.ReadOnlyOutputPath();
            Directory.CreateDirectory(output);
            string path = Path.Combine(output, "wayfarer-economy.json");
            if (File.Exists(path)) throw new InvalidOperationException("Use a fresh economy audit output directory.");
            var commerce = CommerceCatalog.Load();
            var draws = Resources.Load<WayfarerDrawCatalog>(WayfarerDrawCatalog.ResourcePath);
            var balance = GameBalance.Current;
            if (commerce == null || !commerce.IsValid || draws == null || !draws.IsValid)
                throw new InvalidOperationException("Author the valid Shop and Draw catalogs before measuring the campaign.");
            if (balance.RepeatWildCoins <= 0)
                throw new InvalidOperationException("A repeat wild battle must grant Coins to measure those wins against prices.");

            var prices = CoinTargets.Select(target =>
            {
                var item = commerce.FindItem(target.Id);
                if (item == null || !item.IsValid || item.PriceCurrency != Currency.Coins || item.Price != target.Price)
                    throw new InvalidOperationException(target.Id + " must be authored at " + target.Price + " Coins.");
                int experience = item.Effect == ItemEffect.MonsterExperience ? item.Percent : 0;
                return new Price
                {
                    Id = item.Id, Name = item.DisplayName, Coins = item.Price,
                    RepeatWildWins = (item.Price + balance.RepeatWildCoins - 1) / balance.RepeatWildCoins,
                    ExperiencePercentOfLevelSpan = experience,
                    CoinsPerFullLevelSpan = experience > 0 ? item.Price * 100f / experience : 0f
                };
            }).ToArray();
            var paid = new[] { DrawMode.Item, DrawMode.Monster, DrawMode.Mixed }.Select(draws.Find).ToArray();
            var starters = new[] { (Id: "leafkit", Seed: 7), (Id: "aquafin", Seed: 43), (Id: "flampio", Seed: 109) };
            var policies = new[]
            {
                (Policy: RealmCampaignStrategyAudit.Strategy.MainStory, Shop: false),
                (Policy: RealmCampaignStrategyAudit.Strategy.MainStory, Shop: true),
                (Policy: RealmCampaignStrategyAudit.Strategy.Balanced, Shop: true),
                (Policy: RealmCampaignStrategyAudit.Strategy.OptionalQuests, Shop: true)
            };
            var runs = (from policy in policies
                        from starter in starters
                        select Measure(RealmCampaignStrategyAudit.Simulate(policy.Policy, starter.Id, starter.Seed, policy.Shop),
                            prices, paid, balance.MaxItemStack)).ToArray();
            var audit = new Audit
            {
                Scope = "Fresh offline campaigns. No draw, ad or periodic reward commands were used. " +
                    "Shop-enabled policies may purchase Skill Memory Tomes from earned Coins. " +
                    "Shop-disabled campaigns may use items they earned. Purchasing-power rows are independent alternatives " +
                    "based on the end-of-world wallet and inventory. They do not spend any currency or forecast random prizes. " +
                    "Food value is a percentage of a full current-level XP span, subject to the game's cap. " +
                    "Campaign simulation uses real battle and travel commands without course physics or device timing.",
                Unity = Application.unityVersion,
                TestSession = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"),
                RepeatWildCoins = balance.RepeatWildCoins,
                MaxItemStack = balance.MaxItemStack,
                Shop = prices,
                Runs = runs
            };
            File.WriteAllText(path, JsonUtility.ToJson(audit, true));
            foreach (var run in runs)
            {
                var campaign = run.Campaign;
                var last = run.PurchasingPower.LastOrDefault();
                Debug.Log($"WAYFARER_ECONOMY {campaign.Policy}/{campaign.Starter}/{campaign.Seed} shop={campaign.ShopPurchasesAllowed} " +
                    $"complete={campaign.Completed} worlds={campaign.Worlds.Length} coins={last?.CoinBalance ?? campaign.OpeningCoins} " +
                    $"crystals={last?.CrystalBalance ?? campaign.OpeningCrystals} spent={last?.ShopCoinsSpentSoFar ?? 0} blocker={campaign.Blocker}");
            }
            var noShop = runs.Where(run => !run.Campaign.ShopPurchasesAllowed).ToArray();
            if (noShop.Any(run => !run.Campaign.Completed ||
                !run.Campaign.Worlds.Select(world => world.World).SequenceEqual(RealmAdventureContent.WorldIds) ||
                run.Campaign.Worlds.Any(world => world.ShopCoinsSpent != 0)))
                throw new InvalidOperationException("A shop-disabled journey did not complete all ten worlds at zero spend. See " + path);
        }

        private static RunResult Measure(RealmCampaignStrategyAudit.Report campaign, Price[] prices, DrawPool[] paid, int maxStack)
        {
            int spent = 0;
            int ticketPrice = prices.Single(price => price.Id == WayfarerDrawCatalog.DrawTicketId).Coins;
            var worlds = campaign.Worlds.Select(world =>
            {
                spent = checked(spent + world.ShopCoinsSpent);
                int tickets = Stock(world, WayfarerDrawCatalog.DrawTicketId);
                return new WorldPurchasingPower
                {
                    World = world.World, CoinBalance = world.CoinBalance, CrystalBalance = world.CrystalBalance,
                    ShopCoinsSpentSoFar = spent,
                    Items = prices.Select(price =>
                    {
                        int owned = Stock(world, price.Id);
                        int count = Math.Min(world.CoinBalance / price.Coins, Math.Max(0, maxStack - owned));
                        return new ItemPower
                        {
                            Item = price.Id, Owned = owned, AffordableWithCoinsAndBagSpace = count,
                            AffordableExperiencePercentOfLevelSpan = count * price.ExperiencePercentOfLevelSpan
                        };
                    }).ToArray(),
                    Draws = paid.Select(pool => new DrawPower
                    {
                        Mode = pool.Mode.ToString(), CrystalCost = pool.CrystalCost, TicketCost = pool.TicketCost,
                        CoinEquivalentViaPurchasedTickets = ticketPrice * pool.TicketCost,
                        AffordableWithCrystals = world.CrystalBalance / pool.CrystalCost,
                        AffordableWithOwnedTickets = tickets / pool.TicketCost,
                        AffordableWithOwnedAndPurchasedTickets = (tickets + world.CoinBalance / ticketPrice) / pool.TicketCost
                    }).ToArray()
                };
            }).ToArray();
            return new RunResult { Campaign = campaign, PurchasingPower = worlds };
        }

        private static int Stock(RealmCampaignStrategyAudit.WorldResult world, string itemId)
        {
            string prefix = itemId + ":";
            string item = world.RemainingItems.FirstOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
            return item == null ? 0 : int.Parse(item.Substring(prefix.Length), CultureInfo.InvariantCulture);
        }
    }
}
