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
    public sealed class CommerceBattleGateTests
    {
        [TestCase(false,false)][TestCase(true,false)][TestCase(false,true)][TestCase(true,true)]
        public void ItemsBelongsToEveryAvailableBattleActionGraph(bool trainer,bool exhausted)
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");screen.PreviewBattle(null,monster,monster,trainer);
                var panel=screen.GetComponentInChildren<BattleSkillPanel>(true);var items=screen.GetComponentsInChildren<Button>(true).Single(b=>b.name=="BattleItemsButton");items.interactable=true;
                var uses=BattleSkills.ForElement(monster.Element).ToDictionary(skill=>skill.Id,skill=>exhausted?0:skill.MaxUses);var battle=new BattleState(monster,monster,trainer,1,1,1,remainingUses:uses);
                panel.Configure(battle,null,null);var capture=screen.GetComponentsInChildren<Button>(true).Single(b=>b.name=="BattleCaptureButton");capture.interactable=!trainer;panel.Refresh();
                foreach(var start in screen.GetComponentsInChildren<Button>().Where(b=>b.interactable&&(b.name.StartsWith("BattleMoveButton")||b.name=="BattleRetreatButton"||b.name=="BattleCaptureButton")))
                {
                    var seen=new System.Collections.Generic.HashSet<Selectable>();var queue=new System.Collections.Generic.Queue<Selectable>();queue.Enqueue(start);
                    while(queue.Count>0){var current=queue.Dequeue();if(!seen.Add(current))continue;var nav=current.navigation;foreach(var next in new[]{nav.selectOnUp,nav.selectOnDown,nav.selectOnLeft,nav.selectOnRight})if(next!=null&&next.IsActive()&&next.IsInteractable())queue.Enqueue(next);}
                    Assert.That(seen.Contains(items),Is.True,start.name+" must reach Items even when Capture or all moves are unavailable.");
                }
            }
            finally{if(previous.Length>0&&previous.Any(s=>s.isLoaded))EditorSceneManager.RestoreSceneManagerSetup(previous);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);}
        }
        [Test] public void OpeningTheItemDrawerBlocksBattleActionsAndClosingRestoresReadyMoves()
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity");
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
                screen.PreviewBattle(null,player,player,true);typeof(BattleScreen).GetField("_initialized",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(screen,true);
                var canAct=typeof(BattleScreen).GetMethod("CanAct",BindingFlags.Instance|BindingFlags.NonPublic);Assert.That((bool)canAct.Invoke(screen,null),Is.True);
                var gate=typeof(BattleScreen).GetMethod("SetItemMenuOpen");Assert.That(gate,Is.Not.Null,"The item drawer needs the battle owner's action gate.");
                gate.Invoke(screen,new object[]{true});Assert.That((bool)canAct.Invoke(screen,null),Is.False);
                var moves=screen.GetComponentsInChildren<Button>(true).Where(b=>b.name.StartsWith("BattleMoveButton")).ToArray();Assert.That(moves.Length,Is.EqualTo(4));Assert.That(moves.All(b=>!b.interactable),Is.True);
                gate.Invoke(screen,new object[]{false});Assert.That((bool)canAct.Invoke(screen,null),Is.True);
                Assert.That(moves.Count(b=>b.interactable),Is.EqualTo(1),"Only the level-one unlocked move can be used.");
            }
            finally
            {
                if(previous.Length>0&&previous.Any(s=>s.isLoaded))EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
    }
}
