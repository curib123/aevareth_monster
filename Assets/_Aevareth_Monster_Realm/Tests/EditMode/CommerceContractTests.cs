using System;
using Aevareth.Adventure;
using NUnit.Framework;
namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceContractTests
    {
        [Test] public void ApprovedItemCatalogHasAnAuthoritativeRuntimeDefinition()
        { Assert.That(typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.CommerceCatalog"),Is.Not.Null); }
        [Test] public void PurchasesAndItemUseAreOwnedByTheExistingSession()
        {
            var session=typeof(WorldSession);
            Assert.That(session.GetMethod("TryPurchaseItem",new[]{typeof(CommerceCatalog),typeof(string),typeof(int),typeof(string)}),Is.Not.Null);
            Assert.That(session.GetMethod("TryPurchaseMonster",new[]{typeof(CommerceCatalog),typeof(MonsterDefinition),typeof(string),typeof(MapDefinition[]),typeof(string),typeof(MonsterDefinition[])}),Is.Not.Null);
            Assert.That(session.GetMethod("TryUseInventoryItem",new[]{typeof(CommerceCatalog),typeof(string),typeof(string),typeof(string),typeof(MonsterDefinition[]),typeof(string)}),Is.Not.Null);
            Assert.That(session.GetMethod("TryUseBattleItem",new[]{typeof(BattleState),typeof(ItemDefinition),typeof(string)}),Is.Not.Null);
            var targetedUse = session.GetMethod("TryUseBattleItem",new[]{typeof(BattleState),typeof(ItemDefinition),typeof(int),typeof(string),typeof(int),typeof(bool)});
            Assert.That(targetedUse,Is.Not.Null);
            Assert.That(targetedUse.GetParameters()[5].DefaultValue,Is.EqualTo(false));
            Assert.That(session.GetMethod("TryResumeItemBattle",new[]{typeof(MapDefinition[]),typeof(MonsterDefinition[]),typeof(string)}),Is.Not.Null);
        }
        [Test] public void AuthoredAndDefaultItemDescriptionsExplainTheirActualEffects()
        {
            var authored=CommerceCatalog.Load();var defaults=CommerceCatalog.CreateDefaults();
            try
            {
                Assert.That(authored,Is.Not.Null);
                foreach(var catalog in new[]{authored,defaults})
                foreach(var item in catalog.Items)
                {
                    Assert.That(item.Description,Is.Not.Null.And.Not.Empty,item.Id);
                    Assert.That(item.Description.Length,Is.LessThanOrEqualTo(110),item.Id);
                    Assert.That(item.Description.EndsWith("."),Is.True,item.Id);
                    switch(item.Effect)
                    {
                        case ItemEffect.Heal:
                            Assert.That(item.Description,Does.Contain(item.Percent+"% maximum HP"),item.Id);
                            Assert.That(item.Description,Does.Contain("living monster"),item.Id);break;
                        case ItemEffect.Empower:
                        case ItemEffect.Weaken:
                            Assert.That(item.Description,Does.Contain(item.Percent+"%"),item.Id);
                            Assert.That(item.Description,Does.Contain(item.DurationTurns+(item.DurationTurns==1?" turn":" turns")),item.Id);
                            Assert.That(item.Description,Does.Contain("offence"),item.Id);
                            Assert.That(item.Description,Does.Contain("battle"),item.Id);break;
                        case ItemEffect.Capture:
                            Assert.That(item.Description,Does.Contain("Attempt to capture a wild monster"),item.Id);
                            Assert.That(item.Description,Does.Contain(Elements.DisplayName(item.PrismElement)),item.Id);
                            Assert.That(item.Description,Does.Contain("higher chance"),item.Id);break;
                        case ItemEffect.Revive:
                            Assert.That(item.Description,Does.Contain("fainted monster"),item.Id);
                            Assert.That(item.Description,Does.Contain(item.Percent+"% of its maximum HP"),item.Id);break;
                        case ItemEffect.RestoreSkills:
                            Assert.That(item.Description,Does.Contain("uses of every skill"),item.Id);
                            Assert.That(item.Description,Does.Contain("living monster"),item.Id);
                            Assert.That(item.Description,Does.Contain(item.Percent>=100?"Fully restore":"Restore half"),item.Id);break;
                        case ItemEffect.FullRecovery:
                            Assert.That(item.Description, Does.Contain("Revive").And.Contain("fully restore").And.
                                Contain("HP and skill uses").And.Contain("outside battle"), item.Id); break;
                        case ItemEffect.Cleanse:
                            Assert.That(item.Description,Does.Contain("Poison, Weaken and Sunder"),item.Id);
                            Assert.That(item.Description,Does.Contain("battle"),item.Id);break;
                        case ItemEffect.Shield:
                            Assert.That(item.Description,Does.Contain(item.Percent+"% of its maximum HP"),item.Id);
                            Assert.That(item.Description,Does.Contain(item.DurationTurns+(item.DurationTurns==1?" turn":" turns")),item.Id);
                            Assert.That(item.Description,Does.Contain("battle"),item.Id);break;
                        case ItemEffect.LearnSkill:
                            Assert.That(item.Description,Does.Contain("unlocked skill"),item.Id);
                            Assert.That(item.Description,Does.Contain("Skills tab"),item.Id);break;
                        case ItemEffect.MonsterExperience:
                            Assert.That(item.Description,Does.Contain(item.Percent+"%"),item.Id);
                            Assert.That(item.Description,Does.Contain("EXP span"),item.Id);break;
                        case ItemEffect.ResetTraining:
                            Assert.That(item.Description,Does.Contain("stat points"),item.Id);
                            Assert.That(item.Description,Does.Contain("redistribute"),item.Id);break;
                        case ItemEffect.DrawTicket:
                            Assert.That(item.Description,Does.Contain("Draw Hub"),item.Id);break;
                        default: Assert.Fail("Unexpected effect for "+item.Id);break;
                    }
                }
            }
            finally {UnityEngine.Object.DestroyImmediate(defaults);}
        }
    }
}
