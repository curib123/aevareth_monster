using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillVisualRemovalTests
    {
        [Test]
        public void EverySkillRetainsItsRulesAndRuneWhileCinematicsAreAuthoredIndividually()
        {
            Assert.That(BattleSkills.All.Count, Is.EqualTo(120));
            foreach (var skill in BattleSkills.All)
            {
                Assert.That(skill.DisplayName, Is.Not.Empty, skill.Id);
                Assert.That(skill.Description, Is.Not.Empty, skill.Id);
                Assert.That(SkillArtworkView.Resolve(skill), Is.Not.Null, skill.Id);
                string root = "Assets/_Aevareth_Monster_Realm";
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(root + "/Prefabs/Skills/" + skill.Id + ".prefab");
                Assert.That(prefab, Is.Not.Null, skill.Id);
                Assert.That(prefab.SkillId, Is.EqualTo(skill.Id));
                if (prefab.AuthoredSequence == null)
                    Assert.That(prefab.GetComponentInChildren<ParticleSystem>(true), Is.Null, skill.Id);
                else
                {
                    Assert.That(prefab.AuthoredSequence.Sprites, Is.Not.Empty, skill.Id);
                    foreach (var track in prefab.AuthoredSequence.Sprites)
                    {
                        Assert.That(track.Image, Is.Not.Null, skill.Id);
                        Assert.That(track.Frames, Is.Not.Empty, skill.Id);
                        foreach (var frame in track.Frames) Assert.That(frame, Is.Not.Null, skill.Id);
                    }
                }
                Assert.That(prefab.GetComponentInChildren<TrailRenderer>(true), Is.Null, skill.Id);
                Assert.That(prefab.GetComponentInChildren<Animator>(true), Is.Null, skill.Id);
                Assert.That(prefab.GetComponentInChildren<BattleSkillGraphic>(true), Is.Null, skill.Id);
                Assert.That(prefab.GetComponentInChildren<SkillVfxLayer>(true), Is.Null, skill.Id);
                Assert.That(File.Exists(root + "/Art/VFX/" + skill.Id + "-impact.png"), Is.False, skill.Id);
                Assert.That(File.Exists(root + "/Animations/Skills/" + skill.Id + "-impact.anim"), Is.False, skill.Id);
                if (SkillStatusPresentation.Supports(skill))
                    Assert.That(prefab.GetComponentInChildren<SkillStatusPresentation>(true), Is.Not.Null, skill.Id);
            }
        }
    }
}
