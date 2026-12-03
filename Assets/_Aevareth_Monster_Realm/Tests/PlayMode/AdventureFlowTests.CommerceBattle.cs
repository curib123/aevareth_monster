using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest] public IEnumerator BattleElementBadgesMatchTheActiveFighters()
        {
            yield return OpenWildBattle(MapElement.Grass);
            var battle=CurrentBattleScreen();
            var enemyPanel=FindObject("Enemy Health Panel").GetComponent<MonsterHealthPanel>();
            var playerPanel=FindObject("Player Health Panel").GetComponent<MonsterHealthPanel>();
            Assert.That(enemyPanel,Is.Not.Null);Assert.That(playerPanel,Is.Not.Null);
            var enemy=enemyPanel.ElementIcon;
            var player=playerPanel.ElementIcon;
            Assert.That(enemy.enabled&&player.enabled,Is.True);
            Assert.That(enemy.sprite.name,Is.EqualTo("element_"+Elements.AssetKey(battle.State.EnemyElement)));
            Assert.That(player.sprite.name,Is.EqualTo("element_"+Elements.AssetKey(battle.State.PlayerElement)));
            Assert.That(enemy.raycastTarget||player.raycastTarget,Is.False);
            Canvas.ForceUpdateCanvases();
            foreach(var pair in new[]{(prefix:"Enemy",panel:enemyPanel),(prefix:"Player",panel:playerPanel)})
            {
                var plate=(RectTransform)pair.panel.transform;
                Assert.That(pair.panel.ElementIcon.transform.IsChildOf(pair.panel.transform), Is.True, pair.prefix);
                Assert.That(pair.panel.ElementIcon.preserveAspect, Is.True, pair.prefix);
                var corners=new Vector3[4];pair.panel.ElementIcon.rectTransform.GetWorldCorners(corners);
                foreach(var corner in corners)
                {
                    Vector2 point=plate.InverseTransformPoint(corner);
                    Assert.That(point.x,Is.InRange(plate.rect.xMin-1f,plate.rect.xMax+1f),pair.prefix+" icon must stay inside the plate.");
                    Assert.That(point.y,Is.InRange(plate.rect.yMin-1f,plate.rect.yMax+1f),pair.prefix+" icon must stay inside the plate.");
                }
            }
        }

        [UnityTest] public IEnumerator ExpandedFlaskUsesTheExistingBattleDrawerAndSavesItsFiveTurnEffect()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":200}");
            var catalog=CommerceCatalog.Load();var seed=new WorldSession(WorldPath);
            Assert.That(seed.TryPurchaseItem(catalog,ItemIds.WeakeningFlask,2,"expanded-native-seed"),Is.True,seed.LastError);
            yield return OpenWildBattle(MapElement.Grass);var world=AppRoot.Instance.World;var screen=CurrentBattleScreen();int turn=screen.State.TurnNumber;
            yield return Click(ActiveCommerceButton("BattleItemsButton"));var drawer=SceneComponent<BattleItemView>();
            var scroll=drawer.GetComponentsInChildren<ScrollRect>().Single(control=>control.name=="Battle Item Products");
            var flask=ActiveCommerceButton("BattleItem_"+ItemIds.WeakeningFlask);CommerceUi.Reveal(scroll,flask.gameObject);yield return null;
            yield return Click(flask);yield return Click(ActiveCommerceButton("Use Battle Item"));yield return WaitForBattleAction();
            Assert.That(screen.State.TurnNumber,Is.EqualTo(turn+1));Assert.That(screen.State.GetStatusTurns(true,StatusKind.Weaken),Is.EqualTo(4));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(ItemIds.WeakeningFlask),Is.EqualTo(1));
            yield return UiAuditRecorder.Capture("expanded-flask-accepted");
        }

        [UnityTest] public IEnumerator CommerceBattleCancelThenUsePersistsAndResumesExactlyOnce()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":200}");
            var seed=new WorldSession(WorldPath);var catalog=CommerceCatalog.Load();Assert.That(seed.TryPurchaseItem(catalog,ItemIds.WeakeningVial,2,"native-battle-seed"),Is.True,seed.LastError);
            yield return OpenWildBattle(MapElement.Grass);var world=AppRoot.Instance.World;
            var screen=CurrentBattleScreen();var drawer=SceneComponent<BattleItemView>();int turn=screen.State.TurnNumber;
            string saved=File.ReadAllText(WorldPath);
            yield return Click(ActiveCommerceButton("BattleItemsButton"));Assert.That(drawer.IsOpen,Is.True);
            for(int i=0;i<4;i++)Assert.That(FindButton("BattleMoveButton"+i,false).interactable,Is.False);
            yield return Click(ActiveCommerceButton("Close Battle Items"));Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(saved));Assert.That(screen.State.TurnNumber,Is.EqualTo(turn));
            yield return Click(ActiveCommerceButton("BattleItemsButton"));yield return Click(ActiveCommerceButton("BattleItem_"+ItemIds.WeakeningVial));
            yield return UiAuditRecorder.Capture("commerce-battle-target-before-use");
            yield return Click(ActiveCommerceButton("Use Battle Item"));yield return WaitForBattleAction();
            Assert.That(world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(1));Assert.That(screen.State.TurnNumber,Is.EqualTo(turn+1));Assert.That(world.HasPendingItemBattle,Is.True);
            int hp=screen.State.PlayerHp,enemyHp=screen.State.EnemyHp,savedTurn=screen.State.TurnNumber;
            yield return DestroyAppRoots();yield return SceneManager.LoadSceneAsync(MapPath);yield return WaitForScene(BattlePath);
            world=AppRoot.Instance.World;screen=CurrentBattleScreen();Assert.That(screen.State.TurnNumber,Is.EqualTo(savedTurn));Assert.That(screen.State.PlayerHp,Is.EqualTo(hp));Assert.That(screen.State.EnemyHp,Is.EqualTo(enemyHp));Assert.That(world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(1));
            yield return ConfirmBattleRetreat();yield return WaitForBattleAction();Assert.That(world.HasPendingItemBattle,Is.False);
        }
        [UnityTest] public IEnumerator CommerceBattleFailedSaveConsumesNothingAndAllowsRetry()
        {
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":200}");var seed=new WorldSession(WorldPath);var catalog=CommerceCatalog.Load();Assert.That(seed.TryPurchaseItem(catalog,ItemIds.WeakeningVial,1,"native-fault-seed"),Is.True);yield return OpenWildBattle(MapElement.Grass);
            var world=AppRoot.Instance.World;
            var screen=CurrentBattleScreen();int turn=screen.State.TurnNumber,hp=screen.State.PlayerHp;string original=File.ReadAllText(WorldPath);
            Assert.That(world.HasPendingBattle,Is.True,"Battle creation is already checkpointed before an item is attempted.");
            _restoreBlockedWorldPath=()=>{if(Directory.Exists(WorldPath))Directory.Delete(WorldPath);File.WriteAllText(WorldPath,original);};File.Delete(WorldPath);Directory.CreateDirectory(WorldPath);
            try
            {
                yield return Click(ActiveCommerceButton("BattleItemsButton"));yield return Click(ActiveCommerceButton("BattleItem_"+ItemIds.WeakeningVial));yield return Click(ActiveCommerceButton("Use Battle Item"));yield return null;
                Assert.That(world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(1));Assert.That(screen.State.TurnNumber,Is.EqualTo(turn));Assert.That(screen.State.PlayerHp,Is.EqualTo(hp));Assert.That(world.HasPendingBattle,Is.True,"A failed item save must preserve the existing battle checkpoint.");Assert.That(SceneComponent<BattleItemView>().IsOpen,Is.True,"A failed item command deliberately reopens its retry drawer.");Assert.That(ActiveCommerceButton("Use Battle Item").interactable,Is.True);Assert.That(world.LastError,Is.Not.Empty);
            }
            finally{RestoreBlockedWorldPath();}
            Assert.That(File.ReadAllText(WorldPath),Is.EqualTo(original),"Storage repair restores the exact unconsumed checkpoint before retry.");
            // The failed command already reopened the selected item; retry through its visible real action.
            yield return Click(ActiveCommerceButton("Use Battle Item"));yield return WaitForBattleAction();Assert.That(world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.Zero);Assert.That(screen.State.TurnNumber,Is.EqualTo(turn+1));
        }
    }
}
