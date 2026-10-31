using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CodexSkillFilterTests
    {
        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SavedFiltersSearchAndResetAcrossMonsterDetails(string path)
        {
            string save=Path.Combine(Path.GetTempPath(),"codex-filter-"+Guid.NewGuid().ToString("N")+".json");
            File.WriteAllText(save,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\",\"aquafin\"]}");
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                var bar=(RectTransform)data.FindProperty("_skillFilterRoot").objectReferenceValue;
                var search=(InputField)data.FindProperty("_skillFilterSearch").objectReferenceValue;
                var empty=(Text)data.FindProperty("_skillFilterEmpty").objectReferenceValue;
                Assert.That(bar,Is.Not.Null);Assert.That(search,Is.Not.Null);Assert.That(empty,Is.Not.Null);
                Assert.That(search.transform.IsChildOf(bar),Is.True);
                foreach(string name in new[]{"_skillFilterClear","_skillFilterElement","_skillFilterKnown","_skillFilterReset"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,name);
                var session=new WorldSession(save);string before=File.ReadAllText(save);
                Assert.That(view.OpenDetail(session,"leafkit","leafkit",null),Is.True);view.SetTab(true);
                Assert.That(bar.gameObject.activeSelf,Is.True);
                var panels=view.GetComponentsInChildren<SkillCardPanel>(true).Where(panel=>panel.name.StartsWith("CodexSkill_",StringComparison.Ordinal)).ToArray();
                Assert.That(panels.Length,Is.EqualTo(BattleSkills.All.Count));
                Assert.That(bar.parent,Is.SameAs(panels[0].transform.parent));
                Assert.That(bar.GetSiblingIndex(),Is.LessThan(panels[0].transform.GetSiblingIndex()),"Keyboard navigation must reach filters before library cards.");
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var changed=typeof(MonsterCodexView).GetMethod("SkillSearchChanged",flags);
                var reset=typeof(MonsterCodexView).GetMethod("ResetSkillFilters",flags);
                var element=typeof(MonsterCodexView).GetMethod("CycleSkillElement",flags);
                var known=typeof(MonsterCodexView).GetMethod("ToggleKnownSkills",flags);
                search.SetTextWithoutNotify("bubble");changed.Invoke(view,new object[]{"bubble"});
                Assert.That(panels.Count(panel=>panel.gameObject.activeSelf),Is.EqualTo(1));
                Assert.That(panels.Single(panel=>panel.gameObject.activeSelf).Skill.DisplayName,Does.Contain("Bubble"));
                search.SetTextWithoutNotify("no such skill");changed.Invoke(view,new object[]{"no such skill"});
                Assert.That(empty.gameObject.activeSelf,Is.True);
                reset.Invoke(view,new object[]{false});
                Assert.That(search.text,Is.Empty);Assert.That(empty.gameObject.activeSelf,Is.False);
                Assert.That(panels.Count(panel=>panel.gameObject.activeSelf),Is.EqualTo(BattleSkills.All.Count));
                element.Invoke(view,null);element.Invoke(view,null);
                Assert.That(panels.Where(panel=>panel.gameObject.activeSelf).All(panel=>panel.Skill.Element==MapElement.Water),Is.True);
                Assert.That(panels.Count(panel=>panel.gameObject.activeSelf),Is.EqualTo(BattleSkills.NativeLearnset(MapElement.Water).Count));
                reset.Invoke(view,new object[]{false});known.Invoke(view,null);
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var knownIds=session.Progress.GetKnownSkillIds(monster);
                Assert.That(panels.Where(panel=>panel.gameObject.activeSelf).All(panel=>knownIds.Contains(panel.Skill.Id)),Is.True);
                Assert.That(panels.Count(panel=>panel.gameObject.activeSelf),Is.EqualTo(knownIds.Count));
                search.SetTextWithoutNotify("no such skill");changed.Invoke(view,new object[]{"no such skill"});
                Assert.That(view.OpenDetail(session,"leafkit","aquafin",null),Is.True);view.SetTab(true);
                Assert.That(search.text,Is.Empty);Assert.That(empty.gameObject.activeSelf,Is.False);
                Assert.That(panels.Count(panel=>panel.gameObject.activeSelf),Is.EqualTo(BattleSkills.All.Count));
                Assert.That(File.ReadAllText(save),Is.EqualTo(before));view.Close();
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);if(File.Exists(save))File.Delete(save);}
        }
    }
}
