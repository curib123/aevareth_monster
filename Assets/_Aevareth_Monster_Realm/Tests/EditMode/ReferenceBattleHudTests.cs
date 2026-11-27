using System.Collections.Generic;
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
        public void BuffDebuffShieldTextStaysBesideThePlayerHealthPlate()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1760f);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1760f);
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                stage.Configure(map, map.EncounterPool[0], map.EncounterPool[0]);
                var hud = (RectTransform)content.Find("PlayerBattleStatus");
                var label = hud.GetComponent<Text>();
                Rect status = Bounds(content, hud);
                Rect plate = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform);
                AssertInside(content, hud);
                Assert.That(plate.xMin - status.xMax, Is.InRange(0f, plate.width * .1f),
                    "Status text belongs next to the player health plate.");
                Assert.That(status.center.y, Is.InRange(plate.yMin, plate.yMax));
                Assert.That(label.raycastTarget, Is.False);
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.LowerRight));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(540f, 1f / 1.5f)] // The saved framing reserves room for Stage 3.
        [TestCase(100f, .80f)] // A smaller reference body leaves room for the full target.
        public void SavedFightersUseTheAuthoredNearAndFarDepthScales(float referenceExtent, float fittedStageOneScale)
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
                var near = images.Single(image => image.name == "Player Back Art");
                var far = images.Single(image => image.name == "Enemy Front Art");
                var settings = new SerializedObject(stage);
                var stageOneScale = settings.FindProperty("_referenceStageOneScale");
                var stageTwoScale = settings.FindProperty("_referenceStageTwoScale");
                var stageThreeScale = settings.FindProperty("_referenceStageThreeScale");
                var displayScale = settings.FindProperty("_finalFormDisplayScale");
                Assert.That(stage.DirectStrikeFarScale, Is.EqualTo(.64f).Within(.001f));
                var extent = settings.FindProperty("_referenceMonsterExtent");
                Assert.That(extent.floatValue, Is.EqualTo(540f));
                Assert.That(settings.FindProperty("_referenceMonsterMagnification").floatValue, Is.EqualTo(3f));
                const float authoredStageOneScale = .80f;
                Assert.That(stageOneScale.floatValue, Is.EqualTo(authoredStageOneScale));
                Assert.That(stageTwoScale.floatValue, Is.EqualTo(1.3f));
                Assert.That(stageThreeScale.floatValue, Is.EqualTo(1.5f));
                const float authoredDisplayScale = .7f;
                Assert.That(displayScale.floatValue, Is.EqualTo(authoredDisplayScale));

                extent.floatValue = referenceExtent;
                stageOneScale.floatValue = stageTwoScale.floatValue = stageThreeScale.floatValue = 1f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map, monster, monster);
                float baselineNear = BodyExtent(VisibleBounds(stage, content, near));
                float baselineFar = BodyExtent(VisibleBounds(stage, content, far));

                stageOneScale.floatValue = authoredStageOneScale;
                stageTwoScale.floatValue = 1.3f;
                stageThreeScale.floatValue = 1.5f;
                displayScale.floatValue = 1f;
                settings.ApplyModifiedPropertiesWithoutUndo();
                stage.Configure(map, monster, monster, 100, 100, 3, 3);
                Rect fullNear = VisibleBounds(stage, content, near), fullFar = VisibleBounds(stage, content, far);
                displayScale.floatValue = authoredDisplayScale;
                settings.ApplyModifiedPropertiesWithoutUndo();
                CheckPair(1, 2);
                CheckPair(3, 1);
                CheckPair(2, 3);
                CheckPair(1, 1);
                Rect nearBody = VisibleBounds(stage, content, near), farBody = VisibleBounds(stage, content, far);
                float nearExtent = BodyExtent(nearBody), farExtent = BodyExtent(farBody);
                Assert.That(farExtent / nearExtent, Is.EqualTo(stage.DirectStrikeFarScale).Within(.01f));
                Assert.That(nearBody.Overlaps(farBody), Is.False);
                float lower = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform).yMax;
                float upper = Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform).yMin;
                foreach (Rect body in new[] { nearBody, farBody })
                {
                    Assert.That(body.xMin, Is.GreaterThanOrEqualTo(0f));
                    Assert.That(body.xMax, Is.LessThanOrEqualTo(content.rect.width));
                    Assert.That(body.yMin, Is.GreaterThan(lower));
                    Assert.That(body.yMax, Is.LessThan(upper));
                }
                Debug.Log($"BATTLE_STAGE_ONE_SIZE: reference extent {referenceExtent:F0}, near {nearExtent:F1}, far {farExtent:F1} at 1080x1920.");
                Assert.That(near.GetComponent<BattleMonsterVisual>().Renderer.sortingOrder,
                    Is.GreaterThan(far.GetComponent<BattleMonsterVisual>().Renderer.sortingOrder));

                void CheckPair(int playerStage, int enemyStage)
                {
                    stage.Configure(map, monster, monster, 100, 100, enemyStage, playerStage);
                    CheckSize(near, playerStage, baselineNear);
                    CheckSize(far, enemyStage, baselineFar);
                }

                void CheckSize(Image art, int form, float baseline)
                {
                    Rect painted = VisibleBounds(stage, content, art);
                    if (form == 3)
                    {
                        Rect full = art == near ? fullNear : fullFar;
                        Assert.That(painted.width, Is.EqualTo(full.width * authoredDisplayScale).Within(.02f));
                        Assert.That(painted.height, Is.EqualTo(full.height * authoredDisplayScale).Within(.02f));
                        Assert.That(painted.yMin, Is.EqualTo(full.yMin).Within(.02f));
                    }
                    else
                        Assert.That(BodyExtent(painted) / baseline,
                            Is.EqualTo(fittedStageOneScale * (form == 2 ? 1.3f : 1f)).Within(.001f));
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
                float deckTop = content.rect.height * .25f;
                float fieldHeight = content.rect.height - deckTop;
                Rect health = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform);
                var images = content.GetComponentsInChildren<Image>(true);
                Rect near = VisibleBounds(stage, content, images.Single(image => image.name == "Player Back Art"));
                Rect far = VisibleBounds(stage, content, images.Single(image => image.name == "Enemy Front Art"));
                float depthRatio = BodyExtent(near) / BodyExtent(far);
                Assert.That(nearContact.x, Is.LessThan(farContact.x), "The foreground stands to the left of the opponent.");
                Assert.That(nearContact.x, Is.LessThan(content.rect.width * .5f));
                Assert.That(farContact.x, Is.GreaterThan(content.rect.width * .5f));
                Assert.That(nearContact.y, Is.LessThan(farContact.y), "The opponent stands farther up the battlefield.");
                Assert.That(nearContact.y, Is.GreaterThan(health.yMax), "The near feet clear the player health panel.");
                Assert.That(nearContact.x / content.rect.width, Is.EqualTo(.285f).Within(.015f));
                Assert.That((nearContact.y - deckTop) / fieldHeight, Is.EqualTo(.19f).Within(.015f));
                Assert.That(farContact.x / content.rect.width, Is.EqualTo(.80f).Within(.015f));
                Assert.That((farContact.y - deckTop) / fieldHeight, Is.EqualTo(.41f).Within(.015f));
                Assert.That(depthRatio, Is.EqualTo(1f / stage.DirectStrikeFarScale).Within(.01f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(1760f, 540f)]
        [TestCase(1920f, 100f)]
        [TestCase(2400f, 540f)]
        public void EveryCanonicalFormKeepsBothVisibleBodiesAtStableReferenceContactsWithSharedDepth(float height, float referenceExtent)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, height);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, height);
                var settings = new SerializedObject(stage);
                settings.FindProperty("_referenceMonsterExtent").floatValue = referenceExtent;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var map = RealmAdventureCatalog.Load().Worlds.Single(candidate => candidate.Id == "verdant-reach");
                var families = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                    .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(id)))
                    .Where(monster => !monster.IsRetired).OrderBy(monster => monster.Id).ToArray();
                Assert.That(families.Select(monster => monster.Id), Is.EquivalentTo(ElementalWorldContent.ReadProductionMonsters()
                    .Where(family => !family.retired).Select(family => family.id)));
                var levels = Enumerable.Range(1, MonsterGrowth.MaxLevel).GroupBy(level => MonsterGrowth.EvolutionStageForLevel(level))
                    .Select(group => group.First()).ToArray();
                Assert.That(levels.Length, Is.EqualTo(MonsterGrowth.MaxEvolutionStage));
                var images = content.GetComponentsInChildren<Image>(true);
                Image near = images.Single(image => image.name == "Player Back Art");
                Image far = images.Single(image => image.name == "Enemy Front Art");
                var sizing = MonsterStageSizing.Load();
                var finals = new List<(MonsterDefinition monster, Vector2 near, Vector2 far)>();
                float finalHeightRatio = settings.FindProperty("_referenceStageThreeScale").floatValue *
                    settings.FindProperty("_finalFormDisplayScale").floatValue;
                foreach (var monster in families)
                {
                    Assert.That(monster.EvolutionFront.Length, Is.GreaterThanOrEqualTo(MonsterGrowth.MaxEvolutionStage), monster.Id);
                    Vector2 firstNear = Vector2.zero, firstFar = Vector2.zero;
                    float firstNearExtent = 0f, firstFarExtent = 0f;
                    for (int form = 0; form < levels.Length; form++)
                    {
                        int stageIndex = form + 1;
                        Sprite source = monster.EvolutionFront[form];
                        stage.Configure(map, monster, monster, levels[form], levels[form], stageIndex, stageIndex);
                        string label = monster.Id + "/stage-" + stageIndex;
                        foreach (Image art in new[] { near, far })
                        {
                            Assert.That(art.sprite, Is.SameAs(source), label);
                            Assert.That(art.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(source), label);
                        }
                        Vector2 nearContact = stage.ProjectToParent(stage.PlayerGround, content);
                        Vector2 farContact = stage.ProjectToParent(stage.EnemyGround, content);
                        Rect nearBody = VisibleBounds(stage, content, near), farBody = VisibleBounds(stage, content, far);
                        float nearExtent = BodyExtent(nearBody), farExtent = BodyExtent(farBody);
                        if (form == 0)
                        {
                            firstNear = nearContact;
                            firstFar = farContact;
                            firstNearExtent = nearExtent;
                            firstFarExtent = farExtent;
                        }
                        Assert.That(Vector2.Distance(nearContact, firstNear), Is.LessThan(.2f), label + " near contact stays fixed across growth.");
                        Assert.That(Vector2.Distance(farContact, firstFar), Is.LessThan(.2f), label + " far contact stays fixed across growth.");
                        float lower = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform).yMax;
                        float upper = Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform).yMin;
                        Rect sourceBody = sizing.VisibleBounds(source, new Rect(0f, 0f, 1f, 1f));
                        float aspect = source.rect.width * sourceBody.width / (source.rect.height * sourceBody.height);
                        bool finalForm = stageIndex == MonsterGrowth.MaxEvolutionStage;
                        if (finalForm)
                        {
                            Assert.That(nearBody.height, Is.EqualTo(firstNearExtent * finalHeightRatio).Within(.03f),
                                label + " foreground paint fills the scaled Stage 3 slot height.");
                            Assert.That(farBody.height, Is.EqualTo(firstFarExtent * finalHeightRatio).Within(.03f),
                                label + " background paint fills the scaled Stage 3 slot height.");
                            Assert.That(farBody.width / nearBody.width, Is.EqualTo(stage.DirectStrikeFarScale).Within(.001f), label);
                            finals.Add((monster, nearBody.size, farBody.size));
                        }
                        foreach (Image art in new[] { near, far })
                        {
                            Rect body = art == near ? nearBody : farBody;
                            AssertIdleBounds(stage, content, art, body, finalForm, lower, upper, label);
                            if (!finalForm)
                                Assert.That(body.width / body.height, Is.EqualTo(aspect).Within(.01f), label);
                        }
                        Rect nearMainBody = finalForm ? VisibleBounds(stage, content, near, true) : nearBody;
                        Rect farMainBody = finalForm ? VisibleBounds(stage, content, far, true) : farBody;
                        Assert.That(nearMainBody.Overlaps(farMainBody), Is.False, label);
                        Assert.That(farExtent / nearExtent, Is.EqualTo(stage.DirectStrikeFarScale).Within(.01f), label);
                    }
                }
                Assert.That(finals.Count, Is.EqualTo(families.Length));
                var ordered = finals.OrderBy(form => form.near.x).ToArray();
                Vector2 playerContact = stage.PlayerGround, enemyContact = stage.EnemyGround;
                CheckMixedPair(ordered.First(), ordered.Last());
                CheckMixedPair(ordered.Last(), ordered.First());
                Debug.Log($"BATTLE_ACTIVE_FORMS_CHECKED: {families.Length} families, {families.Length * levels.Length} forms on both sides at 1080x{height}, reference extent {referenceExtent}.");

                void CheckMixedPair((MonsterDefinition monster, Vector2 near, Vector2 far) player,
                    (MonsterDefinition monster, Vector2 near, Vector2 far) enemy)
                {
                    stage.Configure(map, enemy.monster, player.monster, 100, 100, 3, 3);
                    string pair = player.monster.Id + " / " + enemy.monster.Id;
                    Assert.That(Vector2.Distance(stage.PlayerGround, playerContact), Is.LessThan(.02f), pair);
                    Assert.That(Vector2.Distance(stage.EnemyGround, enemyContact), Is.LessThan(.02f), pair);
                    Assert.That(Vector2.Distance(VisibleBounds(stage, content, near).size, player.near), Is.LessThan(.02f), pair);
                    Assert.That(Vector2.Distance(VisibleBounds(stage, content, far).size, enemy.far), Is.LessThan(.02f), pair);
                    Assert.That(VisibleBounds(stage, content, near, true).Overlaps(VisibleBounds(stage, content, far, true)), Is.False, pair);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ReefspireAndDawnsailApproachWithoutCrossingTheirPaintedBodies(bool reefspireOnPlayerSide)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1760f);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1760f);
                var map = RealmAdventureCatalog.Load().Worlds.Single(candidate => candidate.Id == "verdant-reach");
                var reefspire = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/finflare.asset");
                var dawnsail = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/divine-dawnbraid.asset");
                var player = reefspireOnPlayerSide ? reefspire : dawnsail;
                var enemy = reefspireOnPlayerSide ? dawnsail : reefspire;
                stage.Configure(map, enemy, player, 100, 100, 3, 3);
                var images = content.GetComponentsInChildren<Image>(true);
                Image near = images.Single(art => art.name == "Player Back Art");
                Image far = images.Single(art => art.name == "Enemy Front Art");
                Vector2 nearRest = near.rectTransform.anchoredPosition, farRest = far.rectTransform.anchoredPosition;
                Rect nearRestBody = VisibleBounds(stage, content, near, true), farRestBody = VisibleBounds(stage, content, far, true);
                foreach (Image caster in new[] { near, far })
                {
                    Image target = caster == near ? far : near;
                    Vector2 displacement = stage.DirectStrikeDisplacement(caster, target);
                    Assert.That(displacement.x * Mathf.Sign(farRest.x - nearRest.x) * (caster == near ? 1f : -1f),
                        Is.GreaterThan(12f), caster.name + " should visibly approach its opponent.");
                    caster.rectTransform.anchoredPosition += displacement;
                    Rect nearBody = VisibleBounds(stage, content, near, true), farBody = VisibleBounds(stage, content, far, true);
                    float gap = nearRest.x < farRest.x ? farBody.xMin - nearBody.xMax : nearBody.xMin - farBody.xMax;
                    Assert.That(gap, Is.GreaterThan(8f), caster.name + " leaves space between the painted bodies at contact.");
                    stage.Configure(map, enemy, player, 100, 100, 3, 3);
                    Assert.That(near.rectTransform.anchoredPosition, Is.EqualTo(nearRest));
                    Assert.That(far.rectTransform.anchoredPosition, Is.EqualTo(farRest));
                    Assert.That(VisibleBounds(stage, content, near, true), Is.EqualTo(nearRestBody));
                    Assert.That(VisibleBounds(stage, content, far, true), Is.EqualTo(farRestBody));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CroppedFinalFormKeepsItsRestingPoseWhenCinematicContainmentStarts(bool sharedCamera)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                PreparePreviewCanvas(stage, 1080f, 1760f);
                UseFullSizeFinalForms(stage);
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                content.sizeDelta = new Vector2(1080f, 1760f);
                var map = RealmAdventureCatalog.Load().Worlds.Single(candidate => candidate.Id == "verdant-reach");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/finflare.asset");
                stage.Configure(map, monster, monster, 100, 100, 3, 3);
                var arena = (RectTransform)content.Find("Battle Arena");
                var images = content.GetComponentsInChildren<Image>(true);
                var near = images.Single(art => art.name == "Player Back Art");
                var far = images.Single(art => art.name == "Enemy Front Art");
                var fighters = new[] { near, far };
                var idleBodies = fighters.Select(art => VisibleBounds(stage, content, art)).ToArray();
                Assert.That(idleBodies.Any(body => body.xMin < -.1f || body.xMax > content.rect.width + .1f),
                    Is.True, "Reefspire should actually have a cropped tip at rest in this frame.");
                float lower = Bounds(content, (RectTransform)HealthPanel(content, "Player").transform).yMax;
                float upper = Bounds(content, (RectTransform)HealthPanel(content, "Enemy").transform).yMin;
                Vector2 arenaPosition = arena.anchoredPosition;
                Vector3 arenaScale = arena.localScale;
                Quaternion arenaRotation = arena.localRotation;
                if (sharedCamera)
                    stage.ConstrainCinematicFrame();
                else
                    stage.ConstrainCinematicFrame(near, false, far);
                Assert.That(Vector2.Distance(arena.anchoredPosition, arenaPosition), Is.LessThan(.01f));
                Assert.That(Vector3.Distance(arena.localScale, arenaScale), Is.LessThan(.0001f));
                Assert.That(Quaternion.Angle(arena.localRotation, arenaRotation), Is.LessThan(.01f));
                for (int i = 0; i < fighters.Length; i++)
                {
                    Rect body = VisibleBounds(stage, content, fighters[i]);
                    Assert.That(Vector2.Distance(body.min, idleBodies[i].min), Is.LessThan(.05f), fighters[i].name);
                    Assert.That(Vector2.Distance(body.max, idleBodies[i].max), Is.LessThan(.05f), fighters[i].name);
                    AssertIdleBounds(stage, content, fighters[i], body, true, lower, upper, fighters[i].name);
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
                UseFullSizeFinalForms(stage);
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
                Rect nearProtection = RestingCinematicSource(stage, content, near);
                Rect farProtection = RestingCinematicSource(stage, content, far);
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
                        AssertCinematicBounds(stage, content, art, art == near ? nearProtection : farProtection, lower, upper);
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
                Rect protectedSource = RestingCinematicSource(stage, content, caster);
                caster.rectTransform.anchoredPosition += Vector2.right * content.rect.width * (enemyCaster ? 1f : -1f);
                Rect overflow = VisibleBounds(stage, content, caster);
                Assert.That(overflow.xMin < 0f || overflow.xMax > content.rect.width, Is.True, "The actor begins outside the portrait.");
                stage.ConstrainCinematicFrame(caster, false);
                AssertCinematicBounds(stage, content, caster, protectedSource, lowerHud.yMax, upperHud.yMin);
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
        public void BattleHudPlacesHealthPlatesAndUtilitiesAroundTheSkillGrid(float width, float height)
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
                var names = new[] { "BattleItemsButton", "BattleSwitchButton", "BattleRetreatButton" };
                var row = names.Select(name => Bounds(content, (RectTransform)content.Find(name))).ToArray();
                var skills = Bounds(content, (RectTransform)content.Find("Battle Skill Panel"));
                for (int i = 0; i < row.Length; i++)
                {
                    Assert.That(row[i].center.y, Is.EqualTo(row[0].center.y).Within(.1f), names[i] + " must share the row center.");
                    Assert.That(row[i].xMin, Is.GreaterThanOrEqualTo(0f), names[i]);
                    Assert.That(row[i].xMax, Is.LessThanOrEqualTo(width), names[i]);
                    Assert.That(row[i].yMin, Is.GreaterThanOrEqualTo(0f), names[i]);
                    Assert.That(row[i].yMax, Is.LessThan(skills.yMin), names[i] + " belongs below the skill grid.");
                    if (i > 0) Assert.That(row[i].xMin, Is.GreaterThan(row[i - 1].xMax), names[i] + " must follow without overlap.");
                }
                var playerPlate = (RectTransform)HealthPanel(content, "Player").transform;
                var enemyPlate = (RectTransform)HealthPanel(content, "Enemy").transform;
                AssertInside(content, playerPlate);
                AssertInside(content, enemyPlate);
                Rect player = Bounds(content, playerPlate), enemy = Bounds(content, enemyPlate);
                Assert.That(player.yMin, Is.GreaterThan(skills.yMax), "The player plate belongs above the skill grid.");
                Assert.That(player.center.x, Is.GreaterThan(width * .5f));
                Assert.That(player.center.y, Is.LessThan(height * .5f));
                Assert.That(enemy.center.x, Is.LessThan(width * .5f));
                Assert.That(enemy.center.y, Is.GreaterThan(height * .5f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void BattleSkillsUseOneCommandFaceAcrossElements()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var cards=screen.GetComponentsInChildren<BattleSkillCardView>(true);Assert.That(cards.Length,Is.EqualTo(4));
                var plate = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Battle/battle_command_plate.png");
                Assert.That(plate, Is.Not.Null);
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
                        Assert.That(expected, Is.SameAs(plate), card.name+" / "+element);
                        var skill=BattleSkills.ForElement(element).FirstOrDefault();
                        if (skill == null) continue;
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
                    MonsterGrowth.ExperienceForLevel(MonsterGrowth.MaxLevel));

                foreach (var card in cards)
                {
                    var labels = card.GetComponentsInChildren<Text>(true);
                    var art = card.GetComponentInChildren<SkillArtworkView>(true).transform as RectTransform;
                    var title = labels.Single(t => t.name == "Skill Title");
                    var uses = labels.Single(t => t.name == "Skill Uses");
                    var role = card.GetComponentInChildren<SkillRoleIcon>(true);
                    var badge = card.transform.Find("Effectiveness Indicator").GetComponent<Image>();
                    var stageSkill = card.GetComponent<SkillCardPanel>().Skill;
                    var accent = card.transform.Find("Element Accent").GetComponent<Image>();

                    Assert.That(stageSkill, Is.Not.Null);
                    Assert.That(role.gameObject.activeSelf, Is.False, "No battle skill-type icon.");
                    var subtitle = labels.Single(t => t.name == "Skill Role");
                    bool statusOnly = stageSkill.Kind == SkillKind.Buff ||
                        stageSkill.Kind == SkillKind.Debuff || stageSkill.Kind == SkillKind.Shield;
                    Assert.That(subtitle.gameObject.activeSelf, Is.EqualTo(!statusOnly));
                    Assert.That(subtitle.text, Is.EqualTo(statusOnly ? string.Empty :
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
                    Color expectedAccent = MapElementGraphic.ElementColor(stageSkill.Element);
                    expectedAccent.a = .8f;
                    Assert.That(accent.enabled, Is.True);
                    Assert.That(accent.color, Is.EqualTo(expectedAccent));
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

            var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                Root + "Data/Adventure/Monsters/leafkit.asset");
            var crossElementSkill = BattleSkills.Find("electric-stormveil-surge");
            Assert.That(leafkit, Is.Not.Null);
            Assert.That(crossElementSkill, Is.Not.Null);
            Assert.That(leafkit.Element, Is.Not.EqualTo(crossElementSkill.Element));
            Assert.That(BattleSkillCardView.EffectivenessFor(crossElementSkill, MapElement.Water),
                Is.EqualTo(Elements.EffectivenessPercent(crossElementSkill.Element, MapElement.Water)));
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
        [TestCase(720f, 1280f)]
        public void CompactHealthPanelsContainElementIconsAndSeparateHealthDetails(float width, float height)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleScreen>(true)).Single();
                var stage=screen.GetComponent<BattleStageLayout>();
                PreparePreviewCanvas(stage,width,height);
                var content=(RectTransform)screen.transform.Find("Portrait Content");
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");
                var enemy=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/leafkit.asset");
                var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"Data/Adventure/Monsters/flampio.asset");
                screen.PreviewBattle(map,enemy,player,true);
                content.sizeDelta=new Vector2(width,height);
                stage.RefreshItemDrawerLayout();
                screen.GetComponent<GildedBattleView>().Apply();
                Canvas.ForceUpdateCanvases();
                float scale = Mathf.Min(width, height * 1080f / 1760f) / 1080f;
                foreach(var prefix in new[]{"Enemy","Player"})
                {
                    var panel=HealthPanel(content,prefix);
                    var icon=PanelField<Image>(panel,"_elementIcon");
                    var name=PanelField<Text>(panel,"_name");
                    var plate=(RectTransform)panel.transform;
                    var bar=(RectTransform)PanelField<Image>(panel,"_fill").transform.parent;
                    var count=PanelField<Text>(panel,"_health").rectTransform;
                    Rect frame=Bounds(content,(RectTransform)plate.Find("Home HP Plaque"));
                    Rect badge=Bounds(content,icon.rectTransform), label=Bounds(content,name.rectTransform);
                    Rect hp=Bounds(content,bar), number=Bounds(content,count);
                    Assert.That(icon.sprite,Is.Not.Null,prefix+" element sprite remains bound.");
                    Assert.That(icon.raycastTarget,Is.False,prefix);
                    Assert.That(icon.preserveAspect,Is.True,prefix+" element preserves its shape.");
                    Assert.That(badge.xMax,Is.LessThan(label.xMin),prefix+" element has its own column.");
                    Assert.That(badge.height,Is.GreaterThanOrEqualTo(frame.height * .58f),prefix+" element stays legible.");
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
                    Assert.That(frame.width,Is.InRange(700f * scale, 740f * scale));
                }
                Rect skills=Bounds(content,(RectTransform)content.Find("Battle Skill Panel"));
                Rect playerPlate=Bounds(content,(RectTransform)HealthPanel(content,"Player").transform.Find("Home HP Plaque"));
                Rect deck=Bounds(content,(RectTransform)content.Find("Battle Control Shade"));
                var actions=new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"}
                    .Select(name=>Bounds(content,(RectTransform)content.Find(name))).ToArray();
                Assert.That(content.Find("BattleCaptureButton"),Is.Null);
                Assert.That(playerPlate.yMin,Is.GreaterThan(skills.yMax),"The health plate must clear the skill cards.");
                Assert.That(playerPlate.yMin-deck.yMax,Is.EqualTo(16f * scale).Within(.1f),
                    "The visible player plaque leaves space above the command deck.");
                foreach(var action in actions)
                {
                    Assert.That(action.Overlaps(playerPlate),Is.False,"Actions must clear the health plate.");
                    Assert.That(action.Overlaps(skills),Is.False,"Actions must clear the skill cards.");
                    Assert.That(action.width,Is.EqualTo(action.height).Within(.1f));
                }
                Assert.That(actions.Max(action=>action.yMax),Is.LessThan(skills.yMin),"Utilities must stay below the skill grid.");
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
                var hpSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Battle/battle_command_plate.png");
                var deckSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Battle/battle_command_deck.png");
                var utilitySprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Battle/battle_utility_plate.png");
                Assert.That(new[] { hpSprite, deckSprite, utilitySprite }, Has.All.Not.Null);
                var sourceFill = PanelField<Image>(source,"_fill");
                var sourceHealth = PanelField<Text>(source,"_health");
                Assert.That(expected, Has.All.Not.Null);
                AevarethUiSkin.Apply(screen.transform, theme);
                AevarethUiSkin.Apply(screen.transform, theme);
                foreach (string name in new[] { "Enemy Status Panel", "Player Status Panel",
                    "BattleSoundButton", "BattleMotionButton", "Battle Message Panel" })
                    Assert.That(content.Find(name).gameObject.activeSelf, Is.False, name);
                Assert.That(content.Find("Battle Skill Panel").GetComponent<Image>().enabled, Is.False);
                var deck = content.Find("Battle Control Shade").GetComponent<Image>();
                Assert.That(deck.gameObject.activeSelf, Is.True);
                Assert.That(deck.raycastTarget, Is.False);
                Assert.That(deck.sprite, Is.SameAs(deckSprite));
                for (int i = 0; i < actions.Length; i++)
                {
                    var button = content.Find(actions[i]).GetComponent<Button>();
                    Assert.That(button.targetGraphic, Is.TypeOf<Image>());
                    Assert.That(((Image)button.targetGraphic).sprite, Is.SameAs(utilitySprite));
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
                    Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(panel), Is.SameAs(source), prefix);
                    Assert.That(plaque.sprite, Is.SameAs(hpSprite), prefix);
                    Assert.That(fill.sprite,Is.SameAs(sourceFill.sprite),prefix);
                    Assert.That(fill.color,Is.EqualTo(sourceFill.color),prefix);
                    Assert.That(fill.type,Is.EqualTo(sourceFill.type),prefix);
                    Assert.That(count.color, Is.EqualTo(new Color(.97f, .91f, .78f)), prefix);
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
                var content = (RectTransform)stage.transform.Find("Portrait Content");
                AssertStageBindings(stage, content);
                var maps = RealmAdventureCatalog.Load().Worlds.Where(map => map != null && map.BattleArt != null).ToArray();
                Assert.That(maps, Is.Not.Empty);
                Assert.That(maps.Select(map => map.Id), Is.Unique);
                var first = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/flampio.asset");
                var final = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/tuskroot.asset");
                int finalStage = MonsterGrowth.MaxEvolutionStage;
                int finalLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(level => final.GetEvolutionStage(level) == finalStage);
                Vector2 firstPlayerGround = Vector2.zero, firstEnemyGround = Vector2.zero;
                foreach (var map in maps)
                foreach (bool nearFinal in new[] { true, false })
                {
                    screen.PreparePresentation(map);
                    Assert.That(background.sprite, Is.SameAs(map.BattleArt), map.Id);
                    content.sizeDelta = new Vector2(width, height);
                    content.localScale = Vector3.one;
                    content.anchoredPosition = new Vector2(displayWidth * .5f, lowerInset + height * .5f);
                    stage.Configure(map, nearFinal ? first : final, nearFinal ? final : first,
                        nearFinal ? 1 : finalLevel, nearFinal ? finalLevel : 1);
                    if (map == maps[0] && nearFinal)
                    {
                        firstPlayerGround = stage.PlayerGround;
                        firstEnemyGround = stage.EnemyGround;
                        var deck = (RectTransform)content.Find("Battle Control Shade");
                        Rect deckBounds = Bounds(content, deck);
                        Assert.That(deck.gameObject.activeSelf, Is.True);
                        Assert.That(deckBounds.yMin, Is.EqualTo(0f).Within(.1f));
                        Assert.That(deckBounds.yMax, Is.EqualTo(height * .25f).Within(.1f));
                        Assert.That(deckBounds.width, Is.EqualTo(width).Within(.1f));
                        foreach (var painting in stage.GetComponentsInChildren<BattleBackdropMesh>(true))
                        {
                            Rect view = Bounds(content, (RectTransform)painting.transform);
                            Assert.That(view.yMin, Is.EqualTo(deckBounds.yMax).Within(.1f), painting.name);
                            Assert.That(view.yMax, Is.EqualTo(height + upperInset).Within(.1f), painting.name);
                        }
                        foreach (string control in new[] { "Battle Skill Panel", "BattleItemsButton", "BattleSwitchButton", "BattleRetreatButton" })
                        {
                            Rect controlBounds = Bounds(content, (RectTransform)content.Find(control));
                            Assert.That(controlBounds.yMin, Is.GreaterThanOrEqualTo(deckBounds.yMin), control);
                            Assert.That(controlBounds.yMax, Is.LessThanOrEqualTo(deckBounds.yMax), control);
                        }
                    }
                    Assert.That(Vector2.Distance(stage.PlayerGround, firstPlayerGround), Is.LessThan(.1f), map.Id + " player contact");
                    Assert.That(Vector2.Distance(stage.EnemyGround, firstEnemyGround), Is.LessThan(.1f), map.Id + " enemy contact");
                    float lower = Bounds(content,(RectTransform)HealthPanel(content,"Player").transform).yMax;
                    float upper = Bounds(content,(RectTransform)HealthPanel(content,"Enemy").transform).yMin;
                    foreach (string name in new[] { "Enemy Front Art", "Player Back Art" })
                    {
                        var art = content.GetComponentsInChildren<Image>(true).Single(image => image.name == name);
                        // Include the complete idle-breath envelope rather than only the resting pose.
                        art.rectTransform.localScale = new Vector3(1.003f, 1.008f, 1f);
                        Rect visible = VisibleBounds(stage, content, art);
                        string label = map.Id + "/" + (nearFinal ? "near-final" : "far-final") + "/" + name;
                        bool isFinal = (name == "Player Back Art") == nearFinal;
                        AssertIdleBounds(stage, content, art, visible, isFinal, lower, upper, label);
                        Assert.That(art.rectTransform.anchoredPosition,
                            Is.EqualTo(name == "Enemy Front Art" ? stage.EnemyGround : stage.PlayerGround), label);
                    }
                    AssertImpactPoses(stage, content, lower, upper);
                }
                Debug.Log($"BATTLE_WORLD_FIT_CHECKED: {maps.Length} maps at {displayWidth}x{height + lowerInset + upperInset}, insets {lowerInset}/{upperInset}.");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static float BodyExtent(Rect body) => Mathf.Max(body.width, body.height);

        private static void AssertIdleBounds(BattleStageLayout stage, RectTransform content, Image art, Rect full,
            bool finalStage, float lower, float upper, string label)
        {
            Rect protectedBody = finalStage ? VisibleBounds(stage, content, art, true) : full;
            Assert.That(protectedBody.xMin, Is.GreaterThanOrEqualTo(0f), label);
            Assert.That(protectedBody.xMax, Is.LessThanOrEqualTo(content.rect.width), label);
            Assert.That(full.yMin, Is.GreaterThan(lower), label);
            Assert.That(full.yMax, Is.LessThan(upper), label);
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
            Rect playerProtection = RestingCinematicSource(stage, content, player);
            Rect enemyProtection = RestingCinematicSource(stage, content, enemy);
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
                    AssertCinematicBounds(stage, content, art, art == enemy ? enemyProtection : playerProtection, lower, upper);
                arena.anchoredPosition = arenaPosition;
                arena.localScale = arenaScale;
                arena.localRotation = Quaternion.identity;
                enemy.rectTransform.anchoredPosition = stage.EnemyGround;
                player.rectTransform.anchoredPosition = stage.PlayerGround;
                enemy.rectTransform.localScale = player.rectTransform.localScale = Vector3.one;
                enemy.rectTransform.localRotation = player.rectTransform.localRotation = Quaternion.identity;
            }
        }

        private static Rect RestingCinematicSource(BattleStageLayout stage, RectTransform content, Image art)
        {
            var sizing = MonsterStageSizing.Load();
            Rect source = sizing.VisibleBounds(art.sprite, new Rect(0f, 0f, 1f, 1f));
            if (!sizing.TryGetBattleFinalFormMeasure(art.sprite, out var measure)) return source;
            Rect full = VisibleBounds(stage, content, art);
            float inset = 6f * Mathf.Min(content.rect.width / 1080f, content.rect.height / 1760f);
            float first = Mathf.InverseLerp(full.xMin, full.xMax, inset);
            float last = Mathf.InverseLerp(full.xMin, full.xMax, content.rect.width - inset);
            if (art.GetComponent<BattleMonsterVisual>().FlipX) (first, last) = (1f - last, 1f - first);
            float minX = Mathf.Min(source.xMin + source.width * first, measure.CoreX.x);
            float maxX = Mathf.Max(source.xMin + source.width * last, measure.CoreX.y);
            return Rect.MinMaxRect(minX, source.yMin, maxX, source.yMax);
        }

        private static void AssertCinematicBounds(BattleStageLayout stage, RectTransform content, Image art,
            Rect protectedSource, float lower, float upper)
        {
            Rect protectedBody = ProjectSourceBounds(content, art, protectedSource);
            Assert.That(protectedBody.xMin, Is.GreaterThanOrEqualTo(-.1f), art.name);
            Assert.That(protectedBody.xMax, Is.LessThanOrEqualTo(content.rect.width + .1f), art.name);
            Rect full = VisibleBounds(stage, content, art);
            Assert.That(full.yMin, Is.GreaterThan(lower), art.name);
            Assert.That(full.yMax, Is.LessThan(upper), art.name);
        }

        private static Rect VisibleBounds(BattleStageLayout stage, RectTransform content, Image art, bool centralMassOnly = false)
        {
            var sizing = MonsterStageSizing.Load();
            Rect visible = sizing != null ? sizing.VisibleBounds(art.sprite, new Rect(0f, 0f, 1f, 1f)) : new Rect(0f, 0f, 1f, 1f);
            if (centralMassOnly)
            {
                Assert.That(sizing.TryGetBattleFinalFormMeasure(art.sprite, out var measure), Is.True, art.sprite.name);
                Assert.That(measure.CoreX.x, Is.InRange(0f, 1f));
                Assert.That(measure.CoreX.y, Is.InRange(0f, 1f));
                Assert.That(measure.CoreX.y, Is.GreaterThan(measure.CoreX.x));
                visible.xMin = measure.CoreX.x;
                visible.xMax = measure.CoreX.y;
            }
            return ProjectSourceBounds(content, art, visible);
        }

        private static Rect ProjectSourceBounds(RectTransform content, Image art, Rect visible)
        {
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

        private static void UseFullSizeFinalForms(BattleStageLayout stage)
        {
            // Exercise containment with large bodies and cropped tips.
            var settings = new SerializedObject(stage);
            settings.FindProperty("_finalFormDisplayScale").floatValue = 1f;
            settings.ApplyModifiedPropertiesWithoutUndo();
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
