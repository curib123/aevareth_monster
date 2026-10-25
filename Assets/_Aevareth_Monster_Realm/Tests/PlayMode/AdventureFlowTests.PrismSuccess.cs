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
            yield return Click(ActiveCommerceButton("Use Battle Item"));yield return WaitForBattleAction();
            Assert.That(state.Captured&&state.Victory&&state.IsOver,Is.True);Assert.That(state.TurnNumber,Is.EqualTo(1));Assert.That(state.LastEnemyActed,Is.False);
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
            yield return Click(FindButton(CurrentMapScreen().IsFieldOpen?"FieldHomeButton":"WorldSelectionHomeButton"));yield return WaitForScene(HomePath);
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Count(c=>c.Monster!=null&&c.Monster.Id==target.Id),Is.EqualTo(1));
            yield return DestroyAppRoots();yield return LoadScene(HomePath);
            Assert.That(AppRoot.Instance.World.HasPendingBattle,Is.False,"Completed capture must not reopen its checkpoint after process-style reload.");
            Assert.That(AppRoot.Instance.World.Progress.GetItemCount(prism.Id),Is.EqualTo(quantity-1));
            Assert.That(Object.FindObjectsByType<MonsterRestCard>().Count(c=>c.Monster!=null&&c.Monster.Id==target.Id),Is.EqualTo(1),"The captured species has exactly one actual Home collection card after reload.");
            yield return UiAuditRecorder.Capture("realm-controlled-prism-success-reloaded-collection");
        }
    }
}
