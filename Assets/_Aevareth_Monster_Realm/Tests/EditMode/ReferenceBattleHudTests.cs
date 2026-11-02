using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class ReferenceBattleHudTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test]
        public void BattleSkillsUseOneElementalCardFaceWithoutAnExtraFrame()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);Assert.That(cards.Length,Is.EqualTo(4));
                foreach(var card in cards)
                {
                    Assert.That(card.transform.Find("Battle Skill Frame"),Is.Null,card.name+" must not stack a second card frame.");
                    var button=card.GetComponent<Button>();var face=card.GetComponent<Image>();
                    var panel=card.GetComponent<SkillCardPanel>();var fields=new SerializedObject(panel);
                    Assert.That(button.targetGraphic,Is.SameAs(face));
                    Assert.That(fields.FindProperty("_referenceFace").objectReferenceValue,Is.SameAs(face));
                    var faces=fields.FindProperty("_elementFaces");
                    foreach(MapElement element in Elements.All)
                    {
                        var expected=faces.GetArrayElementAtIndex((int)element).objectReferenceValue as Sprite;
                        Assert.That(expected,Is.Not.Null,card.name+" / "+element);
                        var skill=BattleSkills.ForElement(element)[0];
                        panel.Show(skill,SkillArtworkView.Resolve(skill),skill.MaxUses,"Ready",false,true,true);
                        Assert.That(face.sprite,Is.SameAs(expected),card.name+" / "+element);
                    }
                    Assert.That(panel.Icon,Is.Not.Null,card.name+" retains its skill artwork.");
                }
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void ReadyBattleCardsShowRoleAtRightWithoutElementOrReadyText()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);
                Assert.That(cards.Length,Is.EqualTo(4));
                foreach(var card in cards)
                {
                    var title=card.GetComponentsInChildren<Text>(true).Single(t=>t.name=="Skill Title").rectTransform;
                    var role=card.GetComponentInChildren<SkillRoleIcon>(true).rectTransform;
                    Assert.That(title.anchorMax.x,Is.LessThan(role.anchorMin.x),"The saved scene owns the battle card layout.");
                    Assert.That((role.anchorMin.y+role.anchorMax.y)*.5f,Is.EqualTo(.5f).Within(.001f));
                }
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                screen.PreviewBattle(map,map.EncounterPool[0],map.EncounterPool[0],true,MonsterGrowth.ExperienceForLevel(15));
                foreach(var card in cards)
                {
                    var labels=card.GetComponentsInChildren<Text>(true);
                    Assert.That(labels.Single(t=>t.name=="Skill State").gameObject.activeSelf,Is.False);
                    Assert.That(labels.Single(t=>t.name=="Skill Role").gameObject.activeSelf,Is.False);
                    var art=card.GetComponentInChildren<SkillArtworkView>(true).transform as RectTransform;
                    Assert.That(art.anchorMax.x,Is.LessThan(.3f));
                    Assert.That(labels.Single(t=>t.name=="Skill Title").rectTransform.anchorMin.x,Is.GreaterThan(art.anchorMax.x));
                    var role=card.GetComponentInChildren<SkillRoleIcon>(true);
                    Assert.That(role.gameObject.activeSelf,Is.True);
                    Assert.That(role.Role,Is.EqualTo(card.GetComponent<SkillCardPanel>().Skill.Role));
                    Assert.That(role.rectTransform.anchorMin.x,Is.GreaterThan(labels.Single(t=>t.name=="Skill Title").rectTransform.anchorMax.x));
                    Assert.That((role.rectTransform.anchorMin.y+role.rectTransform.anchorMax.y)*.5f,Is.EqualTo(.5f).Within(.001f));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void BattleCardsRetainCooldownAndDepletedStates()
        {
            var host=new GameObject("Battle skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(host.GetComponent<Button>());
                var skill=BattleSkills.All[0];
                var state=host.GetComponentsInChildren<Text>(true).Single(item=>item.name=="Skill State");
                panel.Show(skill,null,1,"Cooldown \u00b7 2 turns",false,true);panel.LayoutBattle();
                Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Does.Contain("Cooldown"));
                panel.Show(skill,null,0,"Ready",false,true);panel.LayoutBattle();
                Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Does.Contain("Depleted").And.Contain("Rest"));
                panel.Show(skill,null,1,"Ready",false,true);panel.LayoutBattle();
                Assert.That(state.gameObject.activeSelf,Is.False);
                panel.Show(null,null,0,"Unavailable",true,true);panel.LayoutBattle();
                Assert.That(state.gameObject.activeSelf,Is.False,"Empty slots need no clipped helper text.");
            }
            finally {Object.DestroyImmediate(host);}
        }

        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1320f, 1760f)]
        public void CompactHealthPanelsContainElementIconsAndSeparateHealthDetails(float width, float height)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var stage=screen.GetComponent<BattleStageLayout>();
                PreparePreviewCanvas(stage,width,height);
                var content=(RectTransform)screen.transform.Find("Portrait Content");
                content.sizeDelta=new Vector2(width,height);
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                var enemy=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                screen.PreviewBattle(map,enemy,player,true);
                stage.RefreshItemDrawerLayout();
                screen.GetComponent<GildedBattleView>().Apply();
                Canvas.ForceUpdateCanvases();
                var serialized=new SerializedObject(screen);
                foreach(var pair in new[]{(prefix:"Enemy",field:"_enemyElementIcon"),(prefix:"Player",field:"_playerElementIcon")})
                {
                    var icon=(Image)serialized.FindProperty(pair.field).objectReferenceValue;
                    var name=content.Find(pair.prefix+"Name").GetComponent<Text>();
                    var socket=name.transform.Find(pair.prefix+" Element Socket")?.GetComponent<Image>();
                    var plate=(RectTransform)content.Find("Gilded "+pair.prefix+" Readability");
                    var bar=(RectTransform)content.Find(pair.prefix+" HP Track");
                    var count=(RectTransform)content.Find(pair.prefix+"Hp");
                    Rect frame=Bounds(content,plate), badge=Bounds(content,icon.rectTransform), label=Bounds(content,name.rectTransform);
                    Rect hp=Bounds(content,bar), number=Bounds(content,count);
                    Assert.That(name.alignment,Is.EqualTo(TextAnchor.MiddleLeft),pair.prefix+" name is left aligned.");
                    Assert.That(icon.sprite,Is.Not.Null,pair.prefix+" element sprite remains bound.");
                    Assert.That(socket,Is.Not.Null,pair.prefix+" has an authored circular element socket.");
                    Assert.That(socket.sprite,Is.SameAs(CommerceUiTheme.Load().Circle));
                    Assert.That(socket.raycastTarget,Is.False);
                    Assert.That(socket.transform.GetSiblingIndex(),Is.LessThan(icon.transform.GetSiblingIndex()));
                    Rect socketBounds=Bounds(content,socket.rectTransform);
                    Assert.That(socketBounds.width,Is.EqualTo(socketBounds.height).Within(.1f));
                    Assert.That(socketBounds.center.x,Is.EqualTo(badge.center.x).Within(.1f));
                    Assert.That(socketBounds.center.y,Is.EqualTo(badge.center.y).Within(.1f));
                    Assert.That(badge.xMin,Is.GreaterThanOrEqualTo(frame.xMin),pair.prefix+" element stays inside its plate.");
                    Assert.That(badge.xMax,Is.LessThanOrEqualTo(label.xMin+.1f),pair.prefix+" element sits left of the name.");
                    Assert.That(badge.yMin,Is.GreaterThanOrEqualTo(frame.yMin-.1f));
                    Assert.That(badge.yMax,Is.LessThanOrEqualTo(frame.yMax+.1f));
                    Assert.That(label.xMax,Is.LessThanOrEqualTo(frame.xMax+.1f));
                    Assert.That(hp.xMin,Is.GreaterThanOrEqualTo(frame.xMin));
                    Assert.That(number.xMax,Is.LessThanOrEqualTo(frame.xMax));
                    Assert.That(number.xMin,Is.GreaterThan(hp.xMax));
                    Assert.That(frame.xMax-number.xMax,Is.GreaterThanOrEqualTo(frame.width*35f/550f-.1f),
                        pair.prefix+" HP count must clear the plate's angled right edge.");
                    var countText=count.GetComponent<Text>();
                    Assert.That(countText.resizeTextForBestFit,Is.True);
                    foreach(string value in new[]{"72 / 72","9999 / 9999"})
                    {
                        var settings=countText.GetGenerationSettings(new Vector2(0f,count.rect.height));
                        settings.fontSize=countText.resizeTextMinSize;
                        settings.resizeTextForBestFit=false;
                        settings.horizontalOverflow=HorizontalWrapMode.Overflow;
                        float required=new TextGenerator().GetPreferredWidth(value,settings)/countText.pixelsPerUnit;
                        Assert.That(required,Is.LessThanOrEqualTo(count.rect.width),pair.prefix+" HP count must fit at its minimum readable font size: "+value);
                    }
                    Assert.That(frame.width,Is.LessThan(Bounds(content,(RectTransform)content.Find("Battle Skill Panel")).width*.8f));
                }
                Rect skills=Bounds(content,(RectTransform)content.Find("Battle Skill Panel"));
                Rect playerPlate=Bounds(content,(RectTransform)content.Find("Gilded Player Readability"));
                var actions=new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"}
                    .Select(name=>Bounds(content,(RectTransform)content.Find(name))).ToArray();
                Assert.That(content.Find("BattleCaptureButton"),Is.Null);
                Assert.That(playerPlate.yMin,Is.GreaterThan(skills.yMax),"The health plate must clear the skill cards.");
                foreach(var action in actions)
                {
                    Assert.That(action.Overlaps(playerPlate),Is.False,"Actions must clear the health plate.");
                    Assert.That(action.Overlaps(skills),Is.False,"Actions must clear the skill cards.");
                    Assert.That(action.width,Is.EqualTo(action.height).Within(.1f));
                }
                Assert.That(actions[0].xMax,Is.LessThan(playerPlate.xMin));
                Assert.That(actions[1].xMin,Is.GreaterThan(playerPlate.xMax));
                Assert.That(actions[2].xMin,Is.GreaterThan(actions[1].xMax));
                Assert.That(skills.yMin,Is.LessThan(skills.height*.1f),"The grid uses the reclaimed bottom space.");
                var card0=(RectTransform)content.Find("Battle Skill Panel/BattleMoveButton0");
                var card1=(RectTransform)content.Find("Battle Skill Panel/BattleMoveButton1");
                var card2=(RectTransform)content.Find("Battle Skill Panel/BattleMoveButton2");
                Assert.That(Bounds(content,card1).xMin,Is.GreaterThan(Bounds(content,card0).xMax));
                Assert.That(Bounds(content,card0).yMin,Is.GreaterThan(Bounds(content,card2).yMax));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase(1080f, 1760f)]
        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(1320f, 1760f)]
        public void FourCircularMovesFormTwoRowsAndAllActionsFitTheContent(float width, float height)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage,width,height);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                AssertStageBindings(stage, content);
                content.sizeDelta = new Vector2(width, height);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                stage.Configure(map, map.EncounterPool[0], map.EncounterPool[0]);
                var cards = content.GetComponentsInChildren<BattleSkillCardView>(true).OrderBy(card => card.name).ToArray();
                Assert.That(cards.Length, Is.EqualTo(4));
                float row = ((RectTransform)cards[0].transform).anchoredPosition.y;
                for (int i = 0; i < cards.Length; i++)
                {
                    var rect = (RectTransform)cards[i].transform;
                    Assert.That(rect.anchoredPosition.y, Is.EqualTo(i<2?row:((RectTransform)cards[2].transform).anchoredPosition.y).Within(.01f));
                    if(i>=2)Assert.That(rect.anchoredPosition.y,Is.LessThan(row));
                    Assert.That(rect.sizeDelta.x, Is.EqualTo(((RectTransform)cards[0].transform).sizeDelta.x).Within(.01f));
                    AssertInside(content, rect);
                    Assert.That(cards[i].transform.Find("Skill Rune").GetComponent<Image>().preserveAspect, Is.True);
                    var indicator = cards[i].transform.Find("Effectiveness Indicator") as RectTransform;
                    Assert.That(indicator, Is.Not.Null);
                    AssertInside(content, indicator);
                    Rect indicatorBounds = Bounds(content, indicator);
                    foreach (string labelName in new[] { "Skill Title", "Skill Uses", "Skill State" })
                    {
                        var label = cards[i].GetComponentsInChildren<Text>(true).Single(t => t.name == labelName);
                        Assert.That(indicatorBounds.Overlaps(Bounds(content, label.rectTransform)), Is.False, labelName);
                    }
                    var art = (RectTransform)cards[i].GetComponentInChildren<SkillArtworkView>(true).transform;
                    var role = cards[i].GetComponentInChildren<SkillRoleIcon>(true).rectTransform;
                    Assert.That(indicatorBounds.Overlaps(Bounds(content, art)), Is.False, "artwork");
                    Assert.That(indicatorBounds.Overlaps(Bounds(content, role)), Is.False, "role icon");
                }
                foreach(string action in new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"})
                    AssertInside(content, (RectTransform)content.Find(action));
                foreach (string prefix in new[] { "Enemy", "Player" })
                {
                    var track = (RectTransform)content.Find(prefix + " HP Track");
                    var count = (RectTransform)content.Find(prefix + "Hp");
                    Assert.That(count.anchoredPosition.y, Is.EqualTo(track.anchoredPosition.y).Within(.01f), prefix);
                    Assert.That(Bounds(content, count).xMin, Is.GreaterThan(Bounds(content, track).xMax), prefix);
                }
                AssertInside(content, (RectTransform)content.Find("PlayerName"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(1080f, 2400f, 24f, 102f, 36f, 141f)]
        [TestCase(1080f, 1920f, 30f, 70f, 50f, 110f)]
        public void BattleControlsStayInsideAsymmetricSafeArea(float width,float height,float left,float bottom,float right,float top)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var stage=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage,width,height);
                var canvas=(RectTransform)stage.transform;
                var content=(RectTransform)stage.transform.Find("Portrait Content");
                var safe=new Rect(left,bottom,width-left-right,height-bottom-top);
                PortraitResponsiveLayout.ApplyRoot(content,PortraitResponsiveLayout.Calculate(canvas.rect.size,new Vector2(width,height),safe));
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                stage.Configure(map,map.EncounterPool[0],map.EncounterPool[0]);
                stage.GetComponent<GildedBattleView>().ApplyHealthPlates();
                Canvas.ForceUpdateCanvases();
                foreach(string name in new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton",
                    "Battle Skill Panel","Gilded Player Readability","Gilded Enemy Readability"})
                {
                    Rect bounds=Bounds(canvas,(RectTransform)content.Find(name));
                    Assert.That(bounds.xMin,Is.GreaterThanOrEqualTo(safe.xMin-.1f),name);
                    Assert.That(bounds.xMax,Is.LessThanOrEqualTo(safe.xMax+.1f),name);
                    Assert.That(bounds.yMin,Is.GreaterThanOrEqualTo(safe.yMin-.1f),name);
                    Assert.That(bounds.yMax,Is.LessThanOrEqualTo(safe.yMax+.1f),name);
                }
                var plate=Bounds(content,(RectTransform)content.Find("Gilded Player Readability"));
                var skills=Bounds(content,(RectTransform)content.Find("Battle Skill Panel"));
                foreach(string action in new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"})
                {
                    var bounds=Bounds(content,(RectTransform)content.Find(action));
                    Assert.That(bounds.Overlaps(plate),Is.False,action);
                    Assert.That(bounds.Overlaps(skills),Is.False,action);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SharedSkinCannotRestoreBattleContainersAndRepeatedApplicationIsIdempotent()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var theme = AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "Resources/Aevareth/UI/AevarethUiTheme.asset");
                var content = screen.transform.Find("Portrait Content");
                var actions = new[] { "BattleItemsButton", "BattleRetreatButton", "BattleSwitchButton" };
                var paths = new[] { "Art/UI/Generated/Icons/Navigation/nav_bag.png", "Art/UI/Battle/battle_action_retreat_icon.png", "Art/UI/Battle/battle_action_switch_icon.png" };
                var expected = paths.Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(Root + path)).ToArray();
                var hpPanel = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Battle/battle_monster_hp_panel.png");
                Assert.That(hpPanel, Is.Not.Null);
                Assert.That(expected, Has.All.Not.Null);
                AevarethUiSkin.Apply(screen.transform, theme);
                AevarethUiSkin.Apply(screen.transform, theme);
                foreach (string name in new[] { "Enemy Status Panel", "Player Status Panel", "Battle Control Shade",
                    "BattleSoundButton", "BattleMotionButton", "Battle Message Panel" })
                    Assert.That(content.Find(name).gameObject.activeSelf, Is.False, name);
                Assert.That(content.Find("Battle Skill Panel").GetComponent<Image>().enabled, Is.False);
                foreach (string prefix in new[] { "Enemy", "Player" })
                    Assert.That(content.Find(prefix + " HP Track").GetComponentsInChildren<RectTransform>(true)
                        .Count(rect => rect.name == "HP Interior"), Is.EqualTo(1));
                for (int i = 0; i < actions.Length; i++)
                {
                    var button = content.Find(actions[i]).GetComponent<Button>();
                    Assert.That(button.transform.Find("Action Artwork").GetComponent<Image>().sprite, Is.SameAs(expected[i]), actions[i]);
                    foreach (var label in button.GetComponentsInChildren<Text>(true))
                        Assert.That(label.enabled && label.gameObject.activeSelf, Is.False, actions[i]);
                }
                foreach (string name in new[] { "Gilded Enemy Readability", "Gilded Player Readability" })
                    Assert.That(content.Find(name).GetComponent<Image>().sprite, Is.SameAs(hpPanel), name);
                foreach (string prefix in new[] { "Enemy", "Player" })
                {
                    var count = content.Find(prefix + "Hp").GetComponent<Text>();
                    Assert.That(count.color.r, Is.LessThan(.2f), prefix);
                    Assert.That(count.color.g, Is.LessThan(.25f), prefix);
                    Assert.That(count.color.b, Is.LessThan(.25f), prefix);
                    Assert.That(count.fontSize, Is.GreaterThanOrEqualTo(30), prefix);
                    Assert.That(count.fontStyle, Is.EqualTo(FontStyle.Bold), prefix);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void EveryKnownSkillResolvesItsCanonicalSharedRune()
        {
            var library = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            Assert.That(library, Is.Not.Null);
            foreach (BattleSkill skill in BattleSkills.All)
            {
                Sprite rune = library.Find(skill.Id);
                Assert.That(rune, Is.Not.Null, skill.Id);
                Assert.That(rune.name, Is.EqualTo("rune_" + skill.Id), skill.Id);
                Assert.That(SkillArtworkView.Resolve(skill), Is.SameAs(rune), skill.Id);
            }
        }

        [TestCase(1080f, 1760f, 0f, 0f, 1080f)]
        [TestCase(1080f, 1920f, 0f, 0f, 1080f)]
        [TestCase(1080f, 2400f, 0f, 0f, 1080f)]
        [TestCase(1080f, 2800f, 0f, 0f, 1080f)]
        [TestCase(1320f, 1760f, 0f, 0f, 1320f)]
        [TestCase(1080f, 2240f, 90f, 130f, 1080f)]
        [TestCase(1080f, 1920f, 0f, 0f, 3840f)]
        public void VisibleFightersClearScreenEdgesAndHealthLabelsInEveryRealm(
            float width, float height, float lowerInset, float upperInset, float displayWidth)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage,displayWidth,height+lowerInset+upperInset);
                var canvas = stage.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = new Vector2(displayWidth, height + lowerInset + upperInset);
                stage.GetComponent<PortraitFrame>().ApplyLayout();
                var screen = stage.GetComponent<BattleScreen>();
                screen.PreparePresentation(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset"));
                var background = (Image)new SerializedObject(screen).FindProperty("_background").objectReferenceValue;
                Assert.That(background.rectTransform.rect.width, Is.GreaterThanOrEqualTo(displayWidth - .1f));
                Assert.That(background.rectTransform.rect.height, Is.GreaterThanOrEqualTo(height + lowerInset + upperInset - .1f));
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                AssertStageBindings(stage, content);
                content.sizeDelta = new Vector2(width, height);
                content.localScale = Vector3.one;
                content.anchoredPosition = new Vector2(displayWidth * .5f, lowerInset + height * .5f);
                var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
                Assert.That(maps.Length, Is.EqualTo(10));
                foreach (var map in maps)
                foreach (var monster in map.EncounterPool.Distinct())
                foreach (int level in new[] { 1, 100 })
                {
                    stage.Configure(map, monster, monster, level, level);
                    float lower = Bounds(content, (RectTransform)content.Find("PlayerName")).yMax;
                    float upper = new[] { "EnemyName", "Enemy HP Track", "EnemyHp" }
                        .Min(name => Bounds(content, (RectTransform)content.Find(name)).yMin);
                    foreach (string name in new[] { "Enemy Front Art", "Player Back Art" })
                    {
                        var art = content.GetComponentsInChildren<Image>(true).Single(image => image.name == name);
                        // Include the complete idle-breath envelope rather than only the resting pose.
                        art.rectTransform.localScale = new Vector3(1.003f, 1.008f, 1f);
                        Rect visible = VisibleBounds(stage, content, art);
                        string label = map.Id + "/" + monster.Id + "/" + level + "/" + name;
                        Assert.That(visible.xMin, Is.GreaterThanOrEqualTo(0f), label);
                        Assert.That(visible.xMax, Is.LessThanOrEqualTo(width), label);
                        Assert.That(visible.yMin, Is.GreaterThan(lower), label);
                        Assert.That(visible.yMax, Is.LessThan(upper), label);
                        Assert.That(art.rectTransform.anchoredPosition,
                            Is.EqualTo(name == "Enemy Front Art" ? stage.EnemyGround : stage.PlayerGround), label);
                    }
                    AssertImpactPoses(stage, content, lower, upper);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertImpactPoses(BattleStageLayout stage, RectTransform content, float lower, float upper)
        {
            var arena = (RectTransform)content.Find("Battle Arena");
            Vector2 arenaPosition = arena.anchoredPosition;
            Vector3 arenaScale = arena.localScale;
            var images = content.GetComponentsInChildren<Image>(true);
            Image enemy = images.Single(image => image.name == "Enemy Front Art");
            Image player = images.Single(image => image.name == "Player Back Art");
            enemy.rectTransform.localScale = player.rectTransform.localScale = Vector3.one;
            Vector2 separation = stage.VisualCenter(enemy) - stage.VisualCenter(player);
            float distance = separation.magnitude;
            Vector2 strike = separation.normalized * Mathf.Min(distance * .78f, Mathf.Max(0f, distance - 150f));
            foreach (bool enemyCaster in new[] { false, true })
            foreach (float cameraDirection in new[] { -1f, 1f })
            {
                Image caster = enemyCaster ? enemy : player;
                Image target = enemyCaster ? player : enemy;
                float facing = enemyCaster ? -1f : 1f;
                caster.rectTransform.anchoredPosition += strike * facing;
                caster.rectTransform.localScale = new Vector3(1.025f, .975f, 1f);
                caster.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3.5f * facing);
                target.rectTransform.anchoredPosition += new Vector2(28f * facing, 10f);
                target.rectTransform.localScale = new Vector3(1.035f, .955f, 1f);
                target.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -5.2f * facing);
                arena.localScale = arenaScale * 1.06f;
                arena.localRotation = Quaternion.Euler(0f, 0f, .85f * cameraDirection);
                arena.anchoredPosition = arenaPosition + new Vector2(24f * cameraDirection, 24f * cameraDirection);
                foreach (Image art in new[] { enemy, player })
                {
                    Rect bounds = VisibleBounds(stage, content, art);
                    Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(-.1f), art.name);
                    Assert.That(bounds.xMax, Is.LessThanOrEqualTo(content.rect.width + .1f), art.name);
                    Assert.That(bounds.yMin, Is.GreaterThan(lower), art.name);
                    Assert.That(bounds.yMax, Is.LessThan(upper), art.name);
                }
                arena.anchoredPosition = arenaPosition;
                arena.localScale = arenaScale;
                arena.localRotation = Quaternion.identity;
                enemy.rectTransform.anchoredPosition = stage.EnemyGround;
                player.rectTransform.anchoredPosition = stage.PlayerGround;
                enemy.rectTransform.localScale = player.rectTransform.localScale = Vector3.one;
                enemy.rectTransform.localRotation = player.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private static Rect VisibleBounds(BattleStageLayout stage, RectTransform content, Image art)
        {
            var serialized = new SerializedObject(stage);
            var sprites = serialized.FindProperty("_sprites");
            Rect visible = new Rect(0f, 0f, 1f, 1f);
            for (int i = 0; i < sprites.arraySize; i++)
                if (sprites.GetArrayElementAtIndex(i).objectReferenceValue == art.sprite)
                {
                    visible = serialized.FindProperty("_visibleRects").GetArrayElementAtIndex(i).rectValue;
                    break;
                }
            RectTransform rect = art.rectTransform;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector2 point in new[] { visible.min, visible.max,
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMin) })
            {
                Vector2 projected = content.InverseTransformPoint(rect.TransformPoint(Vector2.Scale(point - rect.pivot, rect.rect.size)));
                min = Vector2.Min(min, projected);
                max = Vector2.Max(max, projected);
            }
            return Rect.MinMaxRect(min.x - content.rect.xMin, min.y - content.rect.yMin,
                max.x - content.rect.xMin, max.y - content.rect.yMin);
        }

        private static void PreparePreviewCanvas(BattleStageLayout stage,float width,float height)
        {
            // Screen-space canvases serialize a driven zero-scale transform. A preview scene
            // never activates that driver; geometry assertions need a non-singular world canvas.
            var canvas=stage.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;
            var rect=(RectTransform)canvas.transform;rect.localScale=Vector3.one;rect.localPosition=Vector3.zero;rect.sizeDelta=new Vector2(width,height);
        }

        private static void AssertStageBindings(BattleStageLayout stage, RectTransform content)
        {
            var serialized = new SerializedObject(stage);
            var background = serialized.FindProperty("_stageBackground").objectReferenceValue as Image;
            Assert.That(background, Is.Not.Null, "Responsive battle layout needs the inner stage painting.");
            Assert.That(background.transform.parent.parent, Is.SameAs(content),
                "The stage painting must resolve to the portrait content that owns the controls.");
            Assert.That(content.rect.width, Is.GreaterThan(0f));
            Assert.That(content.rect.height, Is.GreaterThan(0f));
        }

        private static Rect Bounds(RectTransform content, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 min = content.InverseTransformPoint(corners[0]);
            Vector2 max = content.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x - content.rect.xMin, min.y - content.rect.yMin,
                max.x - content.rect.xMin, max.y - content.rect.yMin);
        }

        private static void AssertInside(RectTransform content, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            foreach (Vector3 corner in corners)
            {
                Vector2 point = content.InverseTransformPoint(corner);
                Assert.That(point.x, Is.InRange(content.rect.xMin - .1f, content.rect.xMax + .1f), rect.name);
                Assert.That(point.y, Is.InRange(content.rect.yMin - .1f, content.rect.yMax + .1f), rect.name);
            }
        }
    }
}
