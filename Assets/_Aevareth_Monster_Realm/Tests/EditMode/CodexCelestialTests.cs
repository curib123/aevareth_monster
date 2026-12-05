using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CodexCelestialTests
    {
        private SceneSetup[] _previous;
        private MonsterCodexView _view;
        private string _path;
        [SetUp] public void SetUp()
        {
            _previous=EditorSceneManager.GetSceneManagerSetup();
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            _view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
            _path=Path.Combine(Path.GetTempPath(),"codex-celestial-"+Guid.NewGuid().ToString("N")+".json");
        }
        [TearDown] public void TearDown()
        {
            if(File.Exists(_path))File.Delete(_path);
            if(_previous.Any(scene=>scene.isLoaded&&scene.isActive&&!string.IsNullOrEmpty(scene.path)))EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }
        [Test] public void CodexPoolsAuthoredCardsForEightyFamiliesAndReusesThemAfterFiltering()
        {
            var original=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var monsters=Enumerable.Range(0,80).Select(index=>
            {
                var monster=UnityEngine.Object.Instantiate(original);
                monster.Id="family-"+index.ToString("000");monster.DisplayName="Family "+index.ToString("000");
                return monster;
            }).ToArray();
            try
            {
                var data=new SerializedObject(_view);var catalog=data.FindProperty("_catalog");catalog.arraySize=monsters.Length;
                for(int i=0;i<monsters.Length;i++)catalog.GetArrayElementAtIndex(i).objectReferenceValue=monsters[i];
                data.ApplyModifiedPropertiesWithoutUndo();
                File.WriteAllText(_path,"{\"version\":14,\"capturedMonsterIds\":[\"family-079\"]}");
                _view.Open(new WorldSession(_path),"family-000",null);
                Assert.That(_view.ResultCount,Is.EqualTo(80));
                var cards=_view.GetComponentsInChildren<MonsterCodexCard>(true);
                Assert.That(cards.Length,Is.EqualTo(80));
                var last=cards.Single(card=>card.name=="CodexEntry_family-079");
                Assert.That(last.gameObject.activeInHierarchy,Is.True);
                Assert.That(last.Button,Is.Not.Null);
                var scroll=_view.GetComponentsInChildren<ScrollRect>(true).Single(s=>s.name=="Codex Monster Scroll");
                var lastRect=(RectTransform)last.transform;
                Assert.That(scroll.content.rect.height,Is.GreaterThanOrEqualTo(-lastRect.anchoredPosition.y+lastRect.rect.height));
                last.Button.onClick.Invoke();Assert.That(_view.IsDetailOpen,Is.True);
                _view.BackToLibrary();_view.SetFilter("Family 079",-1,CodexDiscovery.All);
                Assert.That(_view.ResultCount,Is.EqualTo(1));
                Assert.That(_view.GetComponentsInChildren<MonsterCodexCard>(true).Length,Is.EqualTo(80),"Filtering must reuse the pooled cards.");
                Assert.That(_view.GetComponentsInChildren<MonsterCodexCard>().Single().name,Is.EqualTo("CodexEntry_family-079"));
                _view.SetFilter(string.Empty,-1,CodexDiscovery.All);
                Assert.That(_view.GetComponentsInChildren<MonsterCodexCard>().Length,Is.EqualTo(80));
            }
            finally { foreach(var monster in monsters)UnityEngine.Object.DestroyImmediate(monster); }
        }
        [Test] public void OwnedDetailsOrderSavedCrossElementSlotsBeforeTheAuthoredProgressionWithoutWriting()
        {
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var progression=SkillLearning.Progression(monster);
            var crossElement=progression.First(skill=>skill.Element!=monster.Element);
            var ordered=new[]{crossElement,progression[0],progression[2],progression[3]};
            string slots=string.Join(",",ordered.Select(skill=>"\""+skill.Id+"\""));
            int level=ordered.Max(skill=>SkillLearning.UnlockLevel(monster,skill));
            File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[\"leafkit\"],\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(level)+"}],\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":["+slots+"]}],\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\""+ordered[0].Id+"\",\"spent\":7}]}");
            string saved=File.ReadAllText(_path);
            _view.Open(new WorldSession(_path),"leafkit",null);Open("leafkit");
            _view.SetTab(true);
            Transform equipped=Find("Codex Equipped Skills"),library=Find("Codex Skill Library");
            Assert.That(equipped,Is.Not.Null,"The four saved slots need their own section before the library.");
            Assert.That(library,Is.Not.Null);
            var panels=equipped.GetComponentsInChildren<MonoBehaviour>().Where(c=>c.GetType().Name=="SkillCardPanel").ToArray();
            Assert.That(panels.Length,Is.EqualTo(4));
            Assert.That(panels.Select(p=>((BattleSkill)p.GetType().GetProperty("Skill").GetValue(p)).Id),Is.EqualTo(ordered.Select(skill=>skill.Id)));
            Assert.That(panels[0].GetComponentsInChildren<Text>().Any(t=>t.text.Replace(" ",string.Empty).Contains((ordered[0].MaxUses-7)+"/"+ordered[0].MaxUses)),Is.True,"Current uses come from the owned companion.");
            Assert.That(panels.All(p=>!p.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill State").gameObject.activeSelf),Is.True,"Equipped cards do not display slot labels.");
            Assert.That(library.GetComponent<ScrollRect>(),Is.Not.Null);
            Assert.That(library.GetComponentsInChildren<SkillCardPanel>().Count(c=>c.name.StartsWith("CodexSkill_",StringComparison.Ordinal)),Is.EqualTo(progression.Count));
            var scroll=library.GetComponent<ScrollRect>();
            Assert.That(equipped.IsChildOf(scroll.content),Is.True,"Equipped slots and all skills share one usable viewport.");
            var first=scroll.content.GetComponentsInChildren<SkillCardPanel>().First(c=>c.name.StartsWith("CodexSkill_",StringComparison.Ordinal));
            var final=scroll.content.GetComponentsInChildren<SkillCardPanel>().Last(c=>c.name.StartsWith("CodexSkill_",StringComparison.Ordinal));
            Assert.That(first.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role").gameObject.activeSelf,Is.True,"Library cards show their element.");
            Assert.That(panels[0].GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Role").gameObject.activeSelf,Is.True,"Equipped cards show their element.");
            Assert.That(((RectTransform)equipped).anchoredPosition.y,Is.GreaterThan(((RectTransform)first.transform).anchoredPosition.y));
            var lastRect=(RectTransform)final.transform;
            Assert.That(scroll.content.rect.height,Is.GreaterThanOrEqualTo(-lastRect.anchoredPosition.y+lastRect.rect.height),"The final skill has a fully scrollable trailing edge.");
            Assert.That(Find("CodexSkillLibraryLabel").GetComponent<Text>().text,Does.Contain(progression.Count.ToString()));
            var progress=new WorldSession(_path).Progress;var stats=progress.GetMonsterStats(monster);
            Assert.That(Find("Stat HP Value").GetComponent<Text>().text,Is.EqualTo(progress.GetMonsterHp(monster)+" / "+stats.MaxHp));
            Assert.That(Find("Stat Offence Value").GetComponent<Text>().text,Is.EqualTo(stats.Offence.ToString()));
            Assert.That(Find("Stat Defence Value").GetComponent<Text>().text,Is.EqualTo(stats.Defence.ToString()));
            Assert.That(Find("Stat Critical Value").GetComponent<Text>().text,Is.EqualTo((stats.CriticalChance*100f).ToString("0.#")+"%"));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }

        [Test] public void DepletedEquippedSkillStillShowsRestHintWithoutSlotLabel()
        {
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var skill=SkillLearning.Progression(monster)[0];
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"],\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\""+skill.Id+"\",\"spent\":"+skill.MaxUses+"}]}");
            _view.Open(new WorldSession(_path),"leafkit",null);Open("leafkit");_view.SetTab(true);
            var card=Find("Codex Equipped Skills").GetComponentsInChildren<SkillCardPanel>(true).First();
            Assert.That(card.Skill.Id,Is.EqualTo(skill.Id));
            Assert.That(card.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Uses").text,Does.Contain("0 / "+skill.MaxUses));
            var state=card.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill State");
            Assert.That(state.gameObject.activeSelf,Is.True);
            Assert.That(state.text,Does.Contain("Depleted").And.Contain("Rest").And.Not.Contain("Slot"));
        }

        [Test] public void SharedMonsterDetailsExposeAuthoredOverviewSkillsAndGrowthTabs()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            _view.OpenDetail(new WorldSession(_path),"leafkit","leafkit",null,_=>{});
            var tabs=Find("Monster View Tabs");
            Assert.That(tabs,Is.Not.Null,"The saved detail hierarchy owns its three tabs.");
            foreach(string name in new[]{"Monster Overview Tab","Monster Skills Tab","Monster Growth Tab"})
                Assert.That(tabs.Find(name)?.GetComponent<Button>(),Is.Not.Null,name);
            Assert.That(Find("Monster Hero Background")?.GetComponent<Image>().sprite,Is.Not.Null);
            Assert.That(Find("Monster HP Fill"),Is.Not.Null);
            Assert.That(Find("Monster Growth Points")?.GetComponent<Text>(),Is.Not.Null);
            foreach(string stat in new[]{"Offence","Defence","Hp","Critical"})
                Assert.That(Find("Monster Allocate "+stat)?.GetComponent<Button>(),Is.Not.Null,stat);
        }

        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SavedMonsterCardsAndFormArtHaveReusableIdleEffects(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var roots=scene.GetRootGameObjects();
                var cards=roots.SelectMany(root=>root.GetComponentsInChildren<MonsterCardPanel>(true))
                    .Where(card=>card.Portrait!=null&&card.GetComponentInParent<MonsterRestCard>(true)==null).ToArray();
                Assert.That(cards,Is.Not.Empty);
                foreach(var card in cards)
                    Assert.That(card.Portrait.GetComponent<MonsterIdleMotion>(),Is.Not.Null,card.name);
                var view=roots.SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var forms=new SerializedObject(view).FindProperty("_monsterFormArt");
                for(int i=0;i<forms.arraySize;i++)
                {
                    var art=forms.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                    if(art!=null)Assert.That(art.GetComponent<MonsterIdleMotion>(),Is.Not.Null,"Form "+i);
                }
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SavedMonsterOverviewGrowthAndScrollControlsAreAuthored(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                var grid=(RectTransform)data.FindProperty("_statsGrid").objectReferenceValue;
                var notes=(RectTransform)data.FindProperty("_monsterFieldNotesPanel").objectReferenceValue;
                var matchup=(Text)data.FindProperty("_monsterElementMatchups").objectReferenceValue;
                Assert.That(grid,Is.Not.Null);
                Assert.That(notes,Is.Not.Null);
                Assert.That(matchup,Is.Not.Null,"Growth owns an authored matchup label.");
                Assert.That(matchup.fontSize,Is.GreaterThanOrEqualTo(30));
                var growth=(RectTransform)data.FindProperty("_monsterGrowth").objectReferenceValue;
                Assert.That(matchup.transform.parent,Is.SameAs(growth));
                foreach(string name in new[]{"Offence","Defence","Hp","Critical"})
                    Assert.That(((RectTransform)growth.Find("Monster Stat "+name)).anchorMin.y,Is.GreaterThanOrEqualTo(matchup.rectTransform.anchorMax.y),name);
                var table=grid.Find("Monster Stats Table");
                Assert.That(table,Is.Not.Null,"The stats need their own authored table.");
                Assert.That(table.GetComponent<Image>()?.sprite,Is.Not.Null);
                for(int i=1;i<=3;i++)
                {
                    var divider=table.Find("Monster Stat Divider "+i)?.GetComponent<Image>();
                    Assert.That(divider,Is.Not.Null,"The four rows need three dividers.");
                    Assert.That(divider.raycastTarget,Is.False);
                }
                var detail=(ScrollRect)data.FindProperty("_detailScroll").objectReferenceValue;
                Assert.That(notes.parent,Is.SameAs(detail.content),"Field Notes use a separate panel in the detail scroll.");
                Assert.That(notes.GetComponent<Image>()?.sprite,Is.Not.Null);
                var plus=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/Stats/stat_plus.png");
                Assert.That(plus,Is.Not.Null);
                var buttons=data.FindProperty("_monsterGrowthButtons");
                Assert.That(buttons.arraySize,Is.EqualTo(4));
                for(int i=0;i<buttons.arraySize;i++)
                {
                    var button=(Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                    Assert.That(button,Is.Not.Null);
                    var hit=button.GetComponent<Image>();
                    Assert.That(hit,Is.Not.Null);
                    Assert.That(hit.color.a,Is.EqualTo(0).Within(.001f),button.name);
                    Assert.That(hit.raycastTarget,Is.True,button.name);
                    var icon=button.transform.Find("Monster Allocate Icon")?.GetComponent<Image>();
                    Assert.That(icon,Is.Not.Null,button.name);
                    Assert.That(icon.sprite,Is.SameAs(plus),button.name);
                    Assert.That(icon.raycastTarget,Is.False,button.name);
                    Assert.That(button.targetGraphic,Is.SameAs(icon),button.name);
                }
                foreach(string field in new[]{"_monsterScroll","_detailScroll"})
                {
                    var scroll=(ScrollRect)data.FindProperty(field).objectReferenceValue;
                    Assert.That(scroll,Is.Not.Null,field);
                    Assert.That(scroll.verticalScrollbar,Is.Not.Null,field);
                    var graphics=scroll.verticalScrollbar.GetComponentsInChildren<Graphic>(true);
                    Assert.That(graphics.Length,Is.GreaterThan(0),field);
                    Assert.That(graphics.All(graphic=>!graphic.enabled&&!graphic.raycastTarget),Is.True,field);
                }
                File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[\"leafkit\"],\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(10)+"}]}");
                Assert.That(view.OpenDetail(new WorldSession(_path),"leafkit","leafkit",null,_=>{}),Is.True);
                var switchTab=typeof(MonsterCodexView).GetMethod("ShowMonsterTab",BindingFlags.Instance|BindingFlags.NonPublic);
                Assert.That(switchTab,Is.Not.Null);
                Assert.That(grid.gameObject.activeSelf,Is.True);
                Assert.That(notes.gameObject.activeSelf,Is.True);
                switchTab.Invoke(view,new object[]{1});
                Assert.That(grid.gameObject.activeSelf,Is.False);
                Assert.That(notes.gameObject.activeSelf,Is.False);
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var progression=SkillLearning.Progression(monster);
                var skill=progression.First(item=>item.PowerPercent>0&&item.Element!=monster.Element);
                int index=Enumerable.Range(0,progression.Count).First(i=>progression[i]==skill);
                typeof(MonsterCodexView).GetMethod("ChooseMonsterSkill",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{index});
                var notice=(Text)data.FindProperty("_monsterSkillNotice").objectReferenceValue;
                Assert.That(notice.text,Does.Contain(ElementMatchupText.ForElement(skill.Element)),"Skill details use the selected move element.");
                switchTab.Invoke(view,new object[]{2});
                Assert.That(grid.gameObject.activeSelf,Is.False);
                Assert.That(notes.gameObject.activeSelf,Is.False);
                Assert.That(matchup.gameObject.activeSelf,Is.True);
                Assert.That(matchup.text,Is.EqualTo(ElementMatchupText.ForElement(MapElement.Grass)));
                for(int i=0;i<buttons.arraySize;i++)
                    Assert.That(((Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue).interactable,Is.True,"Available points keep each growth button usable.");
                switchTab.Invoke(view,new object[]{0});
                Assert.That(grid.gameObject.activeSelf,Is.True);
                Assert.That(notes.gameObject.activeSelf,Is.True);
                Assert.That(matchup.gameObject.activeSelf,Is.False);
                Assert.That(((Text)data.FindProperty("_detailBody").objectReferenceValue).text,Does.Contain(ElementMatchupText.ForElement(MapElement.Grass)));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SavedMonsterViewHasAllAuthoredReferences(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                foreach(string name in new[]{"_monsterPresentation","_monsterHeroBackground","_monsterElementIcon","_unknownHeroBackground","_monsterHeroSlot","_monsterHpBar","_monsterHpFill","_monsterHpValue","_monsterTabs","_monsterGrowth","_monsterGrowthPoints","_monsterSkillNotice","_monsterElementMatchups","_monsterSkillItemCount","_skillLearningConfirmation"})
                    Assert.That(data.FindProperty(name).objectReferenceValue,Is.Not.Null,name);
                foreach(var item in new[]{("_monsterHeroBackgrounds",Elements.All.Count),("_monsterElementIcons",Elements.All.Count),("_monsterTabButtons",3),("_monsterTabIndicators",3),("_monsterTabIcons",3),("_monsterTabLabels",3),("_monsterFormArt",MonsterGrowth.MaxEvolutionStage),("_monsterGrowthValues",4),("_monsterGrowthButtons",4)})
                {
                    var array=data.FindProperty(item.Item1);Assert.That(array.arraySize,Is.EqualTo(item.Item2),item.Item1);
                    for(int i=0;i<array.arraySize;i++)Assert.That(array.GetArrayElementAtIndex(i).objectReferenceValue,Is.Not.Null,item.Item1+"["+i+"]");
                }
                var elementIcons=data.FindProperty("_monsterElementIcons");
                for(int i=0;i<Elements.All.Count;i++)
                {
                    string name=Elements.AssetKey(Elements.All[i]);
                    var expected=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Elements/element_"+name+".png");
                    Assert.That(expected,Is.Not.Null,name);
                    Assert.That(elementIcons.GetArrayElementAtIndex(i).objectReferenceValue,Is.SameAs(expected),name);
                }
                var close=(Button)data.FindProperty("_detailBack").objectReferenceValue;
                Assert.That(close.GetComponentInChildren<GameCloseButtonGraphic>(true),Is.Not.Null,"The detail close uses the shared game control.");
                var flip=(Button)data.FindProperty("_backArt").objectReferenceValue;
                Assert.That(flip.GetComponentsInChildren<Image>(true).Any(image=>image.sprite!=null&&AssetDatabase.GetAssetPath(image.sprite).EndsWith("/nav_monster_flip.png",StringComparison.Ordinal)),Is.True,"The existing view-back control needs its authored icon.");
                Assert.That(flip.GetComponentsInChildren<Text>(true).All(label=>!label.enabled||!label.gameObject.activeSelf),Is.True,"The view-back control is icon-only.");
                var fill=(RectTransform)data.FindProperty("_monsterHpFill").objectReferenceValue;
                var border=fill.parent.Find("Monster HP Border");
                Assert.That(border,Is.Not.Null,"The health gauge frame must be authored.");
                Assert.That(border.GetSiblingIndex(),Is.LessThan(fill.GetSiblingIndex()),"The health fill must render above its frame.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SharedMonsterDetailsConfirmAndSpendOneItemWhileKeepingBothSkillsUnlocked(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/" + path + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data = new SerializedObject(view);
                var confirmation = (SkillLearningConfirmation)data.FindProperty("_skillLearningConfirmation").objectReferenceValue;
                Assert.That(confirmation.gameObject.activeSelf, Is.False);
                var modalData = new SerializedObject(confirmation);
                foreach (string control in new[] { "_confirm", "_cancel" })
                {
                    var button = (Button)modalData.FindProperty(control).objectReferenceValue;
                    Assert.That(button.onClick.GetPersistentTarget(0), Is.SameAs(confirmation));
                    Assert.That(button.navigation.selectOnDown.transform.IsChildOf(confirmation.transform), Is.True);
                }

                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                var progression = SkillLearning.Progression(monster);
                SaveMonsterWithLearningItem(monster, SkillLearning.UnlockLevel(monster, progression[4]));
                var session = new WorldSession(_path);
                var equipped = session.Progress.GetEquippedSkills(monster);
                var skill = progression.First(candidate => session.Progress.GetKnownSkillIds(monster).Contains(candidate.Id) && !equipped.Contains(candidate));
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var choose = typeof(MonsterCodexView).GetMethod("ChooseMonsterSkill", flags);
                var chooseSlot = typeof(MonsterCodexView).GetMethod("EquipMonsterSkill", flags);
                Assert.That(view.OpenDetail(session, monster.Id, monster.Id, null), Is.True);
                typeof(MonsterCodexView).GetMethod("ShowMonsterTab", flags).Invoke(view, new object[] { 1 });

                var count = (Text)data.FindProperty("_monsterSkillItemCount").objectReferenceValue;
                var initialState = SkillPanel(view, skill).GetComponentsInChildren<Text>(true).Single(text => text.name == "Skill State");
                Assert.That(count.text, Does.Contain("Skill Memory Tome \u00d7 1"));
                Assert.That(initialState.text, Does.Contain("Unlocked").And.Contain("Unequipped"));
                string before = File.ReadAllText(_path);
                choose.Invoke(view, new object[] { Array.IndexOf(progression.ToArray(), skill) });
                chooseSlot.Invoke(view, new object[] { 1 });
                var prompt = (Text)modalData.FindProperty("_prompt").objectReferenceValue;
                var cost = (Text)modalData.FindProperty("_cost").objectReferenceValue;
                Assert.That(confirmation.IsOpen, Is.True);
                Assert.That(prompt.text, Does.Contain(equipped[1].DisplayName).And.Contain(skill.DisplayName));
                Assert.That(cost.text, Does.Contain("1 Skill Memory Tome").And.Contain("1 owned"));
                confirmation.Cancel();
                Assert.That(File.ReadAllText(_path), Is.EqualTo(before));

                chooseSlot.Invoke(view, new object[] { 1 });
                confirmation.Confirm();
                var reloaded = new WorldSession(_path).Progress;
                Assert.That(reloaded.GetEquippedSkills(monster).Select(move => move?.Id),
                    Is.EqualTo(equipped.Select((move, index) => index == 1 ? skill.Id : move?.Id)));
                Assert.That(reloaded.GetKnownSkillIds(monster), Does.Contain(equipped[1].Id).And.Contain(skill.Id));
                Assert.That(reloaded.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
                Assert.That(count.text, Does.Contain("Skill Memory Tome \u00d7 0"));
                var savedProgression = reloaded.GetSkillProgression(monster);
                Assert.That(savedProgression.Count, Is.GreaterThan(progression.Count), "Training saves the companion's bonus moves.");
                choose.Invoke(view, new object[] { Array.IndexOf(savedProgression.ToArray(), equipped[1]) });
                chooseSlot.Invoke(view, new object[] { 1 });
                Assert.That(confirmation.IsOpen, Is.False, "Relearning requires another item.");
                var newState = SkillPanel(view, skill).GetComponentsInChildren<Text>(true).Single(text => text.name == "Skill State");
                Assert.That(newState.text, Is.EqualTo("Equipped"));
                view.Close();
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("Home/Home")][TestCase("World Map/World Map")]
        public void SharedMonsterViewUsesAuthoredMatchupsForMonsterAndSkillElements(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            try
            {
                var view=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var data=new SerializedObject(view);
                var label=(Text)data.FindProperty("_monsterElementMatchups").objectReferenceValue;
                var notice=(Text)data.FindProperty("_monsterSkillNotice").objectReferenceValue;
                Assert.That(label,Is.Not.Null);Assert.That(notice,Is.Not.Null);
                File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"mosshellet\"]}");
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/mosshellet.asset");
                Assert.That(view.OpenDetail(new WorldSession(_path),"leafkit","mosshellet",null,_=>{}),Is.True);
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var switchTab=typeof(MonsterCodexView).GetMethod("ShowMonsterTab",flags);
                var choose=typeof(MonsterCodexView).GetMethod("ChooseMonsterSkill",flags);
                switchTab.Invoke(view,new object[]{2});
                Assert.That(label.gameObject.activeSelf,Is.True);
                Assert.That(label.text,Is.EqualTo(ElementMatchupText.ForElement(monster.Element)));
                switchTab.Invoke(view,new object[]{1});
                var progression=SkillLearning.Progression(monster);
                var attack=progression.First(skill=>skill.PowerPercent>0&&skill.Element!=monster.Element);
                choose.Invoke(view,new object[]{Enumerable.Range(0,progression.Count).First(i=>progression[i]==attack)});
                Assert.That(notice.text,Does.Contain(ElementMatchupText.ForElement(attack.Element)));
                var support=progression.First(skill=>skill.Kind==SkillKind.Shield);
                choose.Invoke(view,new object[]{Enumerable.Range(0,progression.Count).First(i=>progression[i]==support)});
                Assert.That(notice.text,Does.Contain(support.DisplayName));
                Assert.That(notice.text,Does.Not.Contain("Attacks strong vs"));
                view.Close();
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test] public void CodexCardsShowElementOnlyForDiscoveredMonsters()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            _view.Open(new WorldSession(_path),"leafkit",null);
            _view.SetFilter(LeafkitName,-1,CodexDiscovery.All);
            var known=_view.GetComponentsInChildren<MonsterCodexCard>().Single(card=>card.name=="CodexEntry_leafkit");
            var knownPanel=known.GetComponentInChildren<MonsterCardPanel>(true);
            var knownIcon=(Image)new SerializedObject(knownPanel).FindProperty("_elementGlyph").objectReferenceValue;
            Assert.That(knownIcon.gameObject.activeSelf,Is.True,"Discovered monsters display their element.");
            Assert.That(knownIcon.sprite,Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Elements/element_land.png")));
            _view.SetFilter(string.Empty,-1,CodexDiscovery.Undiscovered);
            var unknown=_view.GetComponentsInChildren<MonsterCodexCard>().First();
            var unknownPanel=unknown.GetComponentInChildren<MonsterCardPanel>(true);
            var unknownIcon=(Image)new SerializedObject(unknownPanel).FindProperty("_elementGlyph").objectReferenceValue;
            Assert.That(unknownIcon.gameObject.activeSelf,Is.False,"Undiscovered monsters conceal their element.");
        }

        [Test] public void MonsterElementIconTracksDiscoveredSpeciesAndHidesUnknown()
        {
            var data=new SerializedObject(_view);var catalog=data.FindProperty("_catalog");
            var monsters=Enumerable.Range(0,catalog.arraySize).Select(i=>(MonsterDefinition)catalog.GetArrayElementAtIndex(i).objectReferenceValue).Where(m=>m!=null).ToArray();
            var representatives=Elements.All.Select(element=>monsters.First(monster=>monster.Element==element)).ToArray();
            File.WriteAllText(_path,"{\"version\":10,\"seenMonsterIds\":["+string.Join(",",representatives.Select(monster=>"\""+monster.Id+"\""))+"]}");
            var session=new WorldSession(_path);var icon=(Image)data.FindProperty("_monsterElementIcon").objectReferenceValue;
            for(int i=0;i<representatives.Length;i++)
            {
                Assert.That(_view.OpenDetail(session,"leafkit",representatives[i].Id,null),Is.True);
                Assert.That(icon.gameObject.activeSelf,Is.True,representatives[i].Id);
                Assert.That(icon.sprite,Is.SameAs(data.FindProperty("_monsterElementIcons").GetArrayElementAtIndex(i).objectReferenceValue),representatives[i].Id);
                _view.Close();
            }
            File.WriteAllText(_path,"{\"version\":10}");
            Assert.That(_view.OpenDetail(new WorldSession(_path),"leafkit",representatives[1].Id,null),Is.True);
            Assert.That(icon.gameObject.activeSelf,Is.False,"Unknown monsters must not disclose their element.");
            Assert.That(icon.sprite,Is.Null);
            var matchups=(Text)data.FindProperty("_monsterElementMatchups").objectReferenceValue;
            Assert.That(matchups.gameObject.activeSelf,Is.False);
            Assert.That(matchups.text,Is.Empty);
            Assert.That(((Text)data.FindProperty("_detailBody").objectReferenceValue).text,Does.Not.Contain("Attacks strong vs"));
        }

        [Test] public void MonsterTitleKeepsAuthoredTextSettingsWhenDetailsRefresh()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            var title=(Text)new SerializedObject(_view).FindProperty("_detailTitle").objectReferenceValue;
            title.fontSize=47;title.resizeTextForBestFit=false;title.resizeTextMinSize=17;title.resizeTextMaxSize=51;
            _view.OpenDetail(new WorldSession(_path),"leafkit","leafkit",null,_=>{});
            _view.SetTab(true);_view.SetTab(false);
            Assert.That(title.fontSize,Is.EqualTo(47));
            Assert.That(title.resizeTextForBestFit,Is.False);
            Assert.That(title.resizeTextMinSize,Is.EqualTo(17));
            Assert.That(title.resizeTextMaxSize,Is.EqualTo(51));
        }

        [Test] public void SharedMonsterTabsSwitchContentWithoutWriting()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            var session=new WorldSession(_path);string saved=File.ReadAllText(_path);
            _view.OpenDetail(session,"leafkit","leafkit",null,_=>{});
            InvokeLifecycle(_view,"OnEnable");
            var tabs=Find("Monster View Tabs");Assert.That(tabs.gameObject.activeInHierarchy,Is.True);
            var overview=tabs.Find("Monster Overview Tab").GetComponent<Button>();
            var skills=tabs.Find("Monster Skills Tab").GetComponent<Button>();
            var growth=tabs.Find("Monster Growth Tab").GetComponent<Button>();
            var firstPanel=(SkillCardPanel)new SerializedObject(_view).FindProperty("_skillPanels").GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(Find("Codex Stats Grid").gameObject.activeInHierarchy,Is.True);
            skills.onClick.Invoke();Assert.That(firstPanel.gameObject.activeInHierarchy,Is.True);
            Assert.That(Find("Codex Stats Grid").gameObject.activeInHierarchy,Is.False);
            growth.onClick.Invoke();Assert.That(Find("Monster Growth").gameObject.activeInHierarchy,Is.True);
            overview.onClick.Invoke();Assert.That(Find("Codex Stats Grid").gameObject.activeInHierarchy,Is.True);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }

        [Test] public void MonsterTabsShowOnlyTheirOwnPrimaryContent()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            _view.OpenDetail(new WorldSession(_path),"leafkit","leafkit",null,_=>{});InvokeLifecycle(_view,"OnEnable");
            bool Visible(string name)=>Find(name).gameObject.activeInHierarchy;
            var firstPanel=(SkillCardPanel)new SerializedObject(_view).FindProperty("_skillPanels").GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(Visible("CodexForm_1"),Is.True);
            Assert.That(Visible("Codex Stats Grid"),Is.True);
            Assert.That(Visible("CodexDetailBody"),Is.True);
            Assert.That(Visible("Codex Equipped Skills"),Is.False,"Equipped skills belong in the Skills tab.");
            Assert.That(firstPanel.gameObject.activeInHierarchy,Is.False);
            Assert.That(Visible("Monster Growth"),Is.False);

            Find("Monster Skills Tab").GetComponent<Button>().onClick.Invoke();
            Assert.That(Visible("CodexForm_1"),Is.False);
            Assert.That(Visible("Codex Stats Grid"),Is.False);
            Assert.That(Visible("CodexDetailBody"),Is.False);
            Assert.That(Visible("Codex Equipped Skills"),Is.True);
            Assert.That(firstPanel.gameObject.activeInHierarchy,Is.True);
            Assert.That(Visible("Monster Growth"),Is.False);

            Find("Monster Growth Tab").GetComponent<Button>().onClick.Invoke();
            Assert.That(Visible("CodexForm_1"),Is.False);
            Assert.That(Visible("Codex Equipped Skills"),Is.False);
            Assert.That(firstPanel.gameObject.activeInHierarchy,Is.False);
            Assert.That(Visible("Monster Growth"),Is.True);
            foreach(string stat in new[]{"Offence","Defence","Hp","Critical"})
                Assert.That(Visible("Monster Allocate "+stat),Is.True,stat);
            Find("Monster Overview Tab").GetComponent<Button>().onClick.Invoke();
            Assert.That(Visible("CodexForm_1"),Is.True);
            Assert.That(Visible("Monster Growth"),Is.False);
            _view.SelectForm(1);
            Assert.That(Find("CodexFormLabel").GetComponent<Text>().text, Does.Contain("Unlocks"));
            Assert.That(Visible("CodexForm_1"), Is.True);
            Assert.That(Visible("Codex Stats Grid"), Is.True);
        }

        [Test] public void GrowthTabSpendsOnlyAvailablePointsThroughWorldSession()
        {
            File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[\"leafkit\"],\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(10)+"}]}");
            var session=new WorldSession(_path);var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            int points=session.Progress.GetFreeStatPoints(monster);Assert.That(points,Is.GreaterThan(0));
            _view.OpenDetail(session,"leafkit","leafkit",null,_=>{});
            InvokeLifecycle(_view,"OnEnable");
            Find("Monster Growth Tab").GetComponent<Button>().onClick.Invoke();
            var add=Find("Monster Allocate Offence").GetComponent<Button>();Assert.That(add.interactable,Is.True);
            add.onClick.Invoke();
            Assert.That(session.Progress.GetAllocation("leafkit").Offence,Is.EqualTo(1));
            Assert.That(session.Progress.GetFreeStatPoints(monster),Is.EqualTo(points-1));
            Assert.That(new WorldSession(_path).Progress.GetAllocation("leafkit").Offence,Is.EqualTo(1));
        }
        [Test] public void SkillTabEquipsAnUnlockedAuthoredMoveThroughTheExistingSession()
        {
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var move=SkillLearning.Progression(monster)[4];
            SaveMonsterWithLearningItem(monster, SkillLearning.UnlockLevel(monster, move));
            var session=new WorldSession(_path);
            Assert.That(session.Progress.GetKnownSkillIds(monster),Does.Contain(move.Id));
            Assert.That(session.Progress.GetEquippedSkills(monster).Where(skill=>skill!=null).Select(skill=>skill.Id),Does.Not.Contain(move.Id));
            _view.OpenDetail(session,"leafkit","leafkit",null,_=>{});InvokeLifecycle(_view,"OnEnable");
            Find("Monster Skills Tab").GetComponent<Button>().onClick.Invoke();
            SkillPanel(_view,move).GetComponent<Button>().onClick.Invoke();
            Assert.That(session.Progress.GetKnownSkillIds(monster),Does.Contain(move.Id));
            var panels=new SerializedObject(_view).FindProperty("_equippedPanels");
            var first=(SkillCardPanel)panels.GetArrayElementAtIndex(0).objectReferenceValue;
            Assert.That(first.GetComponent<Button>().interactable,Is.True);
            first.GetComponent<Button>().onClick.Invoke();
            var confirmation=_view.GetComponentInChildren<SkillLearningConfirmation>(true);
            Assert.That(confirmation.IsOpen,Is.True);
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem),Is.EqualTo(1));
            confirmation.Confirm();
            Assert.That(session.Progress.GetEquippedSkills(monster)[0].Id,Is.EqualTo(move.Id));
            var reloaded=new WorldSession(_path).Progress;
            Assert.That(reloaded.GetEquippedSkills(monster)[0].Id,Is.EqualTo(move.Id));
            Assert.That(reloaded.GetItemCount(ItemIds.LearnSkillItem),Is.Zero);
        }
        [Test] public void SelectingLockedSkillCancelsThePreviousEquipSelection()
        {
            var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var progression=SkillLearning.Progression(monster);
            var available=progression[4];
            int level=SkillLearning.UnlockLevel(monster,available);
            var locked=progression.First(skill=>SkillLearning.UnlockLevel(monster,skill)>level);
            SaveMonsterWithLearningItem(monster,level);
            var session=new WorldSession(_path);
            _view.OpenDetail(session,"leafkit","leafkit",null,_=>{});InvokeLifecycle(_view,"OnEnable");
            Find("Monster Skills Tab").GetComponent<Button>().onClick.Invoke();
            SkillPanel(_view,available).GetComponent<Button>().onClick.Invoke();
            var panels=new SerializedObject(_view).FindProperty("_equippedPanels");
            var slot=((SkillCardPanel)panels.GetArrayElementAtIndex(0).objectReferenceValue).GetComponent<Button>();
            Assert.That(slot.interactable,Is.True);
            string saved=File.ReadAllText(_path);
            SkillPanel(_view,locked).GetComponent<Button>().onClick.Invoke();
            Assert.That(slot.interactable,Is.False,"A locked skill must clear the previous equip selection.");
            slot.onClick.Invoke();
            Assert.That(_view.GetComponentInChildren<SkillLearningConfirmation>(true).IsOpen,Is.False);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved),"No skill should be equipped after selecting a locked skill.");
        }
        [Test] public void UnownedMonsterTabsNeverSpendOrLearn()
        {
            File.WriteAllText(_path,"{\"version\":10,\"seenMonsterIds\":[\"aquafin\"]}");
            var session=new WorldSession(_path);string saved=File.ReadAllText(_path);
            _view.OpenDetail(session,"leafkit","aquafin",null,_=>{});InvokeLifecycle(_view,"OnEnable");
            Find("Monster Growth Tab").GetComponent<Button>().onClick.Invoke();
            var add=Find("Monster Allocate Offence").GetComponent<Button>();Assert.That(add.interactable,Is.False);add.onClick.Invoke();
            Find("Monster Skills Tab").GetComponent<Button>().onClick.Invoke();
            var aquafin=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/aquafin.asset");
            SkillPanel(_view,SkillLearning.Progression(aquafin)[0]).GetComponent<Button>().onClick.Invoke();
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [Test] public void GrowthSaveFailureDoesNotSpendPoints()
        {
            File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[\"leafkit\"],\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":"+MonsterGrowth.ExperienceForLevel(10)+"}]}");
            var session=new WorldSession(_path);
            _view.OpenDetail(session,"leafkit","leafkit",null,_=>{});InvokeLifecycle(_view,"OnEnable");
            Find("Monster Growth Tab").GetComponent<Button>().onClick.Invoke();
            File.Delete(_path);Directory.CreateDirectory(_path);
            try
            {
                Find("Monster Allocate Offence").GetComponent<Button>().onClick.Invoke();
                Assert.That(session.Progress.GetAllocation("leafkit").Offence,Is.Zero);
                Assert.That(Find("Monster Growth Points").GetComponent<Text>().text,Is.EqualTo(session.LastError));
                Assert.That(session.LastError,Is.Not.Empty);
            }
            finally {Directory.Delete(_path);}
        }
        [Test] public void SharedDetailsKeepPortraitActionsAndInformationInSeparateReadingBands()
        {
            File.WriteAllText(_path,"{\"version\":10,\"capturedMonsterIds\":[\"leafkit\"]}");
            string saved=File.ReadAllText(_path);
            _view.OpenDetail(new WorldSession(_path),"leafkit","leafkit",null,_=>{});
            _view.ApplyLayout();
            var content=Find("Codex Skill Library").GetComponent<ScrollRect>().content;
            float Bottom(string name)
            {
                var rect=(RectTransform)Find(name);var corners=new Vector3[4];rect.GetWorldCorners(corners);
                return content.InverseTransformPoint(corners[0]).y;
            }
            float Top(string name)
            {
                var rect=(RectTransform)Find(name);var corners=new Vector3[4];rect.GetWorldCorners(corners);
                return content.InverseTransformPoint(corners[1]).y;
            }
            var art=Find("CodexMonsterArt").GetComponent<Image>();
            Rect visible=CommerceUiTheme.Load().VisibleBounds(art.sprite);
            Rect artRect=art.rectTransform.rect;
            Vector2 min=content.InverseTransformPoint(art.rectTransform.TransformPoint(new Vector2(artRect.xMin+artRect.width*visible.xMin,artRect.yMin+artRect.height*visible.yMin)));
            Vector2 max=content.InverseTransformPoint(art.rectTransform.TransformPoint(new Vector2(artRect.xMin+artRect.width*visible.xMax,artRect.yMin+artRect.height*visible.yMax)));
            var visibleArt=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            var flip=RectTransformUtility.CalculateRelativeRectTransformBounds(content,(RectTransform)Find("CodexBackArtButton"));
            var flipRect=Rect.MinMaxRect(flip.min.x,flip.min.y,flip.max.x,flip.max.y);
            Assert.That(visibleArt.Overlaps(flipRect),Is.False,"The flip action must not cover visible artwork.");
            Assert.That(Bottom("Codex Stats Grid"),Is.GreaterThan(Top("CodexDetailBody")),"Current stats precede field notes.");
            Assert.That(Find("Monster Growth Tab").GetComponent<Button>().interactable,Is.True,"Growth remains accessible in the shared detail view.");
            Assert.That(Find("CodexDetailBody").GetComponent<Text>().text,Is.Not.Empty);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [Test] public void UnownedDiscoveryHasReferenceStatsAndNoInventedEquippedLoadout()
        {
            File.WriteAllText(_path,"{\"version\":10,\"seenMonsterIds\":[\"aquafin\"]}");
            _view.Open(new WorldSession(_path),"leafkit",null);Open("aquafin");
            Assert.That(Find("CodexDetailStats").GetComponent<Text>().text,Does.Contain("REFERENCE"));
            _view.SetTab(true);
            Transform equipped=Find("Codex Equipped Skills");
            Assert.That(equipped,Is.Not.Null);
            Assert.That(equipped.gameObject.activeInHierarchy,Is.False,"An unowned monster must not show equipped slots on the Skills tab.");
            Assert.That(equipped.GetComponentsInChildren<MonoBehaviour>().Count(c=>c.GetType().Name=="SkillCardPanel"),Is.Zero);
            var aquafin=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/aquafin.asset");
            Assert.That(Find("Codex Skill Library").GetComponentsInChildren<SkillCardPanel>().Count(c=>c.name.StartsWith("CodexSkill_",StringComparison.Ordinal)),Is.EqualTo(SkillLearning.Progression(aquafin).Count));
        }
        [Test] public void UnknownDetailsConcealFormsAndEverySkillPanel()
        {
            _view.Open(new WorldSession(_path),"leafkit",null);Open("aquafin");
            Assert.That(Find("CodexDetailTitle").GetComponent<Text>().text,Is.EqualTo("Unknown creature"));
            Assert.That(Find("Codex Skill Library"),Is.Not.Null);
            Assert.That(_view.GetComponentsInChildren<MonoBehaviour>().Count(c=>c.GetType().Name=="SkillCardPanel"),Is.Zero);
            Assert.That(_view.GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("CodexForm_",StringComparison.Ordinal)),Is.False);
        }
        [Test] public void OpeningFiltersReservesSpaceWithoutResettingTheList()
        {
            _view.Open(new WorldSession(_path),"leafkit",null);
            // EditMode does not run MonoBehaviour enable callbacks. Native PlayMode coverage exercises them normally.
            InvokeLifecycle(_view,"OnEnable");
            var toggle=Find("CodexFilterToggle");
            Assert.That(toggle.gameObject.activeInHierarchy,Is.True);
            var element=Find("CodexElementFilter");var discovery=Find("CodexDiscoveryFilter");
            Assert.That(element.gameObject.activeInHierarchy||discovery.gameObject.activeInHierarchy,Is.False);
            var scroll=Find("Codex Monster Scroll").GetComponent<ScrollRect>();
            float closedTop=((RectTransform)scroll.transform).anchoredPosition.y+((RectTransform)scroll.transform).rect.height*.5f;
            scroll.content.anchoredPosition=new Vector2(0,500);toggle.GetComponent<Button>().onClick.Invoke();
            Assert.That(element.gameObject.activeInHierarchy&&discovery.gameObject.activeInHierarchy,Is.True);
            float openTop=((RectTransform)scroll.transform).anchoredPosition.y+((RectTransform)scroll.transform).rect.height*.5f;
            Assert.That(closedTop-openTop,Is.GreaterThan(0f));
            Assert.That(scroll.content.anchoredPosition.y,Is.EqualTo(500).Within(.1f));
            int familyCount=Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters().Count(family=>family.kind==MonsterKind.Wild&&!family.retired);
            Assert.That(_view.ResultCount,Is.EqualTo(familyCount));
            toggle.GetComponent<Button>().onClick.Invoke();
            Assert.That(element.gameObject.activeInHierarchy||discovery.gameObject.activeInHierarchy,Is.False);
        }
        [Test] public void FilteredDetailReturnsFocusToTheVisiblePooledCard()
        {
            GameObject temporaryEvents=null;
            if(EventSystem.current==null)
            {
                temporaryEvents=new GameObject("Codex Focus Test Events",typeof(EventSystem));
                // EventSystem is not ExecuteAlways: enable its native selection registry explicitly in EditMode.
                if(EventSystem.current==null)InvokeLifecycle(temporaryEvents.GetComponent<EventSystem>(),"OnEnable");
            }
            try
            {
                _view.Open(new WorldSession(_path),"leafkit",null);
                var priorLeafkit=_view.GetComponentsInChildren<MonsterCodexCard>().Single(card=>card.name=="CodexEntry_leafkit");
                _view.SetFilter(LeafkitName,-1,CodexDiscovery.All);
                var visible=_view.GetComponentsInChildren<MonsterCodexCard>().Single();
                Assert.That(_view.GetComponentsInChildren<MonsterCodexCard>(true).Count(card=>card.name=="CodexEntry_leafkit"),Is.EqualTo(1),"Inactive pool slots must release their prior species identity.");
                visible.Button.onClick.Invoke();_view.BackToLibrary();
                Assert.That(EventSystem.current.currentSelectedGameObject,Is.SameAs(visible.Button.gameObject),"A hidden previous pool binding must not replace the visible return target.");
                Assert.That(priorLeafkit.gameObject.activeSelf,Is.False);
                priorLeafkit.Button.onClick.Invoke();
                Assert.That(_view.IsDetailOpen,Is.False,"An unused pool slot must release its previous entry callback.");
            }
            finally
            {
                if(temporaryEvents!=null)
                {
                    InvokeLifecycle(temporaryEvents.GetComponent<EventSystem>(),"OnDisable");
                    UnityEngine.Object.DestroyImmediate(temporaryEvents);
                }
            }
        }
        [Test] public void ArchiveReadingLayoutUpdatesForWidthFullTextAndUsesAndReturnsToDefaultPresentation()
        {
            _view.Open(new WorldSession(_path),"leafkit",null);
            var button=CommerceUi.Button("Archive Measurement Probe",_view.transform,"",CommerceUiTheme.Load(),0,0,1,1,null);
            try
            {
                var panel = SkillCardPanel.Attach(button);
                var skill = BattleSkills.Find("grass-thornspire-barrage");
                Assert.That(skill, Is.Not.Null, "The archive fixture needs the published Thornspire Barrage.");
                panel.Show(skill,null,2,"Learned",false);
                var effect=panel.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Effect");
                effect.text=string.Join(" ",Enumerable.Repeat("A long field note keeps the complete effect description visible.",12));
                float wide=panel.LayoutArchive(980);Assert.That(panel.LayoutArchive(980),Is.EqualTo(wide));
                Assert.That(effect.gameObject.activeSelf, Is.True, "The effect description must contribute to archive layout.");
                float narrow=panel.LayoutArchive(480);Assert.That(narrow,Is.GreaterThan(wide),"Narrower cards grow to retain the same complete description.");
                effect.text+=" "+effect.text;
                Assert.That(panel.LayoutArchive(480),Is.GreaterThan(narrow),"Changed text invalidates an otherwise identical archive layout.");
                Assert.That(effect.rectTransform.rect.height,Is.GreaterThanOrEqualTo(effect.preferredHeight));
                panel.Show(skill,null,1,"Equipped",false);panel.LayoutArchive(480);
                Assert.That(panel.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Uses").text,Is.EqualTo("1 / "+skill.MaxUses+" uses"));
                Assert.That(panel.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Role").text,Does.Not.Contain("ooldown"),"Skills have no cooldown to report.");
                panel.Show(skill,null,1,"Equipped",false);
                Assert.That(effect.fontSize,Is.EqualTo(24),"A subsequent normal Show restores the shared presentation.");
                Assert.That(panel.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Role").fontSize,Is.EqualTo(25));
            }
            finally{UnityEngine.Object.DestroyImmediate(button.gameObject);}
        }
        // Search matches the displayed family name, which is not the asset id.
        private static string LeafkitName=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset").DisplayName;
        private static void InvokeLifecycle(MonoBehaviour target,string method)=>
            target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
        private void SaveMonsterWithLearningItem(MonsterDefinition monster,int level)
        {
            File.WriteAllText(_path,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"capturedMonsterIds\":[\""+monster.Id+"\"],\"monsterExperience\":[{\"monsterId\":\""+monster.Id+"\",\"experience\":"+
                MonsterGrowth.ExperienceForLevel(level)+"}],\"inventory\":[{\"itemId\":\""+ItemIds.LearnSkillItem+"\",\"count\":1}]}");
        }
        private static SkillCardPanel SkillPanel(MonsterCodexView view,BattleSkill skill)
        {
            var panels=new SerializedObject(view).FindProperty("_skillPanels");
            return Enumerable.Range(0,panels.arraySize).Select(i=>(SkillCardPanel)panels.GetArrayElementAtIndex(i).objectReferenceValue)
                .Single(panel=>panel!=null&&panel.Skill==skill);
        }
        private Transform Find(string name)=>_view.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
        private void Open(string id)
        {
            if(!_view.GetComponentsInChildren<MonsterCodexCard>().Any(c=>c.name=="CodexEntry_"+id))_view.SetFilter(id,-1,CodexDiscovery.All);
            _view.GetComponentsInChildren<MonsterCodexCard>().Single(c=>c.name=="CodexEntry_"+id).Button.onClick.Invoke();
        }
    }
}
