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
            "grass-seed-lance", "water-pressure-needle", "electric-lightning-strike"
        };
        // Lightning Strike has four supplied cues; it reuses its impact clip for blocks.
        private static readonly string[] FiveCueSkills = OriginalEight.Where(id => id != "electric-lightning-strike").ToArray();

        [Test]
        public void CombatCatalogContainsOnlyFullyAuthoredOriginalEight()
        {
            Assert.That(BattleSkills.All.Select(skill=>skill.Id),
                Is.EqualTo(OriginalEight));
            Assert.That(BattleSkills.All.Count,Is.EqualTo(8));
            Assert.That(BattleSkills.All.All(skill=>skill.EnergyCost==0 &&
                skill.MaxUses>0),Is.True);
            foreach(MapElement element in Elements.All)
            {
                Assert.That(BattleSkills.NativeLearnset(element).Count,Is.EqualTo(8));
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
                .Where(id=>id!="ElectricPassiveIndicator")
                .ToArray();
            Assert.That(prefabs,Is.EquivalentTo(OriginalEight));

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
            Assert.That(presentation.Count,Is.EqualTo(8));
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
            // Staging four Lightning Strike WAV cues must not invalidate the eight
            // production audio sets; each original cast retains five unique clips.
            Assert.That(soundFiles.Length,Is.GreaterThanOrEqualTo(7*5+4));
            foreach(string id in FiveCueSkills)
                foreach(string phase in new[]{"charge","release","impact","block","recovery"})
                    Assert.That(soundFiles,Does.Contain(id+"-"+phase+".wav"));
            foreach(string phase in new[]{"charge","release","impact","recovery"})
                Assert.That(soundFiles,Does.Contain("electric-lightning-strike-"+phase+".wav"));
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
                Assert.That(monster.SkillProgression,Has.Length.EqualTo(8),
                    monster.Id+" must not reference retired skills.");
                Assert.That(monster.SkillProgression,Is.EquivalentTo(OriginalEight));
                Assert.That(monster.SkillProgression.Distinct().Count(),Is.EqualTo(8));
                if(monster.Element==MapElement.Water)
                    Assert.That(monster.SkillProgression[0],
                        Is.EqualTo("water-pressure-needle"));
                foreach(string id in monster.SkillProgression)
                    Assert.That(BattleSkills.Find(id),Is.Not.Null,monster.Id);
            }
        }
    }
}
