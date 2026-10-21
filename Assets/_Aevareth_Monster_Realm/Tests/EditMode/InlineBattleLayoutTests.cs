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
    public sealed class InlineBattleLayoutTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test] public void FourEquippedCardsAreVisibleImmediatelyWithoutFightOrSkillsButtons()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var buttons=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<Button>(true)).ToArray();
                for(int i=0;i<4;i++) Assert.That(buttons.Single(b=>b.name=="BattleMoveButton"+i).gameObject.activeInHierarchy,Is.True);
                Assert.That(buttons.Any(b=>b.name=="BattleFightButton" || b.name=="BattleSkillButton"),Is.False);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [TestCase("emberfall-peaks",304f,828f,764f,456f)]
        [TestCase("zephyr-heights",223f,873f,806f,464f)]
        [TestCase("stormforge-reach",440f,822f,610f,479f)]
        [TestCase("frostveil-expanse",287f,769f,731f,466f)]
        [TestCase("dawnspire-sanctuary",352f,872f,608f,395f)]
        [TestCase("umbral-hollow",274f,870f,637f,420f)]
        [TestCase("venomfen-marsh",323f,865f,650f,384f)]
        [TestCase("astral-reverie",303f,748f,666f,387f)]
        public void NewArenasUseTheirOwnPaintedCircleCenters(string world,float px,float py,float ex,float ey)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var stage=scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/"+world+".asset");
                stage.Configure(map,map.EncounterPool[0],map.EncounterPool[0]);
                var images=stage.GetComponentsInChildren<Image>(true);
                Vector2 Convert(float x,float y)
                {
                    Vector2 size=map.BattleArt.rect.size;
                    float scale=Mathf.Max(1080/size.x,1920/size.y);
                    return (new Vector2(1080,1920)-size*scale)*.5f+new Vector2(x,size.y-y)*scale;
                }
                Assert.That(Vector2.Distance(images.Single(i=>i.name=="Player Back Art").rectTransform.anchoredPosition,Convert(px,py)),Is.LessThan(2f));
                Assert.That(Vector2.Distance(images.Single(i=>i.name=="Enemy Front Art").rectTransform.anchoredPosition,Convert(ex,ey)),Is.LessThan(2f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        [Test] public void MomentumBoostsHealthyOffenceWithoutDependingOnTheRetiredEnergyGate()
        {
            var player=ScriptableObject.CreateInstance<MonsterDefinition>(); var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id=player.DisplayName="player"; enemy.Id=enemy.DisplayName="enemy";
                player.MaxHp=enemy.MaxHp=1000; player.Attack=100; enemy.Attack=1; player.Defence=enemy.Defence=0;
                player.CritPercent=enemy.CritPercent=0;
                int normal=new BattleState(player,enemy,false,0).PreviewSkillDamage(0);
                player.Passive=PassiveKind.Momentum;
                int healthy=new BattleState(player,enemy,false,0).PreviewSkillDamage(0);
                int injured=new BattleState(player,enemy,false,0,1,1,500).PreviewSkillDamage(0);
                Assert.That(healthy,Is.GreaterThan(normal)); Assert.That(injured,Is.EqualTo(normal));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(enemy); }
        }
    }
}
