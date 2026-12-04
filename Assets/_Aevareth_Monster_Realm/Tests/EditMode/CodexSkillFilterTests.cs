using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class CodexSkillFilterTests
    {
        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SavedMonsterDetailsShowInstanceMovesAtTheirAssignedLevels(string path)
        {
            string save = Path.Combine(Path.GetTempPath(), "codex-instance-skills-" + Guid.NewGuid().ToString("N") + ".json");
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path + ".unity");
            try
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var session = new WorldSession(save);
                Assert.That(session.InitializeCompanionSkills(monster.Id, new[] { monster }), Is.True, session.LastError);
                var progression = session.Progress.GetSkillProgression(monster);
                var bonus = progression.First(skill => !monster.SkillProgression.Contains(skill.Id));
                string saved = File.ReadAllText(save);
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                Assert.That(view.OpenDetail(session, monster.Id, monster.Id, null), Is.True);
                view.SetTab(true);

                var cards = view.GetComponentsInChildren<SkillCardPanel>(true)
                    .Where(panel => panel.name.StartsWith("CodexSkill_", StringComparison.Ordinal) && panel.gameObject.activeSelf).ToArray();
                Assert.That(cards.Select(panel => panel.Skill), Is.EqualTo(progression));
                var bonusCard = cards.Single(panel => panel.Skill == bonus);
                int unlockLevel = session.Progress.GetSkillUnlockLevel(monster, bonus);
                Assert.That(bonusCard.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                    .Any(label => label.text.Contains("Level " + unlockLevel)), Is.True);
                Assert.That(File.ReadAllText(save), Is.EqualTo(saved));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                if (File.Exists(save)) File.Delete(save);
            }
        }

        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SavedMonsterDetailsShowFullProgressionWithoutFilterControls(string path)
        {
            string save=Path.Combine(Path.GetTempPath(),"codex-skills-"+Guid.NewGuid().ToString("N")+".json");
            File.WriteAllText(save,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"]}");
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var all=view.GetComponentsInChildren<Transform>(true);
                foreach(string name in new[]{"Monster Skill Filters","Monster Skill Search","Monster Skill Clear","Monster Skill Element","Monster Skill Known","Monster Skill Reset","Monster Skill Filter Empty"})
                    Assert.That(all.Any(item=>item.name==name),Is.False,path+" / "+name);
                var session=new WorldSession(save);string before=File.ReadAllText(save);
                var panels=view.GetComponentsInChildren<SkillCardPanel>(true).Where(panel=>panel.name.StartsWith("CodexSkill_",StringComparison.Ordinal)).ToArray();
                Assert.That(panels.Length, Is.GreaterThanOrEqualTo(BattleSkills.All.Count));
                Assert.That(panels, Is.Unique);
                foreach(string id in new[]{"leafkit","aquafin"})
                {
                    Assert.That(view.OpenDetail(session,"leafkit",id,null),Is.True);view.SetTab(true);
                    var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/"+id+".asset");
                    var expected=SkillLearning.Progression(monster);
                    var visible=panels.Where(panel=>panel.gameObject.activeSelf).ToArray();
                    Assert.That(visible.Select(panel=>panel.Skill.Id),Is.EqualTo(expected.Select(skill=>skill.Id)),id);
                    Assert.That(visible.All(panel=>panel.GetComponent<UnityEngine.UI.Button>()!=null),Is.True,id);
                    Assert.That(panels.Except(visible).All(panel => panel.Skill == null), Is.True, id);
                }
                Assert.That(File.ReadAllText(save),Is.EqualTo(before));view.Close();
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);if(File.Exists(save))File.Delete(save);}
        }
    }
}
