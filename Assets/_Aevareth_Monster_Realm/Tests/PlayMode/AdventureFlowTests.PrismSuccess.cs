using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private static void CapturePrismPreview(string name)
        {
#if UNITY_EDITOR
            string output=Environment.GetEnvironmentVariable("AEVARETH_CAPTURE_PREVIEW_DIR");
            if(string.IsNullOrWhiteSpace(output))return;
            if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")) ||
                (Path.GetFullPath(output)+Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Capture previews require an isolated test session and output outside Assets.");
            Directory.CreateDirectory(output);
            var editor=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("Aevareth.Editor.StartupSceneBuilder")).FirstOrDefault(t=>t!=null);
            var render=editor?.GetMethod("RenderPreview",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
            var canvas=CurrentBattleScreen().GetComponent<Canvas>();
            Assert.That(render,Is.Not.Null);Assert.That(canvas,Is.Not.Null);Assert.That(canvas.worldCamera,Is.Not.Null);
            render.Invoke(null,new object[]{canvas,canvas.worldCamera,540,960,Path.Combine(output,name+".png"),null});
#endif
        }

        /// <summary>Opt-in evidence (AEVARETH_SKILL_RUNTIME_CAPTURE_DIR, graphics): renders the live Battle camera, including UI, particles and the Prism.</summary>
        private static void CapturePrismFrame(string name)
        {
            string directory=Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            if(string.IsNullOrWhiteSpace(directory)||SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            directory=Path.GetFullPath(directory);
            if(directory.StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Evidence must stay outside Assets.");
            Directory.CreateDirectory(directory);
            var camera=CurrentBattleScreen().GetComponent<Canvas>().rootCanvas.worldCamera;
            var target=new RenderTexture(540,960,24);var image=new Texture2D(540,960,TextureFormat.RGBA32,false);
            var original=camera.targetTexture;var active=RenderTexture.active;
            try{target.Create();CaptureBattleParticles(camera,target,image);File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());}
            finally{camera.targetTexture=original;RenderTexture.active=active;UnityEngine.Object.Destroy(image);target.Release();UnityEngine.Object.Destroy(target);}
        }

        private IEnumerator OpenAndSelectPrism(ItemDefinition prism)
        {
            yield return Click(FindButton("BattleItemsButton"));
            yield return SelectPrismInOpenDrawer(prism);
        }

        private IEnumerator SelectPrismInOpenDrawer(ItemDefinition prism)
        {
            var drawer=SceneComponent<BattleItemView>();
            Assert.That(drawer.IsOpen,Is.True);
            var button=ActiveCommerceButton("BattleItem_"+prism.Id);
            CommerceUi.Reveal(drawer.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Battle Item Products"),button.gameObject);
            yield return null;
            yield return Click(button);
            Assert.That(drawer.SelectedItem?.Id,Is.EqualTo(prism.Id),"The native pointer selects the requested Prism row.");
        }

        private IEnumerator AssertCapturedCompanionInHome(string monsterId)
        {
            var home=SceneComponent<HomeScreen>();
            home.OpenCompanions();yield return null;
            Assert.That(home.CollectionView.IsOpen,Is.True);
            Assert.That(home.CollectionView.GetComponentsInChildren<Button>()
                .Count(button=>button.name=="Companion_"+monsterId),Is.EqualTo(1),
                "The captured species appears exactly once in the owned companion collection.");
            home.CloseCompanions();
        }

        private IEnumerator LoadLegendaryCaptureFixture(int hp, int seed)
        {
            // Controlled combat fixture for the saved Battle screen. Exploration reachability is tested separately.
            File.WriteAllText(WorldPath,"{\"version\":" + WorldSession.CurrentSaveVersion + ",\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"secret-kodorei-canopy\"}]," +
                "\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/wild-ruins\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"]," +
                "\"activeMonsterId\":\"flampio\",\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(30) + "}]," +
                "\"inventory\":[{\"itemId\":\"prism-land\",\"count\":3},{\"itemId\":\"prism-fire\",\"count\":1}]}");
            yield return LoadScene(MapPath);
            var root = AppRoot.Instance;
            var map = CurrentMapScreen().CurrentMap;
            var refuge = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            var target = WorldSession.HiddenLegendary(refuge);
            Assert.That(target.Id, Is.EqualTo("kodorei"));
            Assert.That(root.World.VisitNode(map, refuge.Id, seed), Is.EqualTo(NodeVisitResult.Battle), root.World.LastError);
            int authoredHp = target.MaxHp;
            BattleState prepared;
            try
            {
                target.MaxHp = 201;
                prepared = root.World.CreateBattle(root.Profile.StarterId, Resources.FindObjectsOfTypeAll<MonsterDefinition>(), seed);
            }
            finally { target.MaxHp = authoredHp; }
            SetLegendaryFixtureHp(prepared, hp);
            yield return LoadScene(BattlePath);
            Assert.That(CurrentBattleScreen().State, Is.SameAs(prepared));
            Assert.That(prepared.EnemyMaxHp, Is.EqualTo(201));
            Assert.That(prepared.LegendaryCaptureHpThreshold, Is.EqualTo(3));
            yield return WaitForBattleAction();
        }

        private static void SetLegendaryFixtureHp(BattleState battle, int hp)
        {
            var enemy = NativeField<object>(battle, "_enemy");
            enemy.GetType().GetField("Hp", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, hp);
        }

        [UnityTest]
        public IEnumerator LegendaryCaptureDrawerRejectsBlockedPrismsAndPresentsAnEscapedThrow()
        {
            const int seed = 2;
            yield return LoadLegendaryCaptureFixture(4, seed);
            var world = AppRoot.Instance.World;
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var commerce = CommerceCatalog.Load();
            var matching = commerce.PrismFor(battle.EnemyElement);
            var wrong = commerce.PrismFor(MapElement.Fire);
            int matchingStock = world.Progress.GetItemCount(matching.Id);
            int wrongStock = world.Progress.GetItemCount(wrong.Id);
            string before = File.ReadAllText(WorldPath);
            Assert.That(FindText("EncounterType").text, Does.Contain("CAPTURE AT 3 HP OR LESS"));
            yield return Click(FindButton("BattleItemsButton"));
            Assert.That(FindText("Battle Item Guidance").text, Does.Contain("Land Prism").And.Contain("alive at 3 HP or less"));
            yield return SelectPrismInOpenDrawer(matching);
            Assert.That(FindText("Battle Item Rejection").text, Does.Contain("3 HP or less"));
            Assert.That(FindText("Selected Item Effect").text, Does.Contain("0% capture chance").And.Contain("4/201 HP"));
            Assert.That(SceneComponent<BattleItemView>().UseButton, Is.Null);
            CapturePrismPreview("legendary-above-capture-range");
            yield return null;

            SetLegendaryFixtureHp(battle, 3);
            typeof(BattleScreen).GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic, null, Type.EmptyTypes, null).Invoke(screen, null);
            Assert.That(FindText("EncounterType").text, Does.Contain("IN CAPTURE RANGE").And.Contain("3 HP OR LESS"));
            yield return SelectPrismInOpenDrawer(wrong);
            Assert.That(FindText("Battle Item Rejection").text, Does.Contain("Land Prism"));
            Assert.That(SceneComponent<BattleItemView>().UseButton, Is.Null);
            CapturePrismPreview("legendary-in-range-wrong-prism");
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(world.Progress.GetItemCount(matching.Id), Is.EqualTo(matchingStock));
            Assert.That(world.Progress.GetItemCount(wrong.Id), Is.EqualTo(wrongStock));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(before));
            yield return null;

            Assert.That(new System.Random(seed).NextDouble(), Is.GreaterThan(battle.PrismChance(battle.EnemyElement)));
            yield return SelectPrismInOpenDrawer(matching);
            Assert.That(FindText("Selected Item Effect").text, Does.Contain("3/201 HP"));
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            Assert.That(FindImage("Battle Item Effect").sprite, Is.SameAs(matching.Icon));
            yield return WaitForBattleAction();
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(battle.Captured, Is.False);
            Assert.That(battle.LastMessage, Does.Contain("escaped the capture"));
            Assert.That(world.Progress.GetItemCount(matching.Id), Is.EqualTo(matchingStock - 1));
            var reloaded = new WorldSession(WorldPath);
            Assert.That(reloaded.HasPendingBattle, Is.True);
            Assert.That(reloaded.Progress.CapturedMonsterIds, Does.Not.Contain(battle.EnemyMonster.Id));
        }

        [UnityTest]
        public IEnumerator LegendaryBelowItsHpLimitCapturesThroughTheSavedBattleScreenAndReloadsClaimed()
        {
            const int seed = 1;
            yield return LoadLegendaryCaptureFixture(2, seed);
            var world = AppRoot.Instance.World;
            var battle = CurrentBattleScreen().State;
            var encounter = world.Encounter;
            var prism = CommerceCatalog.Load().PrismFor(battle.EnemyElement);
            int stock = world.Progress.GetItemCount(prism.Id);
            Assert.That(FindText("EncounterType").text, Does.Contain("IN CAPTURE RANGE"));
            Assert.That(battle.PrismChance(battle.EnemyElement), Is.GreaterThan(new System.Random(seed).NextDouble()));
            yield return OpenAndSelectPrism(prism);
            Assert.That(FindText("Selected Item Effect").text, Does.Contain("% capture chance").And.Contain("2/201 HP"));
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            yield return WaitForBattleAction();
            Assert.That(battle.Captured && battle.Victory && battle.IsOver, Is.True);
            Assert.That(battle.EnemyHp, Is.EqualTo(2));
            var progression = SceneComponent<ProgressionSequenceController>();
            if (progression.IsPlaying) progression.SkipAnimation();
            yield return WaitFor(() => FindObject("Battle Capture Result Card").activeInHierarchy, "The matching Prism result presents the Legendary capture card.");
            Assert.That(FindImage("Capture Result Monster Art").sprite, Is.SameAs(encounter.Enemy.GetFrontForLevel(1)));
            Assert.That(FindImage("Capture Result Prism").sprite, Is.SameAs(prism.Icon));
            CapturePrismPreview("legendary-successful-capture-result");
            var reloaded = new WorldSession(WorldPath);
            Assert.That(reloaded.HasPendingBattle, Is.False);
            Assert.That(reloaded.Progress.GetItemCount(prism.Id), Is.EqualTo(stock - 1));
            Assert.That(reloaded.Progress.CapturedMonsterIds.Count(id => id == encounter.Enemy.Id), Is.EqualTo(1));
            Assert.That(reloaded.Progress.HasStoryFlag(WorldSession.LegendaryCapturedFlag(encounter.Enemy.Id)), Is.True);
            Assert.That(reloaded.IsHiddenLegendaryAvailable(encounter.Map, encounter.Node), Is.False);
        }

        [UnityTest]
        public IEnumerator InterruptedCaptureRestoresTheAuthoredPresentationAndKeepsTheSavedResult()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"wild-meadow\"}],\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/keeper\",\"verdant-reach/path-brook\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"],\"inventory\":[{\"itemId\":\"prism-land\",\"count\":3}]}");
            yield return LoadScene(MapPath);
            var root=AppRoot.Instance;var world=root.World;var map=CurrentMapScreen().CurrentMap;
            var node=map.Nodes.Single(n=>n.Id=="wild-meadow");
            Assert.That(world.VisitNode(map,node.Id,1),Is.EqualTo(NodeVisitResult.Battle),world.LastError);
            string enemyId=world.Encounter.Enemy.Id;
            var state=world.CreateBattle(root.Profile.StarterId,Resources.FindObjectsOfTypeAll<MonsterDefinition>(),1);
            var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            AevarethUiPreferences.ReducedMotion=true;
            yield return LoadScene(BattlePath);
            Assert.That(CurrentBattleScreen().ReducedMotion,Is.True);
            yield return OpenAndSelectPrism(prism);
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(state.Captured,Is.True);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f,FindImage("Battle Item Effect").rectTransform.localEulerAngles.z)),Is.LessThan(.01f),
                "Reduced motion keeps the prism still during suspense.");
            var screen=CurrentBattleScreen();
            Assert.That(FindImage("Battle Item Effect").gameObject.activeInHierarchy,Is.True);
            screen.gameObject.SetActive(false);
            Assert.That(FindImage("Battle Item Effect").gameObject.activeSelf,Is.False);
            Assert.That(FindObject("Capture Orb").activeSelf,Is.False);
            Assert.That(FindObject("Capture Rune").activeSelf,Is.True);
            Assert.That(FindImage("Enemy Front Art").color.a,Is.EqualTo(1f).Within(.01f));
            Assert.That(new WorldSession(WorldPath).Progress.CapturedMonsterIds,Does.Contain(enemyId));
            screen.gameObject.SetActive(true);
            yield return null;
            Assert.That(FindObject("Battle Result Content").activeInHierarchy,Is.True);
            var progression=SceneComponent<ProgressionSequenceController>();
            if(progression.IsPlaying)
            {
                Assert.That(FindObject("Battle Capture Result Card").activeInHierarchy,Is.False);
                Assert.That(FindButton("BattleReturnButton",false).gameObject.activeInHierarchy,Is.False);
                yield return WaitFor(()=>!progression.IsPlaying,"Companion progression must finish before capture confirmation.");
            }
            yield return WaitFor(()=>FindObject("Battle Capture Result Card").activeInHierarchy,"Reopening must finish in the capture confirmation.");
            Assert.That(FindImage("Capture Result Prism").sprite,Is.SameAs(prism.Icon),"The selected Prism survives an interrupted presentation.");
            var mapPath=typeof(BattleScreen).GetField("_mapScenePath",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
            mapPath.SetValue(screen,"Assets/missing-capture-return.unity");
            LogAssert.Expect(LogType.Error,new System.Text.RegularExpressions.Regex("Adventure world map scene is not enabled"));
            yield return WaitFor(()=>FindObject("Battle Result Card").activeInHierarchy,"A failed automatic return must offer the existing retry action.");
            Assert.That(FindText("ResultDescription").text,Does.Contain("unavailable"));
            Assert.That(FindButton("BattleReturnButton").interactable,Is.True);
            Assert.That(new WorldSession(WorldPath).Progress.CapturedMonsterIds,Does.Contain(enemyId));
            mapPath.SetValue(screen,MapPath);
            yield return Click(FindButton("BattleReturnButton"));
            yield return WaitForScene(MapPath);
        }

        [UnityTest]
        public IEnumerator FailedPrismAttemptReleasesTheMonsterAfterTheSuspense()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"wild-meadow\"}],\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/keeper\",\"verdant-reach/path-brook\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"],\"inventory\":[{\"itemId\":\"prism-water\",\"count\":3}]}");
            yield return LoadScene(MapPath);
            var root=AppRoot.Instance;var world=root.World;var map=CurrentMapScreen().CurrentMap;
            var node=map.Nodes.Single(n=>n.Id=="wild-meadow");
            const int seed=2;
            Assert.That(world.VisitNode(map,node.Id,seed),Is.EqualTo(NodeVisitResult.Battle),world.LastError);
            string enemyId=world.Encounter.Enemy.Id;
            var state=world.CreateBattle(root.Profile.StarterId,Resources.FindObjectsOfTypeAll<MonsterDefinition>(),seed);
            Assert.That(new System.Random(seed).NextDouble(),Is.GreaterThan(state.PrismChance(MapElement.Water)));
            var prism=CommerceCatalog.Load().PrismFor(MapElement.Water);
            int quantity=world.Progress.GetItemCount(prism.Id);
            yield return LoadScene(BattlePath);
            yield return OpenAndSelectPrism(prism);
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            Assert.That(state.Captured,Is.False);
            Assert.That(FindImage("Battle Item Effect").sprite,Is.SameAs(prism.Icon),
                "The thrown sprite must be the selected element, even when it differs from the monster.");
            Assert.That(FindText("BattleMessage").text,Is.Not.EqualTo(state.LastMessage));
            var motes=NativeField<PrismMotes>(CurrentBattleScreen(),"_captureMotes");
            Assert.That(motes,Is.Not.Null,"The saved Battle scene binds the capture motes.");
            // Poll every frame through the throw, opening, absorption and landing; frames are captured at four marks.
            float began=Time.realtimeSinceStartup;int peakMotes=0,mark=0;
            var marks=new[]{.3f,.65f,1.0f,1.9f};var markNames=new[]{"failure-1-throw","failure-2-open","failure-3-absorb","failure-4-land"};
            // Evidence captures cost whole frames, so follow the animation (the monster being absorbed) rather than the wall clock.
            while(Time.realtimeSinceStartup-began<4f&&(mark<marks.Length||FindImage("Enemy Front Art").color.a>=.1f))
            {
                peakMotes=Mathf.Max(peakMotes,motes.LiveCount);
                if(mark<marks.Length&&Time.realtimeSinceStartup-began>=marks[mark])CapturePrismFrame(markNames[mark++]);
                yield return null;
            }
            Assert.That(peakMotes,Is.GreaterThan(0),"The Prism opening and the absorption emit elemental energy motes.");
            Assert.That(peakMotes,Is.LessThanOrEqualTo(64),"Motes stay inside the authored particle budget.");
            Assert.That(FindImage("Enemy Front Art").color.a,Is.LessThan(.1f));
            Assert.That(FindImage("Battle Item Effect").gameObject.activeInHierarchy,Is.True);
            yield return new WaitForSecondsRealtime(3.1f);CapturePrismFrame("failure-5-shake");
            yield return new WaitForSecondsRealtime(.9f);CapturePrismFrame("failure-6-release");
            yield return WaitForBattleAction();
            Assert.That(FindImage("Enemy Front Art").color.a,Is.EqualTo(1f).Within(.01f));
            Assert.That(FindImage("Battle Item Effect").gameObject.activeInHierarchy,Is.False);
            Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(world.Progress.CapturedMonsterIds,Does.Not.Contain(enemyId));
            Assert.That(state.LastEnemyActed,Is.True);
        }

        [UnityTest]
        public IEnumerator ControlledSavedWildFixtureCapturesWithSelectedPrismAndReloadsUniqueHomeCollection()
        {
            // Controlled legal battle fixture, not an exploration-pointer journey. The shared
            // setup supplies a legitimate completed profile; only authority APIs prepare the
            // encounter/checkpoint. The attempt itself uses actual native pointer controls.
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"wild-meadow\"}],\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/keeper\",\"verdant-reach/path-brook\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"],\"inventory\":[{\"itemId\":\"prism-water\",\"count\":3}]}");
            yield return LoadScene(MapPath);
            var root=AppRoot.Instance;var world=root.World;var map=CurrentMapScreen().CurrentMap;
            var node=map.Nodes.Single(n=>n.Id=="wild-meadow");
            Assert.That(map.Id,Is.EqualTo("verdant-reach"));Assert.That(node.Trigger,Is.EqualTo(NodeTrigger.Wild));
            Assert.That(world.GetCurrentNode(map),Is.SameAs(node));Assert.That(world.IsUnlocked(map,node),Is.True,world.GetLockedReason(map,node));
            Assert.That(world.Progress.HasCompleted(map.Id,node.Id),Is.False);
            const int seed=1;double firstCaptureRoll=new System.Random(seed).NextDouble();
            Assert.That(firstCaptureRoll,Is.EqualTo(.24866858415709278).Within(1e-12));
            var target=world.GetWildPreview(map,node,seed);
            Assert.That(target.Id,Is.EqualTo("leafkit"));Assert.That(target.Rarity,Is.Zero);Assert.That(target.Element,Is.EqualTo(MapElement.Grass));
            Assert.That(root.Profile.StarterId,Is.Not.EqualTo(target.Id));Assert.That(world.Progress.CapturedMonsterIds,Does.Not.Contain(target.Id));
            Assert.That(world.VisitNode(map,node.Id,seed),Is.EqualTo(NodeVisitResult.Battle),world.LastError);
            var monsters=Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            var prepared=world.CreateBattle(root.Profile.StarterId,monsters,seed);
            Assert.That(prepared.EnemyHp,Is.EqualTo(prepared.EnemyMaxHp));Assert.That(prepared.TurnNumber,Is.Zero);
            Assert.That(prepared.PrismChance(MapElement.Water),Is.GreaterThan(firstCaptureRoll),"The controlled first capture roll must be below the real full-health unmatched-Prism chance.");
            Assert.That(world.HasPendingBattle,Is.True);Assert.That(new WorldSession(WorldPath).HasPendingBattle,Is.True,"CreateBattle must have saved its legal authoritative checkpoint.");
            TestContext.WriteLine("CONTROLLED_PRISM_SUCCESS seed="+seed+" firstRoll="+firstCaptureRoll.ToString("R")+" fullHpChance="+prepared.PrismChance(MapElement.Grass).ToString("R")+" target="+target.Id);
            var commerce=CommerceCatalog.Load();var prism=commerce.PrismFor(MapElement.Water);
            var allPrisms=commerce.Items.Where(i=>i.IsPrism).ToArray();var stock=allPrisms.Select(i=>world.Progress.GetItemCount(i.Id)).ToArray();
            int quantity=world.Progress.GetItemCount(prism.Id);Assert.That(quantity,Is.GreaterThan(0));
            yield return LoadScene(BattlePath);
            var state=CurrentBattleScreen().State;Assert.That(state,Is.SameAs(prepared),"Battle initialization must retain the production seeded checkpoint, not reseed it.");
            yield return OpenAndSelectPrism(prism);
            Assert.That(SceneComponent<BattleItemView>().GetComponentsInChildren<Text>().Any(t=>t.text.Contains("% capture chance")),Is.True);
            string originalSave=File.ReadAllText(WorldPath);
            _restoreBlockedWorldPath=() =>
            {
                if(Directory.Exists(WorldPath))Directory.Delete(WorldPath);
                File.WriteAllText(WorldPath,originalSave);
            };
            File.Delete(WorldPath);Directory.CreateDirectory(WorldPath);
            try
            {
                yield return Click(ActiveCommerceButton("Use Battle Item"));
                Assert.That(state.IsOver,Is.False,"A failed capture save must not commit the battle.");
                Assert.That(state.Captured,Is.False);
                Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity));
                Assert.That(FindObject("Battle Capture Result Card").activeInHierarchy,Is.False);
                yield return new WaitForSecondsRealtime(.2f);
                Assert.That(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,Is.EqualTo(BattlePath));
            }
            finally { RestoreBlockedWorldPath(); }
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            var projectile=FindImage("Battle Item Effect");
            Assert.That(projectile.gameObject.activeInHierarchy,Is.True,"The selected prism must be visible during the throw.");
            Assert.That(projectile.sprite,Is.SameAs(prism.Icon));
            Assert.That(CurrentBattleScreen().MusicResultCommitted,Is.False,"Battle music must not reveal success before the capture finishes.");
            Assert.That(FindText("BattleMessage").text,Is.Not.EqualTo(state.LastMessage),"Do not reveal the outcome while the prism is in flight.");
            Assert.That(FindObject("Battle Skill Panel").GetComponentsInChildren<Text>(true).Any(t=>t.text.Contains("Encounter complete")),Is.False,
                "The skill cards must not reveal a successful capture during the throw.");
            Vector3 start=projectile.rectTransform.position;
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(Vector3.Distance(start,projectile.rectTransform.position),Is.GreaterThan(.01f),"The actual prism must travel toward the target.");
            CapturePrismPreview("prism-throw");
            yield return new WaitForSecondsRealtime(1.65f);
            Assert.That(FindImage("Enemy Front Art").color.a,Is.LessThan(.1f),"The target is inside the prism while the result is pending.");
            Assert.That(FindObject("Battle Skill Panel").GetComponentsInChildren<Text>(true).Any(t=>t.text.Contains("Encounter complete")),Is.False);
            Assert.That(FindObject("Battle Result Content").activeInHierarchy,Is.False);
            Assert.That(CurrentBattleScreen().GetComponent<BattleEnvironmentMotion>().IsAnimating,Is.True,
                "The arena should remain animated while the capture outcome is concealed.");
            Assert.That(projectile.gameObject.activeInHierarchy,Is.True,"The prism remains visible during the suspense phase.");
            CapturePrismPreview("prism-suspense");
            float shakeUntil=Time.realtimeSinceStartup+.65f, maximumAngle=0f;
            while(Time.realtimeSinceStartup<shakeUntil)
            {
                maximumAngle=Mathf.Max(maximumAngle,Mathf.Abs(Mathf.DeltaAngle(0f,projectile.rectTransform.localEulerAngles.z)));
                yield return null;
            }
            Assert.That(maximumAngle,Is.GreaterThan(2f),"The pending prism visibly shakes.");
            yield return new WaitForSecondsRealtime(.8f);
            Assert.That(FindObject("Battle Result Content").activeInHierarchy,Is.False,"The outcome must wait through the suspense phase.");
            yield return WaitForBattleAction();
            Assert.That(state.Captured&&state.Victory&&state.IsOver,Is.True);Assert.That(CurrentBattleScreen().MusicResultCommitted,Is.True);
            Assert.That(state.TurnNumber,Is.EqualTo(1));Assert.That(state.LastEnemyActed,Is.False);
            Assert.That(state.EnemyHp,Is.EqualTo(state.EnemyMaxHp));Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            for(int i=0;i<allPrisms.Length;i++)Assert.That(world.Progress.GetItemCount(allPrisms[i].Id),Is.EqualTo(stock[i]-(allPrisms[i].Id==prism.Id?1:0)),"Only the selected Prism is consumed.");
            var result=FindObject("Battle Result Content");Assert.That(result.activeInHierarchy,Is.True);
            var progression=SceneComponent<ProgressionSequenceController>();
            if(progression.IsPlaying)
            {
                Assert.That(FindObject("Battle Capture Result Card").activeInHierarchy,Is.False,"Capture confirmation follows the companion's progression.");
                progression.SkipAnimation();
            }
            yield return WaitFor(()=>FindObject("Battle Capture Result Card").activeInHierarchy,"A captured monster should open its own confirmation.");
            var capture=FindObject("Battle Capture Result Card");
            Assert.That(FindImage("Capture Result Monster Art").sprite,Is.SameAs(target.GetFrontForLevel(state.EnemyLevel)));
            Assert.That(FindImage("Capture Result Prism").sprite,Is.SameAs(prism.Icon),"Show the used Prism even when its element differs from the monster.");
            Assert.That(FindText("Capture Result Prism Name").text,Does.Contain(prism.DisplayName.ToUpperInvariant()));
            Assert.That(capture.GetComponentsInChildren<Button>(true),Is.Empty,"The selected design returns automatically without a button.");
            Assert.That(world.HasPendingBattle,Is.False);
            var reloaded=new WorldSession(WorldPath);Assert.That(reloaded.HasPendingBattle,Is.False);
            Assert.That(reloaded.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(reloaded.Progress.CapturedMonsterIds.Count(id=>id==target.Id),Is.EqualTo(1));Assert.That(reloaded.Progress.HasCompleted(map.Id,node.Id),Is.True);
            float started=Time.realtimeSinceStartup;
            float initial=FindImage("Capture Return Fill").rectTransform.anchorMax.x;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(FindImage("Capture Return Fill").rectTransform.anchorMax.x,Is.GreaterThan(initial));
            Assert.That(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,Is.EqualTo(BattlePath),"The player has time to see the captured monster.");
            yield return WaitForScene(MapPath);
            Assert.That(Time.realtimeSinceStartup-started,Is.GreaterThan(1f),"Automatic return should not be immediate.");
            if(CurrentMapScreen().IsWorldUnlockOpen){yield return Click(FindButton("WorldUnlockSkipButton"));yield return null;}
            yield return ReturnHomeFromJourney();yield return WaitForScene(HomePath);
            yield return AssertCapturedCompanionInHome(target.Id);
            yield return DestroyAppRoots();yield return LoadScene(HomePath);
            Assert.That(AppRoot.Instance.World.HasPendingBattle,Is.False,"Completed capture must not reopen its checkpoint after process-style reload.");
            Assert.That(AppRoot.Instance.World.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            yield return AssertCapturedCompanionInHome(target.Id);
            yield return UiAuditRecorder.Capture("realm-controlled-prism-success-reloaded-collection");
        }
    }
}
