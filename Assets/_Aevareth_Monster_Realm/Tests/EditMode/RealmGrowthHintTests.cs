using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmGrowthHintTests
    {
        [TestCase(0)] [TestCase(80)] [TestCase(500)]
        public void GrowthRowsShowActualNextPointDeltasWithoutChangingSavedAllocations(int points)
        {
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id=monster.DisplayName="leafkit";monster.MaxHp=60;monster.Attack=12;monster.Defence=5;
            var canvas=new GameObject("Hint Canvas",typeof(RectTransform),typeof(Canvas));canvas.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;((RectTransform)canvas.transform).sizeDelta=new Vector2(1080,1920);
            string dir=Path.Combine(Path.GetTempPath(),"realm-hints-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);string path=Path.Combine(dir,"world.json");
            try
            {
                File.WriteAllText(path,"{\"version\":13,\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":"+points+",\"defence\":"+points+",\"hp\":"+points+",\"critical\":"+points+"}]}");
                var session=new WorldSession(path);var view=CompanionTrainingBuilder.Build((RectTransform)canvas.transform);string saved=File.ReadAllText(path);
                view.Open(session,monster.Id,new[]{monster},monster.Id,null,null);
                var current=session.Progress.GetMonsterStats(monster);var allocation=session.Progress.GetAllocation(monster.Id);int level=session.Progress.GetMonsterLevel(monster.Id);
                for(int i=0;i<4;i++)
                {
                    var next=allocation;switch((MonsterStat)i){case MonsterStat.Offence:next.Offence++;break;case MonsterStat.Defence:next.Defence++;break;case MonsterStat.Hp:next.Hp++;break;case MonsterStat.Critical:next.Critical++;break;}
                    var after=MonsterStats.For(monster,level,next);string text=view.GetComponentsInChildren<Text>(true).Single(t=>t.name=="TrainingStatHint"+i).text;
                    if(i<3){int delta=i==0?after.Offence-current.Offence:i==1?after.Defence-current.Defence:after.MaxHp-current.MaxHp;Assert.That(text,Is.EqualTo(delta==0?"+0 now":"+"+delta));}
                    else {float delta=(after.CriticalChance-current.CriticalChance)*100;Assert.That(text,Is.EqualTo(delta<=0?"+0 pp now":delta<.001f?"<0.001 pp":"+"+delta.ToString("0.###")+" pp"));}
                }
                Assert.That(File.ReadAllText(path),Is.EqualTo(saved));
            }
            finally{Object.DestroyImmediate(canvas);Object.DestroyImmediate(monster);foreach(var file in Directory.GetFiles(dir))File.Delete(file);Directory.Delete(dir);}
        }
    }
}
