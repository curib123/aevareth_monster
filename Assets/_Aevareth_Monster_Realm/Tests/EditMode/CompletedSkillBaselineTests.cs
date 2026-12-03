using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompletedSkillBaselineTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void PublishedSkillsRetainTheOriginalActiveIdsAndOmitRetiredSkills()
        {
            Assert.That(BattleSkills.All.Select(skill => skill.Id), Is.Unique);
            foreach (string id in new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-root-aegis",
                "grass-thornbind", "grass-seed-lance", "water-pressure-needle" })
                Assert.That(BattleSkills.Find(id), Is.Not.Null, id);
            Assert.That(BattleSkills.Find("grass-grove-focus"), Is.Null);
            Assert.That(BattleSkills.Find("fire-kindle"),Is.Null);
            Assert.That(BattleSkills.Find("water-bubble-shot"),Is.Null);
            Assert.That(BattleSkills.Find("poison-virulent-bloom"),Is.Null);
            Assert.That(BattleSkills.Find("psychic-psycho-shield"),Is.Null);
        }

        [Test]
        public void NoRetiredSkillAnimationOrFullIconAtlasRemains()
        {
            foreach(string id in new[]{"fire-kindle","water-bubble-shot",
                "poison-virulent-bloom","psychic-psycho-shield"})
            {
                Assert.That(AssetDatabase.LoadAssetAtPath<AnimationClip>(
                    Root+"Animations/Skills/Cinematic/"+id+".anim"),Is.Null,id);
                Assert.That(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(
                    Root+"Animations/Skills/Cinematic/"+id+".playable"),Is.Null,id);
            }
            Assert.That(AssetDatabase.LoadAssetAtPath<Texture2D>(
                Root+"Art/UI/Generated/SkillIconsUHD.png"),Is.Null,
                "The old 15 MB packed icon sheet should not coexist with the eight runes.");
        }

        [Test]
        public void EveryPublishedSkillHasACompletePresentationAndLearnsetBinding()
        {
            Assert.DoesNotThrow(()=>CompletedSkillBaselineAudit.Validate());
        }
    }
}
