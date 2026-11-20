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
            string companion=withCompanion?",\"flampio\"":string.Empty;
            string extraSkills=string.Join(",",Enumerable.Range(0,3).Select(i=>"\""+(additionalSkills!=null && i<additionalSkills.Length?additionalSkills[i]:string.Empty)+"\""));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"activeMonsterId\":\"" + monsterId + "\"," +
                "\"capturedMonsterIds\":[\"" + monsterId + "\""+companion+"],\"equippedMonsterIds\":[\"" + monsterId + "\""+companion+"]," +
                "\"monsterExperience\":[{\"monsterId\":\"" + monsterId + "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(level) + "}]," +
                "\"equippedSkills\":[{\"monsterId\":\"" + monsterId + "\",\"skillIds\":[\"" + skillId + "\","+extraSkills+"]}]," +
                "\"skillUses\":[{\"monsterId\":\""+monsterId+"\",\"skillId\":\""+skillId+"\",\"spent\":"+spent+"}]}");
#if UNITY_EDITOR
            Debug.Log("CINEMATIC_QA: loading map definition");
            var map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Debug.Log("CINEMATIC_QA: loading two companion definitions");
            var aquafin = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + monsterId + ".asset");
            var flampio = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/flampio.asset");
            var app = new GameObject("Cinematic battle fixture AppRoot").AddComponent<AppRoot>();
            var session = app.World;
            Assert.That(session.LastError, Is.Empty, "Fixture save must be valid before loading the battle.");
            Assert.That(session.TryUpdateRecovery("flampio", new[] { aquafin, flampio }), Is.True, session.LastError);
            Debug.Log("CINEMATIC_QA: selecting map");
            session.SelectMap(map);
            var wild = map.Nodes.First(node => node.Trigger == NodeTrigger.Wild && (encounterNodeId==null || node.Id==encounterNodeId));
            CompleteRequirements(map, wild, new System.Collections.Generic.HashSet<string>());
            Debug.Log("CINEMATIC_QA: moving to encounter");
            MoveFixtureToNode(map, wild);
            Assert.That(session.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Debug.Log("CINEMATIC_QA: opening saved production Battle scene directly");
            yield return LoadScene(BattlePath);
#else
            Assert.Ignore("This asset-bound integration fixture runs in the native Editor.");
#endif
            Debug.Log("CINEMATIC_QA: battle ready");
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
