using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private IEnumerator OpenAuthoredSkillBattle(string monsterId, string skillId, int level, int spent = 0, bool withCompanion = false,
            string[] additionalSkills = null, string encounterNodeId = null)
        {
#if UNITY_EDITOR
            // Start at a playable, repeatable platformer habitat. The former Verdant story meadow is plain road.
            const string mapId = "terra-crown-badlands";
            string nodeId = encounterNodeId ?? "habitat-shalecrest";
            string companion = withCompanion ? ",\"flampio\"" : string.Empty;
            string extraSkills = string.Join(",", Enumerable.Range(0, 3).Select(i =>
                "\"" + (additionalSkills != null && i < additionalSkills.Length ? additionalSkills[i] : string.Empty) + "\""));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"currentMapId\":\"" + mapId + "\",\"currentNodes\":[{\"mapId\":\"" + mapId + "\",\"nodeId\":\"" + nodeId + "\"}]," +
                "\"completedNodes\":[\"verdant-reach/world-passage\"],\"activeMonsterId\":\"" + monsterId + "\"," +
                "\"capturedMonsterIds\":[\"" + monsterId + "\"" + companion + "],\"equippedMonsterIds\":[\"" + monsterId + "\"" + companion + "]," +
                "\"monsterExperience\":[{\"monsterId\":\"" + monsterId + "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(level) + "}]," +
                "\"equippedSkills\":[{\"monsterId\":\"" + monsterId + "\",\"skillIds\":[\"" + skillId + "\"," + extraSkills + "]}]," +
                "\"skillUses\":[{\"monsterId\":\"" + monsterId + "\",\"skillId\":\"" + skillId + "\",\"spent\":" + spent + "}]}");
            var map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + mapId + ".asset");
            var wild = map.Nodes.Single(n => n.Id == nodeId && n.StandaloneWildEncounter && n.Trigger == NodeTrigger.Wild);
            var app = new GameObject("Cinematic battle fixture AppRoot").AddComponent<AppRoot>();
            var session = app.World;
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(wild));
            Debug.Log("CINEMATIC_QA: entering playable habitat " + wild.Id);
            Assert.That(session.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Debug.Log("CINEMATIC_QA: opening the production Battle scene");
            yield return LoadScene(BattlePath);
            var battle = CurrentBattleScreen().State;
            Assert.That(battle, Is.Not.Null, session.LastError);
            Assert.That(battle.PlayerMonster.Id, Is.EqualTo(monsterId));
            Assert.That(battle.Skills.Any(skill => skill?.Id == skillId), Is.True, "The fixture companion must legally equip " + skillId);
#else
            Assert.Ignore("This asset-bound integration fixture runs in the native Editor.");
            yield break;
#endif
        }

        private static void CaptureSkillFrame(BattleCinematicPlayer player, string directory, string skill, string phase)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Fail("Cinematic camera evidence requires a graphics-enabled batch Editor.");
            directory = Path.GetFullPath(directory);
            if (directory.StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Evidence must stay outside Assets.");
            Directory.CreateDirectory(directory);
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var target = new RenderTexture(540, 960, 24);
            var image = new Texture2D(540, 960, TextureFormat.RGBA32, false);
            var original = camera.targetTexture; var active = RenderTexture.active;
            try
            {
                target.Create();
                CaptureBattleParticles(camera, target, image);
                File.WriteAllBytes(Path.Combine(directory, skill + "-" + phase + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = original; RenderTexture.active = active;
                UnityEngine.Object.Destroy(image); target.Release(); UnityEngine.Object.Destroy(target);
            }
        }
    }
}
