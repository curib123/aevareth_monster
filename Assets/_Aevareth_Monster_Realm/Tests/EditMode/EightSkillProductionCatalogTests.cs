using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class EightSkillProductionCatalogTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] HandAuthored =
        {
            "grass-leaf-dart", "electric-lightning-dash", "grass-root-aegis", "grass-thornbind",
            "grass-seed-lance", "water-pressure-needle", "electric-lightning-strike",
            "air-skyfang-blitz", "dark-moonclaw-rend", "psychic-orbitfall-breaker", "dark-nightraven-volley",
            "poison-venomglass-dart", "poison-venom-rupture", "dark-abyssal-orb"
        };

        [Test]
        public void CombatCatalogContainsHandAuthoredAndPromotedSkillsInOrder()
        {
            Assert.That(BattleSkills.All.Select(skill => skill.Id),
                Is.EqualTo(HandAuthored.Concat(BattleSkillPipeline.Promoted)));
            Assert.That(BattleSkills.All.All(skill => skill.EnergyCost == 0 && skill.MaxUses > 0), Is.True);
            foreach (MapElement element in Elements.All)
            {
                var own = BattleSkills.All.Where(skill => skill.Element == element && !skill.IsDivineSignature).OrderBy(skill => skill.UnlockLevel).ToArray();
                Assert.That(BattleSkills.NativeLearnset(element), Is.EqualTo(own), element.ToString());
                Assert.That(BattleSkills.ForElement(element), Is.EqualTo(own.Where(skill => skill.DealsDamage).Take(4)), element.ToString());
            }
            Assert.That(BattleSkills.Find("unknown-move"), Is.Null);
        }

        [Test]
        public void EveryActiveSkillHasASavedPrefabAndRegisteredRune()
        {
            var prefabs = Directory.GetFiles(Root + "Prefabs/Skills", "*.prefab")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(id => id != "ElectricPassiveIndicator" && id != "MonsterEnergyVfx");
            var candidates = PipelineSkillProduction.LoadSpecs().Where(spec => !BattleSkillPipeline.IsPromoted(spec.productionId) && File.Exists(spec.prefab))
                .Select(spec => spec.productionId);
            Assert.That(prefabs, Is.EquivalentTo(HandAuthored.Concat(BattleSkillPipeline.Promoted).Concat(candidates)));

            var presentation = LoadPresentationCatalog();
            Assert.That(presentation.Count, Is.EqualTo(BattleSkills.All.Count));
            var runes = AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(Root + "Resources/Aevareth/SkillRunes.asset");
            Assert.That(runes, Is.Not.Null);
            foreach (var skill in BattleSkills.All)
            {
                var prefab = presentation.Find(skill.Id);
                Assert.That(prefab, Is.Not.Null, skill.Id);
                Assert.That(AssetDatabase.GetAssetPath(prefab), Is.EqualTo(Root + "Prefabs/Skills/" + skill.Id + ".prefab"));
                Assert.That(prefab.AuthoredSequence, Is.Not.Null, skill.Id);
                var rune = runes.Find(skill.Id);
                Assert.That(rune, Is.Not.Null, skill.Id);
                Assert.That(rune, Is.SameAs(prefab.Artwork), skill.Id);
                // Leafsplit Volley intentionally uses Leaf Dart's rune in both registries.
                string runeId = skill.Id == "grass-leafsplit-volley" ? "grass-leaf-dart" : skill.Id;
                Assert.That(Path.GetFileName(AssetDatabase.GetAssetPath(rune)), Is.EqualTo("rune_" + runeId + ".png"), skill.Id);
            }
        }

        [Test]
        public void EachFinishedSkillKeepsItsOwnFiveCueAudioSet()
        {
            var presentation = LoadPresentationCatalog();
            string[] phases = { "charge", "release", "impact", "block", "recovery" };
            var used = new HashSet<AudioClip>();
            foreach (var skill in BattleSkills.All)
            {
                var prefab = presentation.Find(skill.Id);
                Assert.That(prefab, Is.Not.Null, skill.Id);
                for (int phase = 0; phase < phases.Length; phase++)
                {
                    var cue = phase == 4 ? prefab.RecoveryCue : prefab.Cue(phase);
                    string label = skill.Id + " " + phases[phase];
                    Assert.That(cue, Is.Not.Null, label);
                    string file = Path.GetFileName(AssetDatabase.GetAssetPath(cue));
                    Assert.That(file, Is.EqualTo(skill.Id + "-" + phases[phase] + ".wav")
                        .Or.EqualTo(phases[phase] + ".wav"), label);
                    Assert.That(used.Add(cue), Is.True, label + " must have its own audio asset.");
                }
            }
        }

        [Test]
        public void CurrentMonsterProgressionsUseActiveSkillsAndWaterStartsWithPressureNeedle()
        {
            var files = Directory.GetFiles(Root + "Data/Adventure/Monsters", "*.asset");
            var active = BattleSkills.All.Where(skill => !skill.IsDivineSignature).Select(skill => skill.Id).ToArray();
            foreach (string path in files)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                Assert.That(monster, Is.Not.Null, path);
                if (monster.IsRemovedFromRoster) continue;
                Assert.That(monster.SkillProgression, Is.SubsetOf(active), monster.Id + " must not reference retired skills.");
                Assert.That(monster.SkillProgression, Is.Unique, monster.Id);
                Assert.That(monster.SkillProgression.Length, Is.InRange(4, SkillLearning.MaximumAutomaticSkills), monster.Id);
                if (monster.Element == MapElement.Water)
                    Assert.That(monster.SkillProgression[0], Is.EqualTo("water-pressure-needle"), monster.Id);
                foreach (string id in monster.SkillProgression)
                    Assert.That(SkillLearning.UnlockLevel(monster, BattleSkills.Find(id)), Is.InRange(1, MonsterGrowth.MaxLevel), monster.Id + " " + id);
            }
        }

        private static BattleSkillPresentationCatalog LoadPresentationCatalog()
        {
            var presentation = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(
                Root + "Data/Adventure/Skills/ElementalSkillPresentations.asset");
            Assert.That(presentation, Is.Not.Null);
            return presentation;
        }
    }
}
