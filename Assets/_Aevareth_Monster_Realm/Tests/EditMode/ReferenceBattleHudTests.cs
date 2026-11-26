using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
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
        public void BuffDebuffShieldTextHasDedicatedHudPositionAboveRetreatAndSwitch()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var content=scene.GetRootGameObjects()
                    .SelectMany(go=>go.GetComponentsInChildren<RectTransform>(true))
                    .Single(rect=>rect.name=="Portrait Content");
                var all=content.GetComponentsInChildren<RectTransform>(true);
                var hud=all.Single(rect=>rect.name=="PlayerBattleStatus");
                var retreat=all.Single(rect=>rect.name=="BattleRetreatButton");
                var swap=all.Single(rect=>rect.name=="BattleSwitchButton");
                float actionsTop=Mathf.Max(
                    retreat.anchoredPosition.y+retreat.rect.height*.5f,
                    swap.anchoredPosition.y+swap.rect.height*.5f);
                Assert.That(hud.anchoredPosition.y-hud.rect.height*.5f,
                    Is.GreaterThan(actionsTop),
                    "Status text belongs above the Retreat and Switch icons.");
                Assert.That(hud.anchoredPosition.x,Is.InRange(690f,865f),
                    "The label should be beside the right-hand action controls.");
                Assert.That(hud.GetComponent<Text>().raycastTarget,Is.False);
                Assert.That(hud.GetComponent<Text>().alignment,Is.EqualTo(TextAnchor.MiddleRight));
            }
            finally {EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void SavedFightersUseTheAuthoredNearAndFarDepthScales()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1920f);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1920f);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                var images = content.GetComponentsInChildren<Image>(true);
                var fighters = new[] { images.Single(image => image.name == "Player Back Art"), images.Single(image => image.name == "Enemy Front Art") };
                stage.Configure(map, monster, monster);
                float[] enlarged = fighters.Select(art => VisibleBounds(stage, content, art)).Select(body => Mathf.Max(body.width, body.height)).ToArray();
                var baseline = new SerializedObject(stage);
                baseline.FindProperty("_nearCompanionSize").vector2Value = new Vector2(428.5714f, 420.7792f);
                baseline.FindProperty("_farCompanionSize").vector2Value = new Vector2(291.4286f, 296.1039f);
                baseline.FindProperty("_waterFarCompanionSize").vector2Value = new Vector2(291.4286f, 296.1039f);
                baseline.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map, monster, monster);
                for (int i = 0; i < fighters.Length; i++)
                {
                    Rect body = VisibleBounds(stage, content, fighters[i]);
                    float previous = Mathf.Max(body.width, body.height);
                    // Player first: the near companion is enlarged, the distant opponent reduced, relative to the old framing.
                    float expected = 3f * (i == 0 ? BattleGroundPerspectiveAuthoring.NearDepthScale : BattleGroundPerspectiveAuthoring.FarDepthScale);
                    Assert.That(enlarged[i] / previous, Is.InRange(expected * .85f, expected + .001f), fighters[i].name + " uses its authored depth scale.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("leafkit", "verdant-reach", 1080f, 1920f)]
        [TestCase("leafkit", "verdant-reach", 1080f, 2400f)]
        [TestCase("coilfin", "stormforge-reach", 1080f, 1920f)]
        public void PortraitFightersUseReferenceContactsAndVisibleDepth(string family, string world, float width, float height)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, width, height);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(width, height);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world + ".asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + family + ".asset");
                Assert.That(monster.GetEvolutionStage(100), Is.EqualTo(MonsterGrowth.MaxEvolutionStage));
                stage.Configure(map, monster, monster, 100, 100);
                Canvas.ForceUpdateCanvases();
                Vector2 nearContact = stage.ProjectToParent(stage.PlayerGround, content);
                Vector2 farContact = stage.ProjectToParent(stage.EnemyGround, content);
                Rect health = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform);
                var images = content.GetComponentsInChildren<Image>(true);
                Rect near = VisibleBounds(stage, content, images.Single(image => image.name == "Player Back Art"));
                Rect far = VisibleBounds(stage, content, images.Single(image => image.name == "Enemy Front Art"));
                float depthRatio = Mathf.Max(near.width, near.height) / Mathf.Max(far.width, far.height);
                Assert.That(nearContact.x / content.rect.width, Is.EqualTo(.30f).Within(.015f), "The near ground contact occupies the left foreground.");
                Assert.That(farContact.x / content.rect.width, Is.EqualTo(.79f).Within(.015f), "The far ground contact occupies the right background.");
                Assert.That(farContact.x - nearContact.x, Is.GreaterThan(.47f * content.rect.width),
                    "The opponent retains clear horizontal distance from the player's foreground contact.");
                Assert.That(farContact.y - nearContact.y, Is.GreaterThan(.48f * content.rect.width),
                    "The opponent sits visibly deeper into the arena, not on the same ground plane.");
                Assert.That(nearContact.y - health.yMax, Is.EqualTo(72f * content.rect.width / 1080f).Within(2f),
                    "The near feet remain just above the existing player health panel.");
                Assert.That(depthRatio, Is.InRange(1.35f, 1.6f), "The final form has a visibly stronger near/far depth difference on the two sides.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void EveryCanonicalFormKeepsBothVisibleBodiesAtStableReferenceContactsAndPreservesGrowth()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1920f);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1920f);
                var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
                var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id)))
                    .Where(monster => !monster.IsRemovedFromRoster).OrderBy(monster => monster.Id).ToArray();
                Assert.That(families.Length, Is.EqualTo(Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters().Length));
                var levels = Enumerable.Range(1, MonsterGrowth.MaxLevel).GroupBy(level => MonsterGrowth.EvolutionStageForLevel(level))
                    .Select(group => group.First()).ToArray();
                Assert.That(levels.Length, Is.EqualTo(MonsterGrowth.MaxEvolutionStage));
                var images = content.GetComponentsInChildren<Image>(true);
                Image near = images.Single(image => image.name == "Player Back Art");
                Image far = images.Single(image => image.name == "Enemy Front Art");
                var sizing = MonsterStageSizing.Load();
                foreach (var monster in families)
                {
                    Assert.That(monster.EvolutionFront.Length, Is.EqualTo(5), monster.Id);
                    var preview = Object.Instantiate(monster);
                    try
                    {
                        preview.EvolutionFront = (Sprite[])monster.EvolutionFront.Clone();
                        preview.EvolutionBack = (Sprite[])monster.EvolutionBack.Clone();
                        preview.BattlePresentation = (MonsterBattlePresentation[])monster.BattlePresentation.Clone();
                        var map = maps.Single(candidate => candidate.Element == monster.Element);
                        Vector2 firstNear = Vector2.zero, firstFar = Vector2.zero;
                        float previousNear = 0f, previousFar = 0f;
                        for (int form = 0; form < levels.Length; form++)
                        {
                            Sprite source = monster.EvolutionFront[form];
                            // A disposable visual slot exposes restricted forms without changing their gameplay type or lock.
                            int slot = preview.GetEvolutionStage(levels[form]) - 1;
                            preview.EvolutionFront[slot] = preview.EvolutionBack[slot] = source;
                            preview.BattlePresentation[slot] = monster.BattlePresentation[form];
                            stage.Configure(map, preview, preview, levels[form], levels[form]);
                            string label = monster.Id + "/stage-" + (form + 1);
                            Assert.That(near.sprite, Is.SameAs(source), label);
                            Assert.That(far.sprite, Is.SameAs(source), label);
                            foreach (Image art in new[] { near, far })
                                Assert.That(art.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(source), label);
                            Vector2 nearContact = stage.ProjectToParent(stage.PlayerGround, content);
                            Vector2 farContact = stage.ProjectToParent(stage.EnemyGround, content);
                            if (form == 0) { firstNear = nearContact; firstFar = farContact; }
                            Assert.That(Vector2.Distance(nearContact, firstNear), Is.LessThan(.2f), label + " near contact stays fixed across growth.");
                            Assert.That(Vector2.Distance(farContact, firstFar), Is.LessThan(.2f), label + " far contact stays fixed across growth.");
                            Assert.That(nearContact.x / content.rect.width, Is.EqualTo(.30f).Within(.015f), label);
                            Assert.That(farContact.x / content.rect.width, Is.EqualTo(.79f).Within(.015f), label);
                            float lower = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform).yMax;
                            float upper = Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform).yMin;
                            Rect nearBody = VisibleBounds(stage, content, near), farBody = VisibleBounds(stage, content, far);
                            foreach (Rect body in new[] { nearBody, farBody })
                            {
                                Assert.That(body.xMin, Is.GreaterThanOrEqualTo(0f), label);
                                Assert.That(body.xMax, Is.LessThanOrEqualTo(content.rect.width), label);
                                Assert.That(body.yMin, Is.GreaterThan(lower), label);
                                Assert.That(body.yMax, Is.LessThan(upper), label);
                            }
                            Rect sourceBody = sizing.VisibleBounds(source, new Rect(0f, 0f, 1f, 1f));
                            float aspect = source.rect.width * sourceBody.width / (source.rect.height * sourceBody.height);
                            Assert.That(nearBody.width / nearBody.height, Is.EqualTo(aspect).Within(.01f), label + " preserves source proportions.");
                            Assert.That(farBody.width / farBody.height, Is.EqualTo(aspect).Within(.01f), label + " preserves source proportions.");
                            float nearExtent = Mathf.Max(nearBody.width, nearBody.height), farExtent = Mathf.Max(farBody.width, farBody.height);
                            Assert.That(nearExtent, Is.GreaterThan(previousNear), label + " grows on the near side.");
                            Assert.That(farExtent, Is.GreaterThan(previousFar), label + " grows on the far side.");
                            Assert.That(nearExtent / farExtent, Is.InRange(1.35f, 3.4f), label + " retains visible depth without the foreground swallowing the opponent.");
                            previousNear = nearExtent; previousFar = farExtent;
                        }
                    }
                    finally { Object.DestroyImmediate(preview); }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("leafkit", "verdant-reach", 1920f)]
        [TestCase("coilfin", "stormforge-reach", 2400f)]
        public void CinematicContainmentFitsTheSampledBodiesWithoutMovingTheHud(string family, string world, float height)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, height);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, height);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world + ".asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + family + ".asset");
                var arena = (RectTransform)content.Find("Battle Arena");
                var images = content.GetComponentsInChildren<Image>(true);
                Image near = images.Single(image => image.name == "Player Back Art"), far = images.Single(image => image.name == "Enemy Front Art");
                var ui = new[] { "Player Health Panel", "Enemy Health Panel", "Battle Skill Panel", "BattleItemsButton", "BattleRetreatButton", "BattleSwitchButton" }
                    .Select(name => (RectTransform)content.Find(name)).ToArray();
                stage.Configure(map, monster, monster, 100, 100);
                Rect[] idleUi = ui.Select(rect => Bounds(content, rect)).ToArray();
                foreach (bool enemyCaster in new[] { false, true })
                foreach (float tilt in new[] { -8f, 8f })
                {
                    arena.localRotation = Quaternion.identity;
                    near.rectTransform.localRotation = far.rectTransform.localRotation = Quaternion.identity;
                    stage.Configure(map, monster, monster, 100, 100);
                    Image caster = enemyCaster ? far : near, target = enemyCaster ? near : far;
                    caster.rectTransform.anchoredPosition += stage.DirectStrikeDisplacement(caster, target);
                    caster.rectTransform.localScale = new Vector3(1.06f, .94f, 1f);
                    caster.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
                    target.rectTransform.anchoredPosition += new Vector2(enemyCaster ? -28f : 28f, 10f);
                    target.rectTransform.localScale = new Vector3(1.035f, .955f, 1f);
                    target.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 13f);
                    arena.localScale *= 1.16f;
                    arena.localRotation = Quaternion.Euler(0f, 0f, tilt);
                    arena.anchoredPosition += new Vector2(Mathf.Sign(tilt) * 80f, -160f);
                    float lower = idleUi[0].yMax, upper = idleUi[1].yMin;
                    Assert.That(new[] { near, far }.Select(art => VisibleBounds(stage, content, art)).Any(body =>
                        body.xMin < 0f || body.xMax > content.rect.width || body.yMin <= lower || body.yMax >= upper),
                        Is.True, "This sample must exercise containment rather than an already safe frame.");
                    stage.ConstrainCinematicFrame();
                    foreach (Image art in new[] { near, far })
                    {
                        Rect body = VisibleBounds(stage, content, art);
                        Assert.That(body.xMin, Is.GreaterThanOrEqualTo(-.1f), art.name);
                        Assert.That(body.xMax, Is.LessThanOrEqualTo(content.rect.width + .1f), art.name);
                        Assert.That(body.yMin, Is.GreaterThan(lower), art.name);
                        Assert.That(body.yMax, Is.LessThan(upper), art.name);
                    }
                    for (int i = 0; i < ui.Length; i++)
                        Assert.That(Bounds(content, ui[i]), Is.EqualTo(idleUi[i]), ui[i].name + " stays at its idle layout during camera containment.");
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false)] [TestCase(true)]
        public void ActorOnlyContainmentKeepsTheCameraAndWaitingFighterStationary(bool enemyCaster)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1920f);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1920f);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                stage.Configure(map, monster, monster, 100, 100);
                var arena = (RectTransform)content.Find("Battle Arena");
                Vector2 arenaPosition = arena.anchoredPosition; Vector3 arenaScale = arena.localScale;
                Quaternion arenaRotation = arena.localRotation;
                var images = content.GetComponentsInChildren<Image>(true);
                Image caster = images.Single(image => image.name == (enemyCaster ? "Enemy Front Art" : "Player Back Art"));
                Image waiting = images.Single(image => image.name == (enemyCaster ? "Player Back Art" : "Enemy Front Art"));
                Vector2 waitingPosition = waiting.rectTransform.anchoredPosition;
                Vector3 waitingWorldPosition = waiting.rectTransform.position;
                Rect waitingBody = VisibleBounds(stage, content, waiting);
                Rect lowerHud = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform);
                Rect upperHud = Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform);
                caster.rectTransform.anchoredPosition += Vector2.right * content.rect.width * (enemyCaster ? 1f : -1f);
                Rect overflow = VisibleBounds(stage, content, caster);
                Assert.That(overflow.xMin < 0f || overflow.xMax > content.rect.width, Is.True, "The actor begins outside the portrait.");
                stage.ConstrainCinematicFrame(caster, false);
                Rect body = VisibleBounds(stage, content, caster);
                Assert.That(body.xMin, Is.GreaterThanOrEqualTo(-.1f), caster.name);
                Assert.That(body.xMax, Is.LessThanOrEqualTo(content.rect.width + .1f), caster.name);
                Assert.That(body.yMin, Is.GreaterThan(lowerHud.yMax), caster.name);
                Assert.That(body.yMax, Is.LessThan(upperHud.yMin), caster.name);
                Assert.That(arena.anchoredPosition, Is.EqualTo(arenaPosition));
                Assert.That(arena.localScale, Is.EqualTo(arenaScale));
                Assert.That(arena.localRotation, Is.EqualTo(arenaRotation));
                Assert.That(waiting.rectTransform.anchoredPosition, Is.EqualTo(waitingPosition));
                Assert.That(Vector3.Distance(waiting.rectTransform.position, waitingWorldPosition), Is.LessThan(.001f));
                Assert.That(VisibleBounds(stage, content, waiting), Is.EqualTo(waitingBody));
                Assert.That(Bounds(content, (RectTransform)HealthPanel(content, "Player").transform), Is.EqualTo(lowerHud));
                Assert.That(Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform), Is.EqualTo(upperHud));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(1080f, 1760f)]
        [TestCase(1080f, 1920f)]
        [TestCase(1080f, 2400f)]
        [TestCase(720f, 1280f)]
        public void BattleActionsAndPlayerHealthFormOneOrderedRow(float width, float height)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, width, height);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(width, height);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                stage.Configure(map, map.EncounterPool[0], map.EncounterPool[0]);
                Canvas.ForceUpdateCanvases();
                var names = new[] { "BattleItemsButton", "Player Health Panel", "BattleRetreatButton", "BattleSwitchButton" };
                var row = names.Select(name => Bounds(content, (RectTransform)content.Find(name))).ToArray();
                for (int i = 0; i < row.Length; i++)
                {
                    Assert.That(row[i].center.y, Is.EqualTo(row[0].center.y).Within(.1f), names[i] + " must share the row center.");
                    Assert.That(row[i].xMin, Is.GreaterThanOrEqualTo(0), names[i]);
                    Assert.That(row[i].xMax, Is.LessThanOrEqualTo(width), names[i]);
                    if (i > 0) Assert.That(row[i].xMin, Is.GreaterThan(row[i - 1].xMax), names[i] + " must follow without overlap.");
                }
                var skills = Bounds(content, (RectTransform)content.Find("Battle Skill Panel"));
                foreach (var item in row) Assert.That(item.Overlaps(skills), Is.False, "The action row must clear the skill grid.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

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
        public void FourBattleSkillCardsUseOneElementalFaceWithoutExtraPanels()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var cards = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleSkillCardView>(true)).ToArray();
                Assert.That(cards.Length, Is.EqualTo(4));
                foreach (var card in cards)
                {
                    var button = card.GetComponent<Button>();
                    var face = card.GetComponent<Image>();
                    var panel = card.GetComponent<SkillCardPanel>();
                    Assert.That(button.targetGraphic, Is.SameAs(face), card.name);
                    Assert.That(face.enabled, Is.True, card.name);
                    Assert.That(panel, Is.Not.Null);
                    Assert.That(new SerializedObject(panel).FindProperty("_focus").objectReferenceValue,
                        Is.Null, card.name + " must not have a second focus background.");
                    foreach (var redundant in new[]
                    {
                        "Navy Glass", "Gold Inlay", "Gilded Frame",
                        "Skill Focus", "Skill Parchment Face", "Battle Skill Frame"
                    })
                        Assert.That(card.GetComponentsInChildren<Transform>(true)
                            .Any(child => child.name == redundant), Is.False,
                            card.name + " still has an extra panel: " + redundant);
                    Assert.That(card.transform.Find("Effectiveness Indicator"), Is.Not.Null, card.name);
                    Assert.That(card.transform.Find("Skill Title"), Is.Not.Null, card.name);
                    Assert.That(card.transform.Find("Skill Role"), Is.Not.Null, card.name);
                    Assert.That(card.transform.Find("Skill Uses"), Is.Not.Null, card.name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void ReadyBattleCardsMatchMonsterViewWithEffectivenessAtRight()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects()
                    .SelectMany(go => go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards = screen.GetComponentsInChildren<BattleSkillCardView>(true);
                Assert.That(cards.Length, Is.EqualTo(4));
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                    Root + "Data/Adventure/Maps/verdant-reach.asset");
                screen.PreviewBattle(map, map.EncounterPool[0], map.EncounterPool[0], true,
                    MonsterGrowth.ExperienceForLevel(15));

                foreach (var card in cards)
                {
                    var labels = card.GetComponentsInChildren<Text>(true);
                    var art = card.GetComponentInChildren<SkillArtworkView>(true).transform as RectTransform;
                    var title = labels.Single(t => t.name == "Skill Title");
                    var uses = labels.Single(t => t.name == "Skill Uses");
                    var role = card.GetComponentInChildren<SkillRoleIcon>(true);
                    var badge = card.transform.Find("Effectiveness Indicator").GetComponent<Image>();
                    var stageSkill = card.GetComponent<SkillCardPanel>().Skill;

                    Assert.That(role.gameObject.activeSelf, Is.False, "No battle skill-type icon.");
                    var subtitle = labels.Single(t => t.name == "Skill Role");
                    Assert.That(subtitle.gameObject.activeSelf, Is.True, "Equipped skills show type and element text.");
                    Assert.That(subtitle.text, Is.EqualTo(
                        stageSkill.Type + " · " + Elements.DisplayName(stageSkill.Element)));
                    Assert.That(labels.Single(t => t.name == "Skill Effect").gameObject.activeSelf, Is.False);
                    Assert.That(art.anchorMax.x, Is.LessThan(title.rectTransform.anchorMin.x));
                    Assert.That(title.rectTransform.anchorMax.x, Is.LessThan(uses.rectTransform.anchorMin.x));
                    Assert.That(subtitle.rectTransform.anchorMax.y,
                        Is.LessThan(title.rectTransform.anchorMin.y), "Subtitle must remain below the skill name.");
                    Assert.That(subtitle.rectTransform.anchorMin.x,
                        Is.GreaterThan(art.anchorMax.x), "Subtitle must not overlap the circular icon.");
                    Assert.That(subtitle.GetComponent<Shadow>(), Is.Not.Null);
                    Assert.That(uses.rectTransform.anchorMin.y, Is.GreaterThan(badge.rectTransform.anchorMax.y));
                    Assert.That(uses.text, Does.Match(@"^\d+/\d+$"));
                    Assert.That(title.color, Is.EqualTo(Color.white));
                    Assert.That(uses.color, Is.EqualTo(Color.white));
                    Assert.That(title.GetComponent<Shadow>(), Is.Not.Null);
                    Assert.That(uses.GetComponent<Shadow>(), Is.Not.Null);
                    Assert.That(stageSkill, Is.Not.Null);
                    Assert.That(badge.enabled, Is.EqualTo(stageSkill.DealsDamage),
                        "Only skills that resolve elemental damage should show a matchup badge.");
                    if (stageSkill.DealsDamage) Assert.That(badge.sprite, Is.Not.Null);
                    else Assert.That(badge.sprite, Is.Null);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void OnlyDamagingSkillsShowMatchupIconsAndAllUseTheSkillElement()
        {
            Assert.That(BattleSkillCardView.ShouldShowEffectiveness(null), Is.False);
            foreach (BattleSkill skill in BattleSkills.All)
            {
                Assert.That(BattleSkillCardView.ShouldShowEffectiveness(skill),
                    Is.EqualTo(skill.DealsDamage), skill.Id);
                foreach (MapElement defender in Elements.All)
                {
                    int expected = skill.DealsDamage ?
                        Elements.EffectivenessPercent(skill.Element, defender) : 100;
                    Assert.That(BattleSkillCardView.EffectivenessFor(skill, defender),
                        Is.EqualTo(expected), skill.Id + " vs " + defender);
                }
            }

            // Leafkit is Grass, but can learn the Light attack Radiant Ray:
            // its matchup must be Light vs Water, never Grass vs Water.
            var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                Root + "Data/Adventure/Monsters/leafkit.asset");
            var crossElementSkill = BattleSkills.Find("light-radiant-ray");
            Assert.That(leafkit, Is.Not.Null);
            Assert.That(crossElementSkill, Is.Not.Null);
            Assert.That(leafkit.Element, Is.Not.EqualTo(crossElementSkill.Element));
            Assert.That(BattleSkillCardView.EffectivenessFor(crossElementSkill, MapElement.Water),
                Is.EqualTo(Elements.EffectivenessPercent(MapElement.Light, MapElement.Water)));
        }

        [Test]
        public void BattleBadgeClearsOnBuffAndReturnsWhenNextDamageSkillIsShown()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var card = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleSkillCardView>(true)).First();
                var badge = card.transform.Find("Effectiveness Indicator").GetComponent<Image>();
                var attack = BattleSkills.All.First(skill => skill.DealsDamage);
                var buff = BattleSkills.All.First(skill => skill.Kind == SkillKind.Buff);
                var shield = BattleSkills.All.First(skill => skill.Kind == SkillKind.Shield);

                card.UpdateEffectiveness(attack, MapElement.Water);
                Assert.That(badge.enabled, Is.True);
                Assert.That(badge.sprite, Is.Not.Null);

                foreach (var support in new[] { buff, shield })
                {
                    card.UpdateEffectiveness(support, MapElement.Water);
                    Assert.That(badge.enabled, Is.False, support.Id);
                    Assert.That(badge.sprite, Is.Null, "No stale advantage icon on support skills.");
                }
                card.UpdateEffectiveness(attack, MapElement.Fire);
                Assert.That(badge.enabled, Is.True);
                Assert.That(badge.sprite, Is.Not.Null);
                card.UpdateEffectiveness((BattleSkill)null, MapElement.Fire);
                Assert.That(badge.enabled, Is.False);
                Assert.That(badge.sprite, Is.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void BattleCardsRetainCustomAndDepletedStates()
        {
            var host=new GameObject("Battle skill",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));
            try
            {
                var panel=SkillCardPanel.Attach(host.GetComponent<Button>());
                var skill=BattleSkills.All[0];
                var state=host.GetComponentsInChildren<Text>(true).Single(item=>item.name=="Skill State");
                panel.Show(skill,null,1,"Resolving turn\u2026",false,true);panel.LayoutBattle();
                Assert.That(state.gameObject.activeSelf,Is.True);
                Assert.That(state.text,Does.Contain("Resolving"));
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
                foreach(var prefix in new[]{"Enemy","Player"})
                {
                    var panel=HealthPanel(content,prefix);
                    var icon=PanelField<Image>(panel,"_elementIcon");
                    var name=PanelField<Text>(panel,"_name");
                    var plate=(RectTransform)panel.transform;
                    var bar=(RectTransform)PanelField<Image>(panel,"_fill").transform.parent;
                    var count=PanelField<Text>(panel,"_health").rectTransform;
                    Rect frame=Bounds(content,plate), badge=Bounds(content,icon.rectTransform), label=Bounds(content,name.rectTransform);
                    Rect hp=Bounds(content,bar), number=Bounds(content,count);
                    Assert.That(icon.sprite,Is.Not.Null,prefix+" element sprite remains bound.");
                    Assert.That(icon.raycastTarget,Is.False,prefix);
                    Assert.That(icon.transform.IsChildOf(name.transform),Is.True,prefix+" element stays beside its name.");
                    SharedMonsterHealthPanelTests.AssertIconBesideName(panel);
                    Assert.That(badge.width,Is.EqualTo(badge.height).Within(.1f),prefix+" element is circular.");
                    Assert.That(badge.xMin,Is.GreaterThanOrEqualTo(frame.xMin),prefix+" element stays inside its plate.");
                    Assert.That(badge.xMax,Is.LessThanOrEqualTo(frame.xMax+.1f));
                    Assert.That(badge.yMin,Is.GreaterThanOrEqualTo(frame.yMin-.1f));
                    Assert.That(badge.yMax,Is.LessThanOrEqualTo(frame.yMax+.1f));
                    Assert.That(label.xMax,Is.LessThanOrEqualTo(frame.xMax+.1f));
                    Assert.That(hp.xMin,Is.GreaterThanOrEqualTo(frame.xMin));
                    Assert.That(number.xMax,Is.LessThanOrEqualTo(frame.xMax));
                    Assert.That(number.xMin,Is.GreaterThan(hp.xMax));
                    var countText=count.GetComponent<Text>();
                    foreach(string value in new[]{"72 / 72","9999 / 9999"})
                    {
                        var settings=countText.GetGenerationSettings(new Vector2(0f,count.rect.height));
                        settings.fontSize=countText.resizeTextForBestFit?countText.resizeTextMinSize:countText.fontSize;
                        settings.resizeTextForBestFit=false;
                        settings.horizontalOverflow=HorizontalWrapMode.Overflow;
                        float required=new TextGenerator().GetPreferredWidth(value,settings)/countText.pixelsPerUnit;
                        Assert.That(required,Is.LessThanOrEqualTo(count.rect.width),prefix+" HP count must fit at its minimum readable font size: "+value);
                    }
                    Assert.That(frame.width,Is.LessThan(Bounds(content,(RectTransform)content.Find("Battle Skill Panel")).width*.8f));
                }
                Rect skills=Bounds(content,(RectTransform)content.Find("Battle Skill Panel"));
                Rect playerPlate=Bounds(content,(RectTransform)HealthPanel(content,"Player").transform);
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
                    foreach (string labelName in new[] { "Skill Title", "Skill Role", "Skill Uses", "Skill State" })
                    {
                        var label = cards[i].GetComponentsInChildren<Text>(true).Single(t => t.name == labelName);
                        Assert.That(indicatorBounds.Overlaps(Bounds(content, label.rectTransform)), Is.False, labelName);
                    }
                    var art = (RectTransform)cards[i].GetComponentInChildren<SkillArtworkView>(true).transform;
                    var role = cards[i].GetComponentInChildren<SkillRoleIcon>(true).rectTransform;
                    Assert.That(indicatorBounds.Overlaps(Bounds(content, art)), Is.False, "artwork");
                    Assert.That(role.gameObject.activeSelf, Is.False, "Battle uses effectiveness instead of a skill-type icon.");
                }
                foreach(string action in new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"})
                    AssertInside(content, (RectTransform)content.Find(action));
                foreach (string prefix in new[] { "Enemy", "Player" })
                {
                    var panel=HealthPanel(content,prefix);
                    var track=(RectTransform)PanelField<Image>(panel,"_fill").transform.parent;
                    var count=PanelField<Text>(panel,"_health").rectTransform;
                    Assert.That(Bounds(content,count).center.y, Is.EqualTo(Bounds(content,track).center.y).Within(2f), prefix);
                    Assert.That(Bounds(content, count).xMin, Is.GreaterThan(Bounds(content, track).xMax), prefix);
                }
                AssertInside(content, (RectTransform)HealthPanel(content,"Player").transform);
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
                    "Battle Skill Panel","Player Health Panel","Enemy Health Panel"})
                {
                    Rect bounds=Bounds(canvas,(RectTransform)content.Find(name));
                    Assert.That(bounds.xMin,Is.GreaterThanOrEqualTo(safe.xMin-.1f),name);
                    Assert.That(bounds.xMax,Is.LessThanOrEqualTo(safe.xMax+.1f),name);
                    Assert.That(bounds.yMin,Is.GreaterThanOrEqualTo(safe.yMin-.1f),name);
                    Assert.That(bounds.yMax,Is.LessThanOrEqualTo(safe.yMax+.1f),name);
                }
                var plate=Bounds(content,(RectTransform)HealthPanel(content,"Player").transform);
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
                var paths = new[] { "Art/UI/Generated/Icons/Navigation/header_inventory.png", "Art/UI/Battle/battle_action_retreat_icon.png", "Art/UI/Battle/battle_action_switch_icon.png" };
                var expected = paths.Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(Root + path)).ToArray();
                var hpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Shared/MonsterHealthPanel.prefab");
                Assert.That(hpPrefab, Is.Not.Null);
                var source = hpPrefab.GetComponent("MonsterHealthPanel");
                Assert.That(source, Is.Not.Null);
                var sourcePlaque=hpPrefab.transform.Find("Home HP Plaque")?.GetComponent<Image>();
                Assert.That(sourcePlaque,Is.Not.Null,"The shared Home plaque artwork is authored.");
                var hpSprite = sourcePlaque.sprite;
                var sourceFill = PanelField<Image>(source,"_fill");
                var sourceHealth = PanelField<Text>(source,"_health");
                Assert.That(expected, Has.All.Not.Null);
                AevarethUiSkin.Apply(screen.transform, theme);
                AevarethUiSkin.Apply(screen.transform, theme);
                foreach (string name in new[] { "Enemy Status Panel", "Player Status Panel", "Battle Control Shade",
                    "BattleSoundButton", "BattleMotionButton", "Battle Message Panel" })
                    Assert.That(content.Find(name).gameObject.activeSelf, Is.False, name);
                Assert.That(content.Find("Battle Skill Panel").GetComponent<Image>().enabled, Is.False);
                for (int i = 0; i < actions.Length; i++)
                {
                    var button = content.Find(actions[i]).GetComponent<Button>();
                    Assert.That(button.transform.Find("Action Artwork").GetComponent<Image>().sprite, Is.SameAs(expected[i]), actions[i]);
                    foreach (var label in button.GetComponentsInChildren<Text>(true))
                        Assert.That(label.enabled && label.gameObject.activeSelf, Is.False, actions[i]);
                }
                foreach (string prefix in new[] { "Enemy", "Player" })
                {
                    var panel=HealthPanel((RectTransform)content,prefix);
                    var count=PanelField<Text>(panel,"_health");
                    var fill=PanelField<Image>(panel,"_fill");
                    var plaque=panel.transform.Find("Home HP Plaque")?.GetComponent<Image>();
                    Assert.That(plaque,Is.Not.Null,prefix);
                    Assert.That(plaque.sprite, Is.SameAs(hpSprite), prefix);
                    Assert.That(plaque.color,Is.EqualTo(sourcePlaque.color),prefix);
                    Assert.That(fill.sprite,Is.SameAs(sourceFill.sprite),prefix);
                    Assert.That(fill.color,Is.EqualTo(sourceFill.color),prefix);
                    Assert.That(fill.type,Is.EqualTo(sourceFill.type),prefix);
                    Assert.That(count.color,Is.EqualTo(sourceHealth.color),prefix);
                    Assert.That(count.font,Is.SameAs(sourceHealth.font),prefix);
                    Assert.That(count.fontSize,Is.EqualTo(sourceHealth.fontSize),prefix);
                    Assert.That(count.fontStyle,Is.EqualTo(sourceHealth.fontStyle),prefix);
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
                var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
                Assert.That(families.Length, Is.GreaterThanOrEqualTo(80));
                foreach (var map in maps)
                foreach (var monster in families.Where(monster => monster.Element == map.Element))
                foreach (int level in Enumerable.Range(1, MonsterGrowth.MaxLevel).GroupBy(monster.GetEvolutionStage).Select(group => group.First()))
                {
                    stage.Configure(map, monster, monster, level, level);
                    float lower = Bounds(content,(RectTransform)HealthPanel(content,"Player").transform).yMax;
                    float upper = Bounds(content,(RectTransform)HealthPanel(content,"Enemy").transform).yMin;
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
            foreach (bool enemyCaster in new[] { false, true })
            foreach (float cameraDirection in new[] { -1f, 1f })
            {
                Image caster = enemyCaster ? enemy : player;
                Image target = enemyCaster ? player : enemy;
                float facing = enemyCaster ? -1f : 1f;
                caster.rectTransform.anchoredPosition += stage.DirectStrikeDisplacement(caster, target);
                caster.rectTransform.localScale = new Vector3(1.025f, .975f, 1f);
                caster.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3.5f * facing);
                target.rectTransform.anchoredPosition += new Vector2(28f * facing, 10f);
                target.rectTransform.localScale = new Vector3(1.035f, .955f, 1f);
                target.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -5.2f * facing);
                arena.localScale = arenaScale * 1.06f;
                arena.localRotation = Quaternion.Euler(0f, 0f, .85f * cameraDirection);
                arena.anchoredPosition = arenaPosition + new Vector2(24f * cameraDirection, 24f * cameraDirection);
                stage.ConstrainCinematicFrame();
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
            var sizing = MonsterStageSizing.Load();
            Rect visible = sizing != null ? sizing.VisibleBounds(art.sprite, new Rect(0f, 0f, 1f, 1f)) : new Rect(0f, 0f, 1f, 1f);
            var visual = art.GetComponent<BattleMonsterVisual>();
            RectTransform rect = art.rectTransform;
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (Vector2 point in new[] { visible.min, visible.max,
                new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMin) })
            {
                Vector2 faced = visual != null ? visual.FacingPoint(point) : point;
                Vector2 projected = content.InverseTransformPoint(rect.TransformPoint(Vector2.Scale(faced - rect.pivot, rect.rect.size)));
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

        private static Component HealthPanel(RectTransform content,string prefix)
        {
            var root=content.Find(prefix+" Health Panel");
            Assert.That(root,Is.Not.Null,prefix+" shared health panel");
            var panel=root.GetComponent("MonsterHealthPanel");
            Assert.That(panel,Is.Not.Null,prefix+" shared health panel binding");
            return panel;
        }

        private static T PanelField<T>(Component panel,string field) where T:UnityEngine.Object
        {
            var property=new SerializedObject(panel).FindProperty(field);
            Assert.That(property,Is.Not.Null,field);
            var value=property.objectReferenceValue as T;
            Assert.That(value,Is.Not.Null,field);
            return value;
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
