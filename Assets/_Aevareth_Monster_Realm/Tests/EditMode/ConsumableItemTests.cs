using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Revival Potion/Draught, Skill Renewal Elixir/Tonic, Supreme Vital Draught, Purifying Draught, Aegis Tonic and Aegis Elixir.</summary>
    public sealed class ConsumableItemTests
    {
        private const string ItemArt = "Assets/_Aevareth_Monster_Realm/Art/UI/Commerce/Items/";
        private static readonly string[] NewIds =
        {
            ItemIds.RevivalPotion, ItemIds.RevivalDraught, ItemIds.SkillRenewalElixir, ItemIds.SkillRenewalTonic,
            ItemIds.SupremeVitalDraught, ItemIds.PurifyingDraught, ItemIds.AegisTonic, ItemIds.AegisElixir
        };

        private MonsterDefinition _lead, _reserve, _enemy;
        private CommerceCatalog _catalog;
        private string _folder, _path;
        private MonsterDefinition[] _monsters;
        private MapDefinition _map;

        [SetUp] public void SetUp()
        {
            _catalog = CommerceCatalog.CreateDefaults();
            _lead = Monster("lead", 50, 8); _reserve = Monster("reserve", 70, 8); _enemy = Monster("enemy", 500, 8);
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_catalog); Object.DestroyImmediate(_lead);
            Object.DestroyImmediate(_reserve); Object.DestroyImmediate(_enemy);
            if (_monsters != null) foreach (var monster in _monsters) Object.DestroyImmediate(monster);
            if (_map != null) Object.DestroyImmediate(_map);
            if (_folder != null && Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static MonsterDefinition Monster(string id, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id;
            monster.MaxHp = hp; monster.Attack = attack; monster.Defence = 1;
            monster.SkillProgression = BattleSkills.ForElement(monster.Element).Select(skill => skill.Id).ToArray();
            return monster;
        }

        private BattleState Party(int leadHp = 50, int reserveHp = 70, int seed = 72)
        {
            var battle = new BattleState(_lead, _enemy, false, seed, 15, 1, leadHp, MonsterStats.For(_lead, 1));
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(_lead, 15, leadHp, MonsterStats.For(_lead, 1), BattleSkills.ForElement(_lead.Element)),
                new BattlePartyMember(_reserve, 15, reserveHp, MonsterStats.For(_reserve, 1), BattleSkills.ForElement(_reserve.Element)) });
            return battle;
        }

        private ItemDefinition Item(string id) => _catalog.FindItem(id);

        private static bool Use(BattleState battle, ItemDefinition item, int target) =>
            (bool)typeof(BattleState).GetMethod("TryUseItem", BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(ItemDefinition), typeof(int) }, null).Invoke(battle, new object[] { item, target });

        private static Vector2Int PngSize(string assetPath)
        {
            // The IHDR chunk stores the real pixel size (the Editor's texture preview may be downscaled).
            byte[] bytes = File.ReadAllBytes(assetPath);
            int Read(int offset) => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
            return new Vector2Int(Read(16), Read(20));
        }

        private static int[] StatusTurns(BattleState battle, bool active = true)
        {
            var player = typeof(BattleState).GetField("_player", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(battle);
            return (int[])player.GetType().GetField("StatusTurns", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(player);
        }

        // ---------------------------------------------------------------- catalog and art

        [Test] public void DefaultsDefineTheSevenNewItemsAsValidDistinctProducts()
        {
            Assert.That(_catalog.IsValid, Is.True);
            Assert.That(_catalog.Items.Count(item => !item.IsPrism), Is.EqualTo(22),
                "Fourteen battle consumables and eight field items ship in defaults.");
            Assert.That(Item(ItemIds.FieldRecoveryKit).Effect, Is.EqualTo(ItemEffect.FullRecovery));
            Assert.That(_catalog.Items.Where(item => item.IsPrism).Select(item => item.PrismElement),
                Is.EquivalentTo(Elements.All), "Every supported element has exactly one default Prism.");
            foreach (string id in NewIds) Assert.That(Item(id)?.IsValid, Is.True, id);
            Assert.That(Item(ItemIds.RevivalPotion).Effect, Is.EqualTo(ItemEffect.Revive));
            Assert.That(Item(ItemIds.RevivalPotion).Percent, Is.EqualTo(100), "The Revival Potion returns a monster at 100% HP.");
            Assert.That(Item(ItemIds.RevivalDraught).Percent, Is.EqualTo(50));
            Assert.That(Item(ItemIds.SkillRenewalElixir).Effect, Is.EqualTo(ItemEffect.RestoreSkills));
            Assert.That(Item(ItemIds.SkillRenewalElixir).Percent, Is.EqualTo(100), "The Elixir resets every skill to full uses.");
            Assert.That(Item(ItemIds.SupremeVitalDraught).Effect, Is.EqualTo(ItemEffect.Heal));
            Assert.That(Item(ItemIds.SupremeVitalDraught).Percent, Is.EqualTo(100));
            Assert.That(Item(ItemIds.PurifyingDraught).Effect, Is.EqualTo(ItemEffect.Cleanse));
            Assert.That(Item(ItemIds.AegisTonic).Effect, Is.EqualTo(ItemEffect.Shield));
            Assert.That(Item(ItemIds.AegisElixir).Effect, Is.EqualTo(ItemEffect.Shield));
            Assert.That(Item(ItemIds.AegisElixir).DurationTurns, Is.GreaterThan(Item(ItemIds.AegisTonic).DurationTurns), "The Elixir shields for longer.");
        }

        [Test] public void StrongerTiersCostMoreThanTheirLesserVersions()
        {
            Assert.That(Item(ItemIds.RevivalPotion).Price, Is.GreaterThan(Item(ItemIds.RevivalDraught).Price));
            Assert.That(Item(ItemIds.SkillRenewalElixir).Price, Is.GreaterThan(Item(ItemIds.SkillRenewalTonic).Price));
            Assert.That(Item(ItemIds.SupremeVitalDraught).Price, Is.GreaterThan(Item(ItemIds.GreaterVitalDraught).Price));
            Assert.That(Item(ItemIds.GreaterVitalDraught).Price, Is.GreaterThan(Item(ItemIds.VitalDraught).Price));
        }

        [Test] public void InvalidNewItemShapesAreRejected()
        {
            var cleanse = new ItemDefinition { Id = "x", DisplayName = "X", Price = 5, Effect = ItemEffect.Cleanse, Percent = 50 };
            Assert.That(cleanse.IsValid, Is.False, "Purifying always removes every harmful effect.");
            var shield = new ItemDefinition { Id = "x", DisplayName = "X", Price = 5, Effect = ItemEffect.Shield, Percent = 30, DurationTurns = 0 };
            Assert.That(shield.IsValid, Is.False, "A shield needs a duration.");
            shield.DurationTurns = 6; Assert.That(shield.IsValid, Is.False);
            shield.DurationTurns = 3; Assert.That(shield.IsValid, Is.True);
            var revive = new ItemDefinition { Id = "x", DisplayName = "X", Price = 5, Effect = ItemEffect.Revive, Percent = 100, DurationTurns = 2 };
            Assert.That(revive.IsValid, Is.False);
        }

        [Test] public void SavedCatalogShipsEveryNewItemWithItsOwnArtworkAndMatchingDescription()
        {
            var saved = AssetDatabase.LoadAssetAtPath<CommerceCatalog>("Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Commerce/CommerceCatalog.asset");
            Assert.That(saved.IsValid, Is.True);
            var icons = new System.Collections.Generic.HashSet<Sprite>();
            foreach (var item in saved.Items.Where(item => !item.IsPrism)) { Assert.That(item.Icon, Is.Not.Null, item.Id); icons.Add(item.Icon); }
            Assert.That(icons.Count, Is.EqualTo(saved.Items.Count(item => !item.IsPrism)), "Every shop item outside the Prisms has its own icon.");
            Assert.That(saved.FindItem(ItemIds.FieldRecoveryKit).Icon,
                Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(ItemArt + ItemIds.FieldRecoveryKit + ".png")));
            Assert.That(icons.Count, Is.GreaterThanOrEqualTo(22), "The Wayfarer foods, Ticket, Tome and Seed keep their own icons.");
            var training = saved.FindItem(ItemIds.LearnSkillItem);
            Assert.That(training.DisplayName, Is.EqualTo("Skill Memory Tome"));
            Assert.That(training.Price, Is.EqualTo(Item(ItemIds.LearnSkillItem).Price));
            Assert.That(training.Description, Is.EqualTo(Item(ItemIds.LearnSkillItem).Description));
            foreach (string id in NewIds)
            {
                var item = saved.FindItem(id);
                Assert.That(item, Is.Not.Null, id);
                Assert.That(item.Description, Is.EqualTo(Item(id).Description), id + " description matches the shipped definition.");
                Assert.That(item.Price, Is.EqualTo(Item(id).Price), id);
                Assert.That(PngSize(ItemArt + id + ".png"), Is.EqualTo(PngSize(ItemArt + ItemIds.VitalDraught + ".png")),
                    id + " art has exactly the resolution of the existing item art.");
                var importer = (TextureImporter)AssetImporter.GetAtPath(ItemArt + id + ".png");
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), id);
                Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single), id);
                Assert.That(importer.mipmapEnabled, Is.False, id);
                Assert.That(importer.maxTextureSize, Is.EqualTo(2048), id);
            }
            // Pre-existing items keep their saved icons, prices and descriptions.
            Assert.That(saved.FindItem(ItemIds.VitalDraught).Price, Is.EqualTo(20));
            Assert.That(saved.FindItem(ItemIds.VitalDraught).Icon.name, Is.EqualTo("vital-draught"));
        }

        // ---------------------------------------------------------------- battle rules

        [Test] public void RevivalPotionRevivesAFaintedReserveAtFullHpAndCostsATurn()
        {
            var battle = Party(50, 0);
            var potion = Item(ItemIds.RevivalPotion);
            Assert.That(battle.CanSwitchPlayer(1), Is.False);
            Assert.That(battle.ItemUseError(potion, 1), Is.Empty);
            Assert.That(Use(battle, potion, 1), Is.True);
            var revived = battle.GetPartyMember(1);
            Assert.That(revived.Hp, Is.EqualTo(revived.MaxHp), "100% HP");
            Assert.That(battle.LastMessage, Does.Contain("revived"));
            Assert.That(battle.ActivePlayerIndex, Is.Zero, "Reviving does not switch the active companion.");
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(battle.LastEnemyActed, Is.True);
            Assert.That(battle.CanSwitchPlayer(1), Is.True, "The revived companion can join the battle.");
            Assert.That(battle.GetPartyContribution(0).HealingPerformed, Is.GreaterThan(0));
        }

        [Test] public void RevivalDraughtRevivesAtHalfHp()
        {
            var battle = Party(50, 0);
            Assert.That(Use(battle, Item(ItemIds.RevivalDraught), 1), Is.True);
            var revived = battle.GetPartyMember(1);
            Assert.That(revived.Hp, Is.EqualTo((revived.MaxHp * 50 + 99) / 100));
            Assert.That(revived.Hp, Is.LessThan(revived.MaxHp));
        }

        [Test] public void RevivalOnlyAppliesToAFaintedCompanion()
        {
            var battle = Party();
            var potion = Item(ItemIds.RevivalPotion);
            Assert.That(battle.ItemUseError(potion, 1), Is.EqualTo(BattleState.NotFaintedError));
            Assert.That(Use(battle, potion, 1), Is.False);
            Assert.That(battle.TurnNumber, Is.Zero, "A refused item takes no turn.");
            Assert.That(battle.ItemUseError(potion, 5), Is.Not.Empty);
            var single = new BattleState(_lead, _enemy, false, 3, 15, 1, 50, MonsterStats.For(_lead, 1));
            Assert.That(single.ItemUseError(potion), Is.EqualTo(BattleState.NotFaintedError), "A lone companion that is still standing cannot be revived.");
        }

        [Test] public void AFaintedActiveCompanionStillMustBeReplacedBeforeAnyItem()
        {
            var battle = Party(1);
            battle.Attack(false);
            Assert.That(battle.NeedsPlayerReplacement, Is.True);
            Assert.That(battle.ItemUseError(Item(ItemIds.RevivalPotion), 0), Is.EqualTo("Choose another companion first."));
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.ItemUseError(Item(ItemIds.RevivalPotion), 0), Is.Empty, "The fainted former lead can now be revived from the reserve.");
        }

        [Test] public void OtherHealingStillRefusesAFaintedCompanion()
        {
            var battle = Party(50, 0);
            Assert.That(battle.ItemUseError(Item(ItemIds.SupremeVitalDraught), 1), Is.EqualTo("This item cannot revive a fainted monster."));
            Assert.That(battle.ItemUseError(Item(ItemIds.SkillRenewalElixir), 1), Is.EqualTo("This item cannot revive a fainted monster."));
        }

        [Test] public void SupremeVitalDraughtRestoresEveryPoint()
        {
            var battle = Party(50, 10);
            Assert.That(Use(battle, Item(ItemIds.SupremeVitalDraught), 1), Is.True);
            Assert.That(battle.GetPartyMember(1).Hp, Is.EqualTo(battle.GetPartyMember(1).MaxHp));
        }

        [Test] public void SkillRenewalElixirRestoresEverySkillToFullAndTonicRestoresHalf()
        {
            var battle = Party();
            var skills = battle.GetPartySkills(0);
            Assert.That(battle.ItemUseError(Item(ItemIds.SkillRenewalElixir), 0), Is.EqualTo(BattleState.SkillsFullError), "Nothing to restore yet.");
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TryUseSkill(0), Is.True);
            int spent = skills[0].MaxUses - battle.GetPartySkillUses(0, 0);
            Assert.That(spent, Is.GreaterThan(0));
            int tonicRestores = Item(ItemIds.SkillRenewalTonic).SkillUsesRestored(skills[0]);
            Assert.That(tonicRestores, Is.InRange(1, skills[0].MaxUses));
            Assert.That(Use(battle, Item(ItemIds.SkillRenewalTonic), 0), Is.True);
            Assert.That(battle.GetPartySkillUses(0, 0), Is.EqualTo(Math.Min(skills[0].MaxUses, skills[0].MaxUses - spent + tonicRestores)));
            Assert.That(Use(battle, Item(ItemIds.SkillRenewalElixir), 0), Is.EqualTo(battle.GetPartySkillUses(0, 0) < skills[0].MaxUses));
            for (int slot = 0; slot < skills.Count; slot++)
                Assert.That(battle.GetPartySkillUses(0, slot), Is.EqualTo(skills[slot].MaxUses), "Skill " + slot);
            Assert.That(battle.ItemUseError(Item(ItemIds.SkillRenewalElixir), 0), Is.EqualTo(BattleState.SkillsFullError));
        }

        [Test] public void SkillRenewalWorksOnAReserveWithoutSwitching()
        {
            var battle = Party();
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.TrySwitchPlayer(0), Is.True);
            int reserveSpent = battle.GetPartySkills(1)[0].MaxUses - battle.GetPartySkillUses(1, 0);
            Assert.That(reserveSpent, Is.GreaterThan(0));
            Assert.That(Use(battle, Item(ItemIds.SkillRenewalElixir), 1), Is.True);
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
            Assert.That(battle.GetPartySkillUses(1, 0), Is.EqualTo(battle.GetPartySkills(1)[0].MaxUses));
        }

        [Test] public void PurifyingDraughtRemovesHarmfulEffectsOnly()
        {
            var battle = Party();
            var draught = Item(ItemIds.PurifyingDraught);
            Assert.That(battle.ItemUseError(draught, 0), Is.EqualTo(BattleState.NoHarmfulEffectError));
            var turns = StatusTurns(battle);
            turns[(int)StatusKind.Poison] = 3; turns[(int)StatusKind.Weaken] = 2; turns[(int)StatusKind.Sunder] = 2; turns[(int)StatusKind.Empower] = 2;
            Assert.That(battle.ItemUseError(draught, 0), Is.Empty);
            Assert.That(Use(battle, draught, 0), Is.True);
            turns = StatusTurns(battle);
            Assert.That(turns[(int)StatusKind.Poison] + turns[(int)StatusKind.Weaken] + turns[(int)StatusKind.Sunder], Is.Zero);
            Assert.That(turns[(int)StatusKind.Empower], Is.GreaterThan(0), "Helpful effects are kept.");
            Assert.That(battle.LastMessage, Does.Contain("cleansed"));
        }

        [Test] public void AegisTonicShieldsAThirtyPercentOfMaxHpAndReplacesTheActiveBuff()
        {
            var battle = Party();
            var aegis = Item(ItemIds.AegisTonic);
            Assert.That(Use(battle, Item(ItemIds.EmpowerTonic), 0), Is.True);
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.GreaterThan(0));
            Assert.That(Use(battle, aegis, 0), Is.True);
            Assert.That(battle.PlayerShield, Is.GreaterThan(0));
            int expectedMax = Math.Max(1, battle.PlayerMaxHp * 30 / 100);
            Assert.That(battle.PlayerShield, Is.LessThanOrEqualTo(expectedMax));
            Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.Zero, "One effect per monster: the shield replaces the buff.");
            Assert.That(battle.GetPartyContribution(0).SupportActions, Is.EqualTo(2));
            Assert.That(battle.ItemUseError(aegis, 0), Is.EqualTo("A shield is already active."));
        }

        // ---------------------------------------------------------------- session: persistence and world use

        private void WorldFixture()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethItemTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            _monsters = new MonsterDefinition[51];
            for (int i = 0; i < _monsters.Length; i++)
            {
                var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
                monster.Id = "m" + i; monster.DisplayName = monster.Id;
                monster.Element = (MapElement)(i == 50 ? 0 : i / 5);
                monster.SkillProgression = BattleSkills.NativeLearnset(monster.Element).Select(skill => skill.Id).ToArray();
                monster.MaxHp = 80; monster.Attack = 12; monster.Defence = 6;
                _monsters[i] = monster;
            }
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "item-realm"; _map.DisplayName = "Item Realm"; _map.EncounterPool = _monsters;
            _map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, WildPool = new[] { _monsters[50] } } };
        }

        private WorldSession Load(string[] captured, string extra = "")
        {
            WorldFixture();
            string ids = string.Join(",", captured.Select(id => "\"" + id + "\""));
            File.WriteAllText(_path, "{\"version\":13,\"coins\":1000,\"skillSeed\":7,\"activeMonsterId\":\"m0\",\"capturedMonsterIds\":[" + ids + "]" + extra + "}");
            return new WorldSession(_path);
        }

        [Test] public void RevivalInBattleIsSavedAtomicallyAndSurvivesARestart()
        {
            var session = Load(new[] { "m1" }, ",\"monsterHealth\":[{\"monsterId\":\"m0\",\"hp\":1}]");
            Assert.That(session.TryEquipMonster("m1", "m0", _monsters), Is.True, session.LastError);
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.RevivalPotion, 1, "buy-revive"), Is.True, session.LastError);
            _monsters[50].MaxHp = 400; _monsters[50].Attack = 100;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            var battle = session.CreateBattle("m0", _monsters, 72);
            for (int i = 0; i < 10 && !battle.NeedsPlayerReplacement && !battle.IsOver; i++) Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.NeedsPlayerReplacement, Is.True, "The lead faints with a healthy reserve available.");
            Assert.That(session.TrySwitchBattleMonster(battle, 1, "switch", battle.TurnNumber), Is.True, session.LastError);
            var potion = Item(ItemIds.RevivalPotion);
            Assert.That(battle.GetPartyMember(0).Hp, Is.Zero);
            Assert.That(session.TryUseBattleItem(battle, potion, 0, "revive-lead", battle.TurnNumber), Is.True, session.LastError);
            Assert.That(battle.GetPartyMember(0).Hp, Is.EqualTo(battle.GetPartyMember(0).MaxHp));
            Assert.That(session.Progress.GetItemCount(ItemIds.RevivalPotion), Is.Zero);
            Assert.That(session.Progress.GetMonsterHp(_monsters[0]), Is.EqualTo(session.Progress.GetMonsterStats(_monsters[0]).MaxHp));
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Progress.GetMonsterHp(_monsters[0]), Is.EqualTo(reloaded.Progress.GetMonsterStats(_monsters[0]).MaxHp));
            Assert.That(reloaded.Progress.GetItemCount(ItemIds.RevivalPotion), Is.Zero);
        }

        [Test] public void SkillRenewalInBattleRefundsSavedUsesSoLaterMovesStillWork()
        {
            var session = Load(new[] { "m1" });
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.SkillRenewalElixir, 1, "buy-renew"), Is.True, session.LastError);
            _monsters[50].MaxHp = 4000; _monsters[50].Attack = 1;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            var battle = session.CreateBattle("m0", _monsters, 42);
            var skill = battle.Skills[0];
            Assert.That(session.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "move-1", battle.TurnNumber), Is.True, session.LastError);
            Assert.That(session.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "move-2", battle.TurnNumber), Is.True, session.LastError);
            Assert.That(session.Progress.GetSkillUses("m0", skill), Is.EqualTo(skill.MaxUses - 2));
            var elixir = Item(ItemIds.SkillRenewalElixir);
            Assert.That(session.TryUseBattleItem(battle, elixir, 0, "renew", battle.TurnNumber), Is.True, session.LastError);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(skill.MaxUses));
            Assert.That(session.Progress.GetSkillUses("m0", skill), Is.EqualTo(skill.MaxUses), "The refund is saved, not erased by the next persistence pass.");
            Assert.That(session.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "move-3", battle.TurnNumber), Is.True, session.LastError);
            Assert.That(session.Progress.GetSkillUses("m0", skill), Is.EqualTo(skill.MaxUses - 1));
            Assert.That(new WorldSession(_path).Progress.GetSkillUses("m0", skill), Is.EqualTo(skill.MaxUses - 1));
        }

        private BattleState CinematicFixture(out WorldSession session)
        {
            session = Load(new[] { "m1" });
            _monsters[0].SkillProgression = new[] { "grass-rootfist-barrage" };
            _monsters[50].MaxHp = 4000; _monsters[50].Attack = 1;
            session.SelectMap(_map); session.VisitNode(_map, "wild", 1);
            return session.CreateBattle("m0", _monsters, 42);
        }

        private static bool DeferredSkill(WorldSession session, BattleState battle, string receipt, int turn)
        {
            var method = typeof(WorldSession).GetMethod("TryExecuteBattleCommand");
            Assert.That(method.GetParameters().Length, Is.EqualTo(6), "The transaction owner must support deferred hit publication.");
            return (bool)method.Invoke(session, new object[] { battle, BattleCommandKind.Skill, 0, receipt, turn, true });
        }

        [Test] public void DeferredHitsSecureTheWholeTurnBeforePublishingAndReceiptRetriesDoNotAdvanceIt()
        {
            var battle = CinematicFixture(out var session);
            int hp = battle.EnemyHp, uses = battle.GetSkillUses(0), turn = battle.TurnNumber;
            Assert.That(DeferredSkill(session, battle, "cinematic-turn", turn), Is.True, session.LastError);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp)); Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses));
            string secured = File.ReadAllText(_path);
            var reloaded = new WorldSession(_path);
            var saved = (ItemBattleCheckpoint)typeof(WorldProgress).GetProperty("PendingItemBattle", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(reloaded.Progress);
            Assert.That(saved.state.enemy.hp, Is.LessThan(hp));
            Assert.That(DeferredSkill(session, battle, "cinematic-turn", turn), Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp), "Retry is a receipt, never another strike.");
            Assert.That(session.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "another-turn", turn), Is.False);
            var publish = typeof(WorldSession).GetMethod("TryPublishBattleHit", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(publish, Is.Not.Null);
            Assert.That((bool)publish.Invoke(session, new object[] { battle, false, 0 }), Is.True);
            Assert.That(battle.EnemyHp, Is.InRange(saved.state.enemy.hp + 1, hp - 1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(secured), "A marker never persists an intermediate checkpoint.");
            session.CancelEncounter();
            Assert.That(battle.EnemyHp, Is.EqualTo(saved.state.enemy.hp));
        }

        [Test] public void FailedCinematicSavePublishesNoHealthUsesOrPendingTurn()
        {
            var battle = CinematicFixture(out var session);
            int hp = battle.EnemyHp, uses = battle.GetSkillUses(0), turn = battle.TurnNumber;
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(DeferredSkill(session, battle, "failed-cinematic", turn), Is.False);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp)); Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses));
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
        }

        [Test] public void RecoveryDuringHitPlaybackKeepsTheSecuredPartyHealth()
        {
            var battle = CinematicFixture(out var session);
            typeof(BattleState).GetProperty("EnemyIntentSkill", BindingFlags.Instance | BindingFlags.Public).SetValue(battle, null);
            Assert.That(session.TryUpdateRecovery("m0", _monsters), Is.True);
            Assert.That(DeferredSkill(session, battle, "recovery-cinematic", battle.TurnNumber), Is.True);
            int securedHp = session.Progress.GetMonsterHp(_monsters[0]);
            Assert.That(battle.PlayerHp, Is.GreaterThan(securedHp), "The reply is secured but has not appeared yet.");
            string secured = File.ReadAllText(_path);
            Assert.That(session.TryUpdateRecovery(), Is.True);
            Assert.That(session.Progress.GetMonsterHp(_monsters[0]), Is.EqualTo(securedHp));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(secured), "Recovery cannot save intermediate fighter HP.");
        }

        [Test] public void InventoryUseRevivesAFaintedMonsterAndRefusesAHealthyOne()
        {
            var session = Load(new[] { "m1" }, ",\"monsterHealth\":[{\"monsterId\":\"m1\",\"hp\":0}]");
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.RevivalPotion, 2, "buy-two"), Is.True, session.LastError);
            var potion = Item(ItemIds.RevivalPotion);
            Assert.That(session.InventoryItemUseError(potion, "m0", "m0", _monsters), Is.EqualTo("This monster has not fainted."));
            Assert.That(session.TryUseInventoryItem(_catalog, ItemIds.RevivalPotion, "m1", "m0", _monsters, "revive-m1"), Is.True, session.LastError);
            Assert.That(session.Progress.GetMonsterHp(_monsters[1]), Is.EqualTo(session.Progress.GetMonsterStats(_monsters[1]).MaxHp));
            Assert.That(session.IsMonsterSleeping(_monsters[1]), Is.False);
            Assert.That(session.Progress.GetItemCount(ItemIds.RevivalPotion), Is.EqualTo(1));
            Assert.That(session.TryUseInventoryItem(_catalog, ItemIds.RevivalPotion, "m1", "m0", _monsters, "revive-m1-again"), Is.False, "Already revived.");
            Assert.That(session.Progress.GetItemCount(ItemIds.RevivalPotion), Is.EqualTo(1));
        }

        [Test] public void InventoryRevivalDraughtReturnsHalfHp()
        {
            var session = Load(new[] { "m1" }, ",\"monsterHealth\":[{\"monsterId\":\"m1\",\"hp\":0}]");
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.RevivalDraught, 1, "buy-half"), Is.True, session.LastError);
            Assert.That(session.TryUseInventoryItem(_catalog, ItemIds.RevivalDraught, "m1", "m0", _monsters, "revive-half"), Is.True, session.LastError);
            int maximum = session.Progress.GetMonsterStats(_monsters[1]).MaxHp;
            Assert.That(session.Progress.GetMonsterHp(_monsters[1]), Is.EqualTo((maximum * 50 + 99) / 100));
            Assert.That(session.IsMonsterRecoveringFromFaint(_monsters[1]), Is.True);
            Assert.That(new WorldSession(_path).IsMonsterRecoveringFromFaint(_monsters[1]), Is.True);
        }

        [Test] public void InventorySkillRenewalRestoresSpentUsesAndBattleOnlyItemsAreRefused()
        {
            var session = Load(new[] { "m1" });
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.SkillRenewalElixir, 1, "buy-elixir"), Is.True, session.LastError);
            Assert.That(session.TryPurchaseItem(_catalog, ItemIds.AegisTonic, 1, "buy-aegis"), Is.True, session.LastError);
            Assert.That(session.InventoryItemUseError(Item(ItemIds.SkillRenewalElixir), "m0", "m0", _monsters), Is.Not.Empty, "Nothing to restore on a fresh monster.");
            Assert.That(session.InventoryItemUseError(Item(ItemIds.AegisTonic), "m0", "m0", _monsters), Is.EqualTo("Use this item during battle."));
            Assert.That(session.InventoryItemUseError(Item(ItemIds.PurifyingDraught), "m0", "m0", _monsters), Is.EqualTo("Use this item during battle."));
        }
    }
}
