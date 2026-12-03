using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Aevareth.Adventure;
using UnityEngine;

internal static class CaptureEncounterDomainChecks
{
    private static int _checks;
    public static void Run()
    {
        _checks=0;
        OddsAndBags();
        string directory=Path.Combine(Path.GetTempPath(),"AevarethCaptureDomain",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            CaptureTransactions(Path.Combine(directory,"capture.json"));
            CaptureSuccess(Path.Combine(directory,"success.json"));
            LegacyCheckpoints(Path.Combine(directory,"legacy.json"));
            LegacyTrainerCheckpoint(Path.Combine(directory,"trainer.json"));
            WildBagSession(Path.Combine(directory,"bag.json"));
            InvalidCounters(Path.Combine(directory,"invalid.json"));
        }
        finally { Directory.Delete(directory,true); }
        Console.WriteLine("Capture/encounter/checkpoint domain checks passed: "+_checks);
    }

    private static void OddsAndBags()
    {
        int[] hp={100,75,50,25,10,1};double[] expected={.01,.03,.05,.10,.18,.25};
        for(int i=0;i<hp.Length;i++)
        {
            Near(PrismRules.DivineChance(hp[i],100,true),expected[i],"base Divine odds");
            Near(PrismRules.ProtectedDivineChance(hp[i],100,true,1),expected[i]*1.05,"one failed Prism");
            Near(PrismRules.ProtectedDivineChance(hp[i],100,true,400),Math.Min(.35,expected[i]+.10),"bounded bonus");
            Near(PrismRules.ProtectedDivineChance(hp[i],100,false,400),expected[i]*.6+.10,"mismatched protection");
        }
        Near(PrismRules.ProtectedDivineChance(0,100,true,400),0,"fainted target remains uncapturable");
        var progress=new WorldProgress();
        for(int i=0;i<500;i++)progress.RecordDivineCaptureAttempt("divine",false);
        Check(progress.GetDivineCaptureFailures("divine")==400,"counter saturation");
        var copy=progress.Copy();copy.RecordDivineCaptureAttempt("divine",true);
        Check(progress.GetDivineCaptureFailures("divine")==400&&copy.GetDivineCaptureFailures("divine")==0,"copy isolation and reset");

        var pool=Enumerable.Range(0,6).Select(i=>Monster("bag-"+i)).ToArray();
        var weighted=pool.Concat(new[]{pool[0],pool[0]}).ToArray();
        for(int cycle=0;cycle<80;cycle++)
        {
            var bag=Enumerable.Range(cycle*pool.Length,pool.Length).Select(index=>EncounterShuffleBag.Pick(weighted,123,index).Id).ToArray();
            Check(bag.Distinct().Count()==pool.Length,"every weighted bag covers every family");
            for(int index=0;index<pool.Length;index++)
                Check(bag[index]==EncounterShuffleBag.Pick(weighted.Reverse().ToArray(),123,cycle*pool.Length+index).Id,"bag independent of transient reads and array ordering");
        }
        Check(EncounterShuffleBag.Pick(pool,123,0,pool[4].Id)==pool[4],"regional first offer anchors node bag");

        var stats=new MonsterStats(1000,200,100,.1f);
        var seen=new System.Collections.Generic.HashSet<EndlessChallengeKind>();
        for(int depth=0;depth<10000;depth++)
        {
            var kind=EndlessChallenge.For(depth,17);var modified=EndlessChallenge.Apply(stats,kind);
            Check(modified.MaxHp<=1150&&modified.MaxHp>=900&&modified.Offence<=230&&modified.Defence<=120,"Endless stats stay bounded");
            if(depth<6)Check(kind==EndlessChallengeKind.None,"opening Endless tiers retain original rules");
            if(depth>=6&&depth<10)seen.Add(kind);
        }
        Check(seen.Count==4,"all four high-tier challenges rotate");
        seen.Clear();
        for (int depth = EndlessChallenge.FirstFormationDepth; depth < EndlessChallenge.FirstFormationDepth + 6; depth++)
            seen.Add(EndlessChallenge.For(depth, 17));
        Check(seen.Count == 6, "deep Origin rotates all six challenges");
        Check(Enumerable.Range(EndlessChallenge.FirstFormationDepth, 6).All(depth =>
            (int)EndlessChallenge.For(depth, 17, teamFormations: false) <= (int)EndlessChallengeKind.Precision),
            "encounters outside boss teams keep the four individual challenges");
        Check(EndlessChallenge.Apply(stats, EndlessChallengeKind.Vanguard).Offence == 230 &&
              EndlessChallenge.Apply(stats, EndlessChallengeKind.Vanguard, reserve: true).MaxHp == 900,
            "Vanguard trades reserve endurance for lead offence");
        Check(EndlessChallenge.Apply(stats, EndlessChallengeKind.Rearguard).MaxHp == 900 &&
              EndlessChallenge.Apply(stats, EndlessChallengeKind.Rearguard, reserve: true).Defence == 120,
            "Rearguard trades lead endurance for reserve defence");
        Check((int)EndlessChallenge.For(int.MaxValue,int.MaxValue)>=1,"maximum depth is overflow safe");
    }

