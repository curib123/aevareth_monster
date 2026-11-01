using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmBattleStorageTests
    {
        [Test] public void RepeatedBattleTurnsKeepOneRecoveryCopyAndPreserveHistoricalBackups()
        {
            string directory=Path.Combine(Path.GetTempPath(),"aevareth-battle-storage-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,"world.json");
            var hero=ScriptableObject.CreateInstance<MonsterDefinition>();hero.Id="hero";hero.MaxHp=50000;hero.Attack=2;hero.Defence=20;
            var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();enemy.Id="enemy";enemy.MaxHp=50000;enemy.Attack=2;enemy.Defence=20;
            hero.SkillProgression=new[]{BattleSkills.ForElement(hero.Element)[0].Id};enemy.SkillProgression=new[]{BattleSkills.ForElement(enemy.Element)[0].Id};
            var map=ScriptableObject.CreateInstance<MapDefinition>();map.Id="storage";map.EncounterPool=new[]{enemy};map.Nodes=new[]{new MapNodeDefinition{Id="start",Trigger=NodeTrigger.Wild,Level=1,WildPool=new[]{enemy}}};
            try
            {
                File.WriteAllText(path,"{\"version\":13}");File.WriteAllText(path+".backup-historical","intentional historical recovery");
                var world=new WorldSession(path);world.SelectMap(map);Assert.That(world.VisitNode(map,"start",0),Is.EqualTo(NodeVisitResult.Battle));
                int initial=Directory.GetFiles(directory,"*.backup-*").Length;
                var battle=world.CreateBattle("hero",new[]{hero,enemy},0);
                for(int turn=0;turn<20;turn++)Assert.That(world.TryBattleAttack(battle),Is.True,world.LastError);
                Assert.That(Directory.GetFiles(directory,"*.backup-*").Length,Is.EqualTo(initial),"Each accepted turn must replace one bounded battle recovery copy, rather than grow a new file.");
                Assert.That(File.Exists(path+".battle-backup"),Is.True);
                Assert.That(File.ReadAllText(path+".backup-historical"),Is.EqualTo("intentional historical recovery"));
                var restored=new WorldSession(path);Assert.That(restored.TryResumeItemBattle(new[]{map},new[]{hero,enemy},"hero"),Is.True,restored.LastError);
                Assert.That(restored.CreateBattle("hero",new[]{hero,enemy},0).TurnNumber,Is.EqualTo(20));
            }
            finally{UnityEngine.Object.DestroyImmediate(hero);UnityEngine.Object.DestroyImmediate(enemy);UnityEngine.Object.DestroyImmediate(map);Directory.Delete(directory,true);}
        }
    }
}
