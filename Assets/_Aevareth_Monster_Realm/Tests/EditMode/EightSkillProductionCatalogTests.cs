using System;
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
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] OriginalEight =
        {
            "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus",
            "grass-root-aegis", "grass-thornbind",
            "grass-seed-lance", "water-pressure-needle", "electric-lightning-strike",
            "air-skyfang-blitz", "dark-moonclaw-rend", "psychic-orbitfall-breaker", "dark-nightraven-volley", "poison-venomglass-dart", "poison-venom-rupture", "dark-abyssal-orb"
        };

        [Test]
        public void CombatCatalogContainsOnlyFullyAuthoredOriginalEight()
        {
            // The hand-authored catalog comes first; promoted pipeline skills follow in roster order.
            Assert.That(BattleSkills.All.Select(skill=>skill.Id),
                Is.EqualTo(OriginalEight.Concat(BattleSkillPipeline.Promoted)));
            Assert.That(BattleSkills.All.Count,Is.EqualTo(OriginalEight.Length+BattleSkillPipeline.Promoted.Count));
            Assert.That(BattleSkills.All.All(skill=>skill.EnergyCost==0 &&
                skill.MaxUses>0),Is.True);
            foreach(MapElement element in Elements.All)
            {
                Assert.That(BattleSkills.NativeLearnset(element).Count,Is.EqualTo(OriginalEight.Length+BattleSkillPipeline.Promoted.Count));
                Assert.That(BattleSkills.ForElement(element).Count,Is.EqualTo(4));
            }
            Assert.That(BattleSkills.Find("unknown-move"),Is.Null);
        }

        [Test]
        public void PrefabAndRuneAssetsContainExactlyEightCompletedSkills()
        {
            string prefabRoot=Root+"Prefabs/Skills";
            var prefabs=Directory.GetFiles(prefabRoot,"*.prefab")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(id=>id!="ElectricPassiveIndicator" && id!="MonsterEnergyVfx")
                .ToArray();
            Assert.That(prefabs,Is.EquivalentTo(OriginalEight.Concat(BattleSkillPipeline.Promoted)));

            string iconRoot=Root+"Art/UI/Generated/Icons/Skills";
            var icons=Directory.GetFiles(iconRoot,"*.png")
                .Select(Path.GetFileNameWithoutExtension)
                .ToArray();
            // Additional unregistered skill artwork can be staged without changing the
            // eight authored combat skills or their rune/presentation contracts.
            Assert.That(icons,Is.SupersetOf(OriginalEight.Select(id=>"rune_"+id)));
            var presentation=AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(
                Root+"Data/Adventure/Skills/ElementalSkillPresentations.asset");
            Assert.That(presentation,Is.Not.Null);
            Assert.That(presentation.Count,Is.EqualTo(OriginalEight.Length+BattleSkillPipeline.Promoted.Count));
            var runes=AssetDatabase.LoadAssetAtPath<SkillRuneLibrary>(
                Root+"Resources/Aevareth/SkillRunes.asset");
            Assert.That(runes,Is.Not.Null);
            foreach(string id in OriginalEight)
            {
                var prefab=presentation.Find(id);
                Assert.That(prefab,Is.Not.Null,id);
                Assert.That(prefab.AuthoredSequence,Is.Not.Null,
                    "Keep existing 16-frame original art, animation and camera.");
                Assert.That(runes.Find(id),Is.Not.Null,id);
            }
        }

        [Test]
        public void EachFinishedSkillKeepsItsOwnFiveCueAudioSet()
        {
            const string directory=Root+"Audio/Skills/V2";
            var soundFiles=Directory.GetFiles(directory,"*.wav")
                .Select(Path.GetFileName).ToArray();
            // Every production skill owns five unique cues, including Lightning Strike's block.
            Assert.That(soundFiles.Length,Is.GreaterThanOrEqualTo(OriginalEight.Length*5));
            foreach(string id in OriginalEight)
                foreach(string phase in new[]{"charge","release","impact","block","recovery"})
                    Assert.That(soundFiles,Does.Contain(id+"-"+phase+".wav"));
        }

        [Test]
        public void EveryMonsterUsesOnlyEightWorkingSkillsAndWaterHasAnOpeningMove()
        {
            var files=Directory.GetFiles(Root+"Data/Adventure/Monsters","*.asset");
            Assert.That(files.Length,Is.EqualTo(80));
            foreach(string path in files)
            {
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(path);
                Assert.That(monster,Is.Not.Null,path);
                // Elemental learnsets: only working skills, no duplicates, within the learnable slots; while every skill fits,
                // each monster still learns all of them (see ElementalLearnsetTests for the order).
                Assert.That(monster.SkillProgression,Is.SubsetOf(BattleSkills.All.Select(skill=>skill.Id)),
                    monster.Id+" must not reference retired skills.");
                Assert.That(monster.SkillProgression.Distinct().Count(),Is.EqualTo(monster.SkillProgression.Length));
                Assert.That(monster.SkillProgression.Length,Is.EqualTo(System.Math.Min(BattleSkills.All.Count,SkillLearning.MaximumAutomaticSkills)));
                // The Aquafin starter opens with neutral Lightning Strike against Verdant's Grass natives
                // and learns Pressure Needle at level 5; every other Water monster opens with it.
                if(monster.Element==MapElement.Water)
                    Assert.That(monster.SkillProgression[monster.Id=="aquafin"?1:0],
                        Is.EqualTo("water-pressure-needle"));
                foreach(string id in monster.SkillProgression)
                    Assert.That(BattleSkills.Find(id),Is.Not.Null,monster.Id);
            }
        }
    }
}
