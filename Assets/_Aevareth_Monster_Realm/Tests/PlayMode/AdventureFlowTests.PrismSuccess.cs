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
            yield return Click(FindButton("BattleCaptureButton"));
            yield return Click(ActiveCommerceButton("BattleItem_"+prism.Id));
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
            Assert.That(FindObject("Battle Result Overlay").activeInHierarchy,Is.True);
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
            yield return Click(FindButton("BattleCaptureButton"));
            yield return Click(ActiveCommerceButton("BattleItem_"+prism.Id));
            yield return Click(ActiveCommerceButton("Use Battle Item"));
            Assert.That(state.Captured,Is.False);
            Assert.That(FindImage("Battle Item Effect").sprite,Is.SameAs(prism.Icon),
                "The thrown sprite must be the selected element, even when it differs from the monster.");
            Assert.That(FindText("BattleMessage").text,Is.Not.EqualTo(state.LastMessage));
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(FindImage("Enemy Front Art").color.a,Is.LessThan(.1f));
            Assert.That(FindImage("Battle Item Effect").gameObject.activeInHierarchy,Is.True);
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
            File.WriteAllText(WorldPath,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"wild-meadow\"}],\"completedNodes\":[\"verdant-reach/arrival\",\"verdant-reach/keeper\",\"verdant-reach/path-brook\"],\"storyFlags\":[\"verdant-reach-welcomed\",\"lanterns-heart-failing\"],\"inventory\":[{\"itemId\":\"prism-land\",\"count\":3}]}");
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
            Assert.That(prepared.PrismChance(MapElement.Grass),Is.GreaterThan(firstCaptureRoll),"The controlled first capture roll must be below the real full-health common-Land chance.");
            Assert.That(world.HasPendingBattle,Is.True);Assert.That(new WorldSession(WorldPath).HasPendingBattle,Is.True,"CreateBattle must have saved its legal authoritative checkpoint.");
            TestContext.WriteLine("CONTROLLED_PRISM_SUCCESS seed="+seed+" firstRoll="+firstCaptureRoll.ToString("R")+" fullHpChance="+prepared.PrismChance(MapElement.Grass).ToString("R")+" target="+target.Id);
            var commerce=CommerceCatalog.Load();var prism=commerce.PrismFor(MapElement.Grass);
            var allPrisms=commerce.Items.Where(i=>i.IsPrism).ToArray();var stock=allPrisms.Select(i=>world.Progress.GetItemCount(i.Id)).ToArray();
            int quantity=world.Progress.GetItemCount(prism.Id);Assert.That(quantity,Is.GreaterThan(0));
            yield return LoadScene(BattlePath);
            var state=CurrentBattleScreen().State;Assert.That(state,Is.SameAs(prepared),"Battle initialization must retain the production seeded checkpoint, not reseed it.");
            yield return Click(FindButton("BattleCaptureButton"));
            yield return Click(ActiveCommerceButton("BattleItem_"+prism.Id));
            Assert.That(SceneComponent<BattleItemView>().GetComponentsInChildren<Text>().Any(t=>t.text.Contains("% capture chance")),Is.True);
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
            Assert.That(FindObject("Battle Result Overlay").activeInHierarchy,Is.False);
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
            Assert.That(FindObject("Battle Result Overlay").activeInHierarchy,Is.False,"The outcome must wait through the suspense phase.");
            yield return WaitForBattleAction();
            Assert.That(state.Captured&&state.Victory&&state.IsOver,Is.True);Assert.That(CurrentBattleScreen().MusicResultCommitted,Is.True);
            Assert.That(state.TurnNumber,Is.EqualTo(1));Assert.That(state.LastEnemyActed,Is.False);
            Assert.That(state.EnemyHp,Is.EqualTo(state.EnemyMaxHp));Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            for(int i=0;i<allPrisms.Length;i++)Assert.That(world.Progress.GetItemCount(allPrisms[i].Id),Is.EqualTo(stock[i]-(allPrisms[i].Id==prism.Id?1:0)),"Only the selected Prism is consumed.");
            var result=FindObject("Battle Result Overlay");Assert.That(result.activeInHierarchy,Is.True);
            Assert.That(result.GetComponentsInChildren<Text>().Any(t=>t.text=="A new bond"),Is.True);
            Assert.That(result.GetComponentsInChildren<Text>().Any(t=>t.text.Contains(target.DisplayName+" joined your collection")),Is.True);
            Assert.That(world.HasPendingBattle,Is.False);
            var reloaded=new WorldSession(WorldPath);Assert.That(reloaded.HasPendingBattle,Is.False);
            Assert.That(reloaded.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(reloaded.Progress.CapturedMonsterIds.Count(id=>id==target.Id),Is.EqualTo(1));Assert.That(reloaded.Progress.HasCompleted(map.Id,node.Id),Is.True);
            yield return UiAuditRecorder.Capture("realm-controlled-prism-success-saved");
            yield return Click(FindButton("BattleReturnButton"));yield return WaitForScene(MapPath);
            if(CurrentMapScreen().IsWorldUnlockOpen){yield return Click(FindButton("WorldUnlockSkipButton"));yield return null;}
            yield return ReturnHomeFromJourney();yield return WaitForScene(HomePath);
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Count(c=>c.Monster!=null&&c.Monster.Id==target.Id),Is.EqualTo(1));
            yield return DestroyAppRoots();yield return LoadScene(HomePath);
            Assert.That(AppRoot.Instance.World.HasPendingBattle,Is.False,"Completed capture must not reopen its checkpoint after process-style reload.");
            Assert.That(AppRoot.Instance.World.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Count(c=>c.Monster!=null&&c.Monster.Id==target.Id),Is.EqualTo(1),"The captured species has exactly one actual Home collection card after reload.");
            yield return UiAuditRecorder.Capture("realm-controlled-prism-success-reloaded-collection");
        }
    }
}
