using System;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementIdentityTests
    {
        [Serializable] private sealed class SavedElement { public MapElement element; }

        [Test]
        public void SavedOrdinalsAndAssetKeysStayDistinct()
        {
            string[] names = { "Grass", "Water", "Fire", "Air", "Electric", "Ice", "Light", "Dark", "Poison", "Psychic", "Land", "Dragonic", "Mythic", "Metal", "Crystal", "Wood", "Glass", "Hybrid", "Tech" };
            string[] keys = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic", "terra", "dragonic", "mythic", "metal", "crystal", "wood", "glass", "hybrid", "tech" };
            Assert.That(Elements.All.Count, Is.EqualTo(19));
            for (int i = 0; i < names.Length; i++)
            {
                Assert.That(Elements.All[i].ToString(), Is.EqualTo(names[i]));
                Assert.That((int)Elements.All[i], Is.EqualTo(i));
                Assert.That(Elements.AssetKey(Elements.All[i]), Is.EqualTo(keys[i]));
                var saved = JsonUtility.FromJson<SavedElement>("{\"element\":" + i + "}");
                Assert.That(saved.element, Is.EqualTo(Elements.All[i]));
                Assert.That(JsonUtility.FromJson<SavedElement>(JsonUtility.ToJson(saved)).element, Is.EqualTo(saved.element));
            }
            Assert.That(Elements.All.Select(Elements.AssetKey).Distinct().Count(), Is.EqualTo(19));
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.AssetKey((MapElement)19));
        }

        [TestCase(MapElement.Land, 5)]
        [TestCase(MapElement.Dragonic, 6)]
        [TestCase(MapElement.Mythic, 6)]
        public void NativeArsenalsKeepTheirPublishedAttacksAndShields(MapElement element, int count)
        {
            var native = BattleSkills.NativeLearnset(element);
            Assert.That(native, Has.Count.EqualTo(count));
            Assert.That(native.Select(skill => skill.Kind).Distinct(),
                Is.EquivalentTo(new[] { SkillKind.Direct, SkillKind.Ranged, SkillKind.Shield }));
            Assert.That(native.All(skill => skill.Element == element && BattleSkillPipeline.IsPromoted(skill.Id)), Is.True);
            Assert.That(BattleSkills.ForElement(element), Is.Not.Empty);
        }
    }

    public sealed class LandDragonicMythicPhase3IntegrationTests
    {
        [TestCase(MapElement.Land)]
        [TestCase(MapElement.Dragonic)]
        [TestCase(MapElement.Mythic)]
        [Category("Phase3Integration")]
        public void ProductionArsenalIsRequiredBeforeMonsterAdmission(MapElement element)
        {
            Assert.That(BattleSkills.NativeLearnset(element), Is.Not.Empty,
                "Expected phase-2 integration gap: finish original native skills in phase 3 before admitting monsters.");
        }
    }
}
