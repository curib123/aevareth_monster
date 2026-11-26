using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldEncounterAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("tideglass-coast", "abysswarden", "tideclaw")]
        [TestCase("emberfall-peaks", "emberwarden", "pyrekit")]
        [TestCase("zephyr-heights", "galewarden", "zephmoth")]
        [TestCase("stormforge-reach", "stormwarden", "voltalet")]
        [TestCase("frostveil-expanse", "glacierwarden", "snowlet")]
        [TestCase("dawnspire-sanctuary", "dawnwarden", "prismwyr")]
        [TestCase("umbral-hollow", "duskwarden", "vesperbat")]
        [TestCase("venomfen-marsh", "thornwarden", "venslug")]
        [TestCase("astral-reverie", "mindwarden", "somni")]
        public void MapAuthoringRestoresOnlyTheBossReference(string worldId, string formerId, string opponentId)
        {
            var map = LoadCopy(worldId);
            try
            {
                var boss = map.Nodes.Single(node => node.Id == "guardian");
                var former = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + formerId + ".asset");
                Assert.That(former.IsRemovedFromRoster, Is.True);
                string target = EditorJsonUtility.ToJson(map);
                boss.TrainerMonster = former;
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.True);
                Assert.That(boss.TrainerMonster.Id, Is.EqualTo(opponentId));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(target));
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.False);
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void MissingBossGateFailsBeforeChangingTheMap()
        {
            var map = LoadCopy("tideglass-coast");
            try
            {
                map.Nodes.Single(node => node.Id == "guardian").RequiredStoryFlag = string.Empty;
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void SuccessorAuthoringLeavesVerdantIntact()
        {
            var map = LoadCopy("verdant-reach");
            try
            {
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
        }

        private static MapDefinition LoadCopy(string id) =>
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset"));
    }
}