    private static void CaptureTransactions(string path)
    {
        var fixture=Start(path,0,true);
        var world=fixture.World;var battle=fixture.Battle;var prism=fixture.Prism;
        Check(world.TryUseBattleItem(battle,prism,"first-failure"),world.LastError);
        Check(!battle.Captured&&!battle.IsOver,"seeded Divine failure survives");
        Check(world.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1&&battle.DivineCaptureFailures==1,"counter and battle advance together");
        Check(world.Progress.GetItemCount(prism.Id)==19,"one Prism consumed");
        Near(world.PrismCaptureChance(battle,prism),.0105,"displayed odds include protection");
        Check(world.TryUseBattleItem(battle,prism,"first-failure"),"accepted receipt can retry");
        Check(world.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1&&world.Progress.GetItemCount(prism.Id)==19,"retry changes neither counter nor inventory");

        var loaded=new WorldSession(path);
        Check(loaded.LastError.Length==0,loaded.LastError);
        Check(loaded.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),loaded.LastError);
        var restored=loaded.CreateBattle(fixture.Hero.Id,fixture.Monsters,999);
        Near(restored.PrismChance(prism.PrismElement),battle.PrismChance(prism.PrismElement),"reload keeps displayed and actual chance");
        Check(restored.CaptureSnapshot().randomPosition==battle.CaptureSnapshot().randomPosition,"reload keeps capture RNG");
        Check(loaded.TryUseBattleItem(restored,prism,"first-failure"),"receipt survives reload");
        Check(loaded.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1,"reload retry cannot farm protection");

