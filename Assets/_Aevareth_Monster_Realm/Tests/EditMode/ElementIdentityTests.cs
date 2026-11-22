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
            string[] names = { "Grass", "Water", "Fire", "Air", "Electric", "Ice", "Light", "Dark", "Poison", "Psychic", "Land", "Dragonic", "Mythic" };
            string[] keys = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic", "terra", "dragonic", "mythic" };
            Assert.That(Elements.All.Count, Is.EqualTo(13));
            for (int i = 0; i < names.Length; i++)
            {
                Assert.That(Elements.All[i].ToString(), Is.EqualTo(names[i]));
                Assert.That((int)Elements.All[i], Is.EqualTo(i));
                Assert.That(Elements.AssetKey(Elements.All[i]), Is.EqualTo(keys[i]));
                var saved = JsonUtility.FromJson<SavedElement>("{\"element\":" + i + "}");
                Assert.That(saved.element, Is.EqualTo(Elements.All[i]));
                Assert.That(JsonUtility.FromJson<SavedElement>(JsonUtility.ToJson(saved)).element, Is.EqualTo(saved.element));
            }
            Assert.That(Elements.All.Select(Elements.AssetKey).Distinct().Count(), Is.EqualTo(13));
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.AssetKey((MapElement)13));
        }

        [TestCase(MapElement.Land)]
        [TestCase(MapElement.Dragonic)]
        [TestCase(MapElement.Mythic)]
        public void NativeArsenalsRemainEmptyUntilPhaseThree(MapElement element)
        {
            Assert.That(BattleSkills.NativeLearnset(element), Is.Empty, "Phase 3 must replace this boundary receipt when production skills are admitted.");
            Assert.That(BattleSkills.ForElement(element), Is.Empty);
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
