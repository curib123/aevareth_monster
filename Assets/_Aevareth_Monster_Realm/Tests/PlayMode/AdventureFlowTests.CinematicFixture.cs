using System;
using System.Collections;
using System.Collections.Generic;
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
            string[] additionalSkills = null, string encounterNodeId = null, MapDefinition auditArena = null, MonsterDefinition auditOpponent = null,
            int auditOpponentLevel = 0, string encounterWorldId = "terra-crown-badlands", int? battleSeed = null,
            IReadOnlyDictionary<string, int> spentBySkill = null)
        {
#if UNITY_EDITOR
            // Start at a playable, repeatable platformer habitat. The former Verdant story meadow is plain road.
            string mapId = auditArena != null ? auditArena.Id : encounterWorldId;
            string nodeId = auditArena != null ? auditArena.Nodes.First(n => n.Trigger == NodeTrigger.Wild &&
                string.IsNullOrEmpty(n.ScenarioEncounterId)).Id : encounterNodeId ?? "habitat-shalecrest";
            string companion = withCompanion ? ",\"flampio\"" : string.Empty;
            string extraSkills = string.Join(",", Enumerable.Range(0, 3).Select(i =>
                "\"" + (additionalSkills != null && i < additionalSkills.Length ? additionalSkills[i] : string.Empty) + "\""));
            var spentSkills = spentBySkill ?? new Dictionary<string, int> { { skillId, spent } };
            string savedUses = string.Join(",", spentSkills.Select(pair =>
                $"{{\"monsterId\":\"{monsterId}\",\"skillId\":\"{pair.Key}\",\"spent\":{pair.Value}}}"));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"currentMapId\":\"" + mapId + "\",\"currentNodes\":[{\"mapId\":\"" + mapId + "\",\"nodeId\":\"" + nodeId + "\"}]," +
                // Campaign worlds unlock after the previous boss; the legacy access flag opens this habitat's world for the fixture.
                "\"completedNodes\":[\"verdant-reach/world-passage\"],\"storyFlags\":[\"campaign-legacy-access:" + mapId + "\"],\"activeMonsterId\":\"" + monsterId + "\"," +
                "\"capturedMonsterIds\":[\"" + monsterId + "\"" + companion + "],\"equippedMonsterIds\":[\"" + monsterId + "\"" + companion + "]," +
                "\"monsterExperience\":[{\"monsterId\":\"" + monsterId + "\",\"experience\":" + MonsterGrowth.ExperienceForLevel(level) + "}]," +
                "\"equippedSkills\":[{\"monsterId\":\"" + monsterId + "\",\"skillIds\":[\"" + skillId + "\"," + extraSkills + "]}]," +
                "\"skillUses\":[" + savedUses + "]}");
            var map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + mapId + ".asset");
            var wild = map.Nodes.Single(n => n.Id == nodeId && n.Trigger == NodeTrigger.Wild);
            var app = new GameObject("Cinematic battle fixture AppRoot").AddComponent<AppRoot>();
            var session = app.World;
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.GetCurrentNode(map), Is.SameAs(wild));
            if (auditArena == null)
            {
                Assert.That(wild.StandaloneGameplay || wild.StandaloneWildEncounter, Is.True, map.Id + "/" + wild.Id);
                Assert.That(session.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            }
            else
            {
                // Some saved battle arenas have no playable course yet. Seed just the encounter
                // in the scoped session. The production scene creates, saves and resolves the turn.
                var context = (EncounterContext)Activator.CreateInstance(typeof(EncounterContext),
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null,
                    new object[] { map, wild, auditOpponent, auditOpponentLevel > 0 ? auditOpponentLevel : Mathf.Max(level, 65), null, 0, false }, null);
                typeof(WorldSession).GetProperty(nameof(WorldSession.Encounter)).SetValue(session, context);
            }
            if (battleSeed.HasValue)
            {
                const string monsterFolder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
                var participants = new[] { monsterId, app.Profile.StarterId, session.Encounter.Enemy.Id };
                var monsters = (withCompanion ? participants.Append("flampio") : participants)
                    .Distinct().Select(id => UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsterFolder + id + ".asset")).ToArray();
                var accepted = session.CreateBattle(app.Profile.StarterId, monsters, battleSeed.Value);
                Assert.That(accepted.PlayerMonster.Id, Is.EqualTo(monsterId));
                Assert.That(session.HasPendingBattle, Is.True, "The actual controller should reopen the fixed initial battle.");
            }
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