        string before=File.ReadAllText(path);int turn=restored.TurnNumber,hp=restored.PlayerHp;
        File.Delete(path);Directory.CreateDirectory(path);
        Check(!loaded.TryUseBattleItem(restored,prism,"blocked-write"),"failed save rejects capture transaction");
        Check(restored.TurnNumber==turn&&restored.PlayerHp==hp&&restored.DivineCaptureFailures==1,"failed save retains live combat state");
        Check(loaded.Progress.GetItemCount(prism.Id)==19&&loaded.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1,"failed save retains inventory and protection");
        Directory.Delete(path);File.WriteAllText(path,before);
        Check(!loaded.TryCapturePrism(restored,prism.Id,"stale-turn",turn-1),"stale confirmation rejected");
        Check(loaded.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1,"invalid confirmation adds no protection");
        Check(loaded.TryBattleRetreat(restored),loaded.LastError);
        Check(new WorldSession(path).Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==1,"protection survives retreat and reload");
    }

    private static void CaptureSuccess(string path)
    {
        int seed=Enumerable.Range(0,10000).First(value=>new Random(value).NextDouble()<.01);
        var fixture=Start(path,seed,true,5);
        Check(fixture.World.TryUseBattleItem(fixture.Battle,fixture.Prism,"capture-success"),fixture.World.LastError);
        Check(fixture.Battle.Captured,"seeded capture succeeds");
        var loaded=new WorldSession(path);
        Check(loaded.Progress.CapturedMonsterIds.Contains(fixture.Enemy.Id),"captured family persists");
        Check(loaded.Progress.GetDivineCaptureFailures(fixture.Enemy.Id)==0,"success clears protection atomically");
        Check(loaded.Progress.GetItemCount(fixture.Prism.Id)==19,"successful capture consumes exactly one Prism");
    }

    private static void LegacyCheckpoints(string path)
    {
        var rules=GameBalance.Current;int second=rules.EvolutionTwo,third=rules.EvolutionThree;
        Fixture fixture;
        try
        {
            rules.EvolutionTwo=10;rules.EvolutionThree=20;
            fixture=Start(path,7,false,0,25,25,3);
        }
        finally { rules.EvolutionTwo=second;rules.EvolutionThree=third; }
        var json=JsonNode.Parse(File.ReadAllText(path));json["version"]=26;
        json["pendingItemBattle"]["state"]["rules"]["divineCaptureProtection"]=false;
        json["pendingItemBattle"]["state"]["rules"]["useUtilityTactics"]=false;
        File.WriteAllText(path,json.ToJsonString());
        fixture.Map.Nodes[0].Level=40;
        var loaded=new WorldSession(path);
        Check(loaded.Progress.GetMonsterStage(fixture.Hero)==3,"legacy companion keeps earned stage");
        Check(loaded.TryGetWildEncounterPreview(fixture.Map,fixture.Map.Nodes[0],out _,out int previewLevel,out int previewStage),"old wild preview remains available");
        Check(previewLevel==25&&previewStage==3,"old wild preview keeps frozen level and form");
        Check(loaded.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),loaded.LastError);
        var battle=loaded.CreateBattle(fixture.Hero.Id,fixture.Monsters,0);
        Check(battle.PlayerStage==3&&battle.EnemyStage==3&&battle.EnemyLevel==25,"old battle retains forms and level");
        Check(!battle.CaptureSnapshot().rules.useUtilityTactics,"old battle retains old AI policy");
        Check(loaded.TryBattleAttack(battle),loaded.LastError);
        var twice=new WorldSession(path);
        Check(twice.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),twice.LastError);
        Check(twice.CreateBattle(fixture.Hero.Id,fixture.Monsters,1).EnemyLevel==25,"legacy acceptance survives a new-format checkpoint");

        // Version-zero form snapshots used inferred forms; preview and restored state must agree.
        json=JsonNode.Parse(File.ReadAllText(path));json["pendingItemBattle"]["state"]["formVersion"]=0;
        json["pendingItemBattle"]["state"]["playerStage"]=0;json["pendingItemBattle"]["state"]["enemyStage"]=0;
        foreach(var member in json["pendingItemBattle"]["state"]["playerParty"].AsArray())member["stage"]=0;
        File.WriteAllText(path,json.ToJsonString());
        var inferred=new WorldSession(path);
        Check(inferred.TryGetWildEncounterPreview(fixture.Map,fixture.Map.Nodes[0],out _,out _,out previewStage)&&previewStage==3,"inferred legacy preview keeps earned form");
        Check(inferred.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),inferred.LastError);
        Check(inferred.CreateBattle(fixture.Hero.Id,fixture.Monsters,0).EnemyStage==previewStage,"inferred preview and restored form agree");
    }

    private static void InvalidCounters(string path)
    {
        foreach(string records in new[]{"[{\"monsterId\":\"god\",\"failures\":-1}]","[{\"monsterId\":\"god\",\"failures\":401}]",
            "[{\"monsterId\":\"god\",\"failures\":1},{\"monsterId\":\"god\",\"failures\":2}]"})
        {
            string json="{\"version\":27,\"divineCaptureFailures\":"+records+"}";File.WriteAllText(path,json);
            var world=new WorldSession(path);Check(world.LastError.Length>0&&!world.Save(),"invalid counter rejects save");
            Check(File.ReadAllText(path)==json,"invalid source save stays untouched");
        }
    }

    private static void LegacyTrainerCheckpoint(string path)
    {
        var rules=GameBalance.Current;int second=rules.EvolutionTwo,third=rules.EvolutionThree;Fixture fixture;
        try
        {
            rules.EvolutionTwo=10;rules.EvolutionThree=20;
            fixture=Start(path,7,false,0,25,25,0,true);
        }
        finally { rules.EvolutionTwo=second;rules.EvolutionThree=third; }
        var json=JsonNode.Parse(File.ReadAllText(path));json["version"]=26;File.WriteAllText(path,json.ToJsonString());
        var node=fixture.Map.Nodes[0];node.Level=12;node.Strategy=EnemyStrategy.Guardian;node.DifficultyTier=3;
        var loaded=new WorldSession(path);
        Check(loaded.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),loaded.LastError);
        var battle=loaded.CreateBattle(fixture.Hero.Id,fixture.Monsters,0);
        Check(battle.EnemyLevel==25&&battle.EnemyStage==3&&battle.Strategy==EnemyStrategy.Balanced&&battle.DifficultyTier==0,
            "accepted trainer keeps its pre-rebalance level, form and tactics");
        Check(loaded.TryBattleAttack(battle),loaded.LastError);
        var twice=new WorldSession(path);
        Check(twice.TryResumeItemBattle(new[]{fixture.Map},fixture.Monsters,fixture.Hero.Id),twice.LastError);
    }

    private static void WildBagSession(string path)
    {
        var hero=Monster("bag-hero");hero.MaxHp=10000;hero.Attack=100;
        var pool=Enumerable.Range(0,4).Select(index=>Monster("session-bag-"+index)).ToArray();
        foreach(var monster in pool){monster.MaxHp=10;monster.Attack=1;monster.Defence=0;}
        var catalog=new[]{hero}.Concat(pool).ToArray();
        var map=ScriptableObject.CreateInstance<MapDefinition>();map.Id="bag-world";map.EncounterPool=pool;
        map.Nodes=Enumerable.Range(0,4).Select(index=>new MapNodeDefinition{Id="wild-"+index,Trigger=NodeTrigger.Wild,
            WildPool=pool,StandaloneGameplay=true,RespawnPolicy=WildRespawnPolicy.RepeatableTraining}).ToArray();
        var world=new WorldSession(path);world.SelectMap(map);
        var offers=map.Nodes.Select(node=>world.GetWildPreview(map,node,1).Id).ToArray();
        Check(offers.Distinct().Count()==pool.Length,"regional first offers cover all families");
        Check(world.GetWildPreview(map,map.Nodes[0],999).Id==offers[0],"transient screen seed cannot reroll encounter");
        Check(world.VisitNode(map,map.Nodes[0].Id,42)==NodeVisitResult.Battle,world.LastError);
        var battle=world.CreateBattle(hero.Id,catalog,0);
        Check(world.TryBattleRetreat(battle),world.LastError);
        var loaded=new WorldSession(path);loaded.SelectMap(map);
        Check(loaded.GetWildPreview(map,map.Nodes[0],7).Id==offers[0],"retreat and reload retain unresolved family");
        Check(loaded.Progress.GetWildEncounterGeneration(map.Id,map.Nodes[0].Id)==0,"retreat does not consume bag entry");
        Check(loaded.VisitNode(map,map.Nodes[0].Id,99)==NodeVisitResult.Battle,loaded.LastError);
        battle=loaded.CreateBattle(hero.Id,catalog,1);
        Check(loaded.TryBattleAttack(battle)&&battle.Victory,loaded.LastError);
        Check(loaded.Progress.GetWildEncounterGeneration(map.Id,map.Nodes[0].Id)==1,"victory consumes one bag entry");
        Check(loaded.GetWildPreview(map,map.Nodes[0],0).Id!=offers[0],"next successful encounter advances family");
    }

    private sealed class Fixture
    {
        public WorldSession World;public BattleState Battle;public MapDefinition Map;
        public MonsterDefinition Hero,Enemy;public ItemDefinition Prism;
        public MonsterDefinition[] Monsters=>new[]{Hero,Enemy};
    }
    private static Fixture Start(string path,int seed,bool divine,int failures=0,int heroLevel=1,int enemyLevel=1,int stage=0,bool trainer=false)
    {
        var hero=Monster("capture-hero");hero.MaxHp=10000;
        var enemy=Monster("capture-target");enemy.MaxHp=10000;enemy.Attack=1;enemy.Kind=divine?MonsterKind.Divine:MonsterKind.Wild;
        var map=ScriptableObject.CreateInstance<MapDefinition>();map.Id="capture-map";map.EncounterPool=new[]{enemy};
        map.Nodes=new[]{new MapNodeDefinition{Id="wild",Trigger=trainer?NodeTrigger.Trainer:NodeTrigger.Wild,FixedMonster=enemy,TrainerMonster=enemy,StandaloneGameplay=true,
            RequiresCapture=divine,Level=enemyLevel,GuaranteedWildEvolutionStage=stage}};
        var commerce=CommerceCatalog.CreateDefaults();Resources.Register(CommerceCatalog.ResourcePath,commerce);
        var prism=commerce.FindItem(ItemIds.Prism(MapElement.Grass));
        File.WriteAllText(path,"{\"version\":27,\"skillSeed\":7,\"activeMonsterId\":\"capture-hero\",\"equippedMonsterIds\":[\"capture-hero\"],"+
            "\"monsterExperience\":[{\"monsterId\":\"capture-hero\",\"experience\":"+MonsterGrowth.ExperienceForLevel(heroLevel)+"}],"+
            "\"inventory\":[{\"itemId\":\""+prism.Id+"\",\"count\":20}],\"divineCaptureFailures\":"+
            (failures>0?"[{\"monsterId\":\"capture-target\",\"failures\":"+failures+"}]":"[]")+"}");
        var world=new WorldSession(path);Check(world.LastError.Length==0,world.LastError);
        world.SelectMap(map);Check(world.VisitNode(map,"wild",0)==NodeVisitResult.Battle,world.LastError);
        return new Fixture{World=world,Battle=world.CreateBattle(hero.Id,new[]{hero,enemy},seed),Map=map,Hero=hero,Enemy=enemy,Prism=prism};
    }
    private static MonsterDefinition Monster(string id)
    {
        var monster=ScriptableObject.CreateInstance<MonsterDefinition>();monster.Id=id;monster.DisplayName=id;
        monster.EvolutionFront=new Sprite[3];monster.SkillProgression=new[]{BattleSkills.ForElement(MapElement.Grass)[0].Id};return monster;
    }
    private static void Near(double actual,double expected,string message)=>Check(Math.Abs(actual-expected)<.0000001,message+" ("+actual+" vs "+expected+")");
    private static void Check(bool condition,string message) { _checks++;if(!condition)throw new InvalidOperationException(message); }
}
