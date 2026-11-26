using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class HiddenLegendaryPersistenceTests
    {
        [Test]
        public void RetiredRefugeKeepsSavedCheckpointAndClaimsWithoutOfferingAnEncounter()
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var refuge = map.Nodes.Single(node => node.IsRetired);
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-retired-refuge", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            try
            {
                string json = "{\"version\":14,\"currentMapId\":\"verdant-reach\",\"capturedMonsterIds\":[\"kodorei\"]," +
                    "\"storyFlags\":[\"legendary-captured:kodorei\"],\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"" + refuge.Id + "\"}]}";
                File.WriteAllText(path, json);
                var world = new WorldSession(path);
                Assert.That(world.LastError, Is.Empty);
                Assert.That(world.GetCurrentNode(map), Is.SameAs(refuge));
                Assert.That(world.HasNodeEvent(map, refuge), Is.False);
                Assert.That(world.IsNodeVisible(map, refuge), Is.False);
                Assert.That(world.GetWildPreview(map, refuge, 1), Is.Null);
                Assert.That(world.VisitNode(map, refuge.Id, 1), Is.EqualTo(NodeVisitResult.Empty));
                Assert.That(world.Encounter, Is.Null);
                Assert.That(world.Progress.CapturedMonsterIds, Does.Contain("kodorei"));
                Assert.That(world.Progress.HasStoryFlag("legendary-captured:kodorei"), Is.True);
                Assert.That(File.ReadAllText(path), Is.EqualTo(json));
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
