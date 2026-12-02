using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using UnityEngine;

public static partial class BattleDomainChecks
{
    // This is a prepared strategy using only the first three wilds before the automatic Guardian:
    // finish the tutorial alone, recruit native companions, spend earned points, rest, and buy one heal.
    // The native EditMode test also verifies these stops precede the Guardian in the saved scene.
    // It deliberately does not promise an untrained, underlevel solo starter a boss victory.
    private static void VerdantGuardianReadinessChecks()
    {
        string text = File.ReadAllText(AdventureData + "Maps/verdant-reach.asset");
        string Node(string id) => Regex.Match(text, @"(?ms)^  - Id: " + Regex.Escape(id) + @"\r?\n.*?(?=^  - Id:|^  Routes:)").Value;
        int Field(string block, string name) => int.Parse(Regex.Match(block, @"(?m)^    " + name + @": (\d+)").Groups[1].Value);
        foreach (var entry in new[] { (Node: "gameplay-wild-001", Species: "barkskip", Level: 5),
            (Node: "gameplay-wild-002", Species: "bramblekin", Level: 6), (Node: "gameplay-wild-003", Species: "leafkit", Level: 7) })
        {
            string native = Node(entry.Node);
            string guid = Regex.Match(File.ReadAllText(AdventureData + "Monsters/" + entry.Species + ".asset.meta"), @"(?m)^guid: (\w+)").Groups[1].Value;
            Require(Field(native, "Level") == entry.Level && native.Contains("FixedMonster: {fileID: 11400000, guid: " + guid),
                "preparation uses the authored species and level at " + entry.Node);
            Require(native.Contains("    StandaloneGameplay: 1") && native.Contains("    PrerequisiteNodeIds: []"),
                "preparation companion has no later quest prerequisite: " + entry.Node);
        }
        var guardianBlock = Node("guardian");
        var budget = Regex.Match(text, @"(?ms)^  - NodeId: guardian\r?\n.*?(?=^  - NodeId:|^  [A-Z])").Value;
        Require(Field(budget, "HpPercent") == 100 && Field(budget, "OffencePercent") == 90 && Field(budget, "DefencePercent") == 90,
            "the introductory Guardian keeps full HP with one modest explicit attack/defence budget");
        var map = ScriptableObject.CreateInstance<MapDefinition>(); map.Id = "verdant-reach";
        map.ChallengeBudgets = new[] { new EncounterStatBudget { NodeId = "guardian", HpPercent = Field(budget, "HpPercent"),
            OffencePercent = Field(budget, "OffencePercent"), DefencePercent = Field(budget, "DefencePercent") } };
        var enemy = LoadAuthoredMonster("tuskroot");
        var guardian = new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, TrainerMonster = enemy,
            Level = Field(guardianBlock, "Level"), Strategy = (EnemyStrategy)Field(guardianBlock, "Strategy"), DifficultyTier = Field(guardianBlock, "DifficultyTier") };
        var enemyStats = GameBalance.Current.EnemyStats(map, guardian, enemy, guardian.Level);
        Require(enemyStats.MaxHp == 124 && enemyStats.Offence == 18 && enemyStats.Defence == 10, "authored Guardian strength regression");
        var heal = CommerceCatalog.CreateDefaults().FindItem(ItemIds.GreaterVitalDraught);
        string treasure = File.ReadAllText(AdventureData + "Treasure/verdant-reach-treasure.asset");
        string treasureGuid = Regex.Match(File.ReadAllText(AdventureData + "Treasure/verdant-reach-treasure.asset.meta"), @"(?m)^guid: (\w+)").Groups[1].Value;
        Require(Node("gameplay-chest-001").Contains("RandomTreasureRewards: {fileID: 11400000, guid: " + treasureGuid),
            "the accessible first chest actually uses the budgeted reward table");
        int minimumChestCoins = int.Parse(Regex.Match(treasure, @"(?m)^  MinimumCoins: (\d+)").Groups[1].Value);
        Require(minimumChestCoins + Field(Node("gameplay-wild-006"), "RewardCoins") >= heal.Price,
            "one guaranteed chest reward plus tutorial coins afford one healing item");
        foreach (string starterId in new[] { "leafkit", "aquafin", "flampio" })
        for (int seed = 1; seed <= 64; seed++)
        {
            var starter = PreparedGuardianMember(LoadAuthoredMonster(starterId), 11);
            var party = starterId == "leafkit"
                ? new[] { starter, PreparedGuardianMember(LoadAuthoredMonster("bramblekin"), 6) }
                : new[] { starter, PreparedGuardianMember(LoadAuthoredMonster("leafkit"), 7), PreparedGuardianMember(LoadAuthoredMonster("barkskip"), 5) };
            var lead = party[0];
            var battle = new BattleState(lead.Definition, enemy, true, seed, lead.Level, guardian.Level,
                playerStats: lead.Stats, equippedSkills: lead.Skills, enemyStats: enemyStats,
                strategy: guardian.Strategy, difficultyTier: guardian.DifficultyTier);
            battle.ConfigurePlayerParty(party);
            int items = 1;
            while (!battle.IsOver && battle.TurnNumber < 80)
            {
                if (battle.NeedsPlayerReplacement)
                {
                    int next = Enumerable.Range(0, battle.PlayerPartyCount).FirstOrDefault(battle.CanSwitchPlayer, -1);
                    Require(next >= 0 && battle.TrySwitchPlayer(next), "prepared party uses a legal replacement");
                    continue;
                }
                int incoming = GuardianIntentDamage(battle, battle.PlayerMonster.Passive, enemy.Passive);
                if (items > 0 && battle.PlayerHp <= battle.PlayerMaxHp / 2 && battle.PlayerHp <= incoming * 2)
                {
                    Require(battle.TryUseItem(heal), "prepared party spends a real healing turn");
                    items--;
                    continue;
                }
                int move = GuardianMove(battle, battle.PlayerMonster.Passive, enemy.Passive);
                if (move < 0) battle.Attack(false);
                else Require(battle.TryUseSkill(move), "prepared party uses a legal learned move");
            }
            Require(battle.Victory, "finite prepared route beats the Guardian: " + starterId + "/seed=" + seed);
        }
    }

    private static BattlePartyMember PreparedGuardianMember(MonsterDefinition monster, int level)
    {
        int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront.Length));
        var allocation = new StatAllocation { Offence = points * 35 / 100, Defence = points * 25 / 100, Critical = points / 10 };
        allocation.Hp = points - allocation.Offence - allocation.Defence - allocation.Critical;
        var stats = MonsterStats.For(monster, level, allocation);
        var skills = SkillLearning.Generate(monster, level, stats, SkillLearning.Seed(1, monster.Id)).Take(4).ToArray();
        return new BattlePartyMember(monster, level, stats.MaxHp, stats, skills);
    }
    // Freeze the existing Editor audit's legal tactical policy in this data-only host, which cannot
    // load UnityEditor. These decisions consume real move uses, switches, items and enemy turns.
    private static bool GuardianDamaging(BattleSkill skill) => skill.Kind == SkillKind.Ranged || skill.Kind == SkillKind.Direct ||
        skill.Kind == SkillKind.Debuff && skill.PowerPercent > 0;
    private static int GuardianMove(BattleState battle,PassiveKind playerPassive,PassiveKind enemyPassive)
    {
        int best=-1,bestDamage=1;int basic=Math.Max(1,battle.PlayerAttack-battle.EnemyDefence/2);double bestScore=Math.Max(0,basic-battle.EnemyShield)+Math.Min(basic,battle.EnemyShield)*.75;int incoming=GuardianIntentDamage(battle,playerPassive,enemyPassive);
        for(int i=0;i<battle.Skills.Count;i++)if(battle.CanUseSkill(i))bestDamage=Math.Max(bestDamage,Math.Max(0,battle.PreviewSkillDamage(i)-battle.EnemyShield));
        int estimatedRounds=Math.Min(5,Math.Max(1,(int)Math.Ceiling(battle.EnemyHp/(double)bestDamage)));
        for(int i=0;i<battle.Skills.Count;i++)
        {
            if(!battle.CanUseSkill(i))continue;var skill=battle.Skills[i];int raw=battle.PreviewSkillDamage(i),damage=Math.Max(0,raw-battle.EnemyShield);double score=damage+Math.Min(raw,battle.EnemyShield)*.75;
            if(skill.Behavior==SkillBehavior.Shatter)score=raw+battle.EnemyShield*.8;
            if(GuardianDamaging(skill)&&raw>=battle.EnemyHp+(skill.Behavior==SkillBehavior.Shatter?0:battle.EnemyShield))return i;
            if(skill.Behavior==SkillBehavior.Drain)score+=Math.Min(battle.PlayerMaxHp-battle.PlayerHp,damage/5)*.9;
            if(skill.Kind==SkillKind.Shield&&battle.PlayerShield==0)
            {
                score=Math.Min(battle.PlayerMaxHp*.30,incoming*Math.Min(2,estimatedRounds))*.8;
                if(battle.PlayerHp<=incoming)score+=bestDamage+1000;
                if(skill.Behavior==SkillBehavior.Cleanse&&(battle.GetStatusTurns(false,StatusKind.Poison)>0||battle.GetStatusTurns(false,StatusKind.Weaken)>0||battle.GetStatusTurns(false,StatusKind.Sunder)>0))score+=incoming+bestDamage;
                if(battle.PlayerHp>incoming*2&&skill.Behavior!=SkillBehavior.Cleanse)score=0;
            }
            if(skill.Status!=StatusKind.None&&battle.GetStatusTurns(skill.Kind!=SkillKind.Buff,skill.Status)==0)
            {
                if(skill.Status==StatusKind.Poison)score+=battle.EnemyMaxHp*.05*Math.Min(skill.DurationTurns,estimatedRounds);
                else if(skill.Status==StatusKind.Weaken)score+=incoming*.25*Math.Min(2,estimatedRounds);
                else if(skill.Status==StatusKind.Empower)score+=bestDamage*.30*Math.Max(0,Math.Min(2,estimatedRounds-1));
                else if(skill.Status==StatusKind.Focus)score+=bestDamage*.075*Math.Max(0,Math.Min(2,estimatedRounds-1));
                else if(skill.Status==StatusKind.Sunder)score+=battle.EnemyDefence*.125*Math.Min(2,estimatedRounds);
                else if(skill.Status==StatusKind.Guard&&battle.PlayerHp<incoming*3)score+=battle.PlayerDefence*.25*Math.Min(2,estimatedRounds);
            }
            if(score>bestScore){bestScore=score;best=i;}
        }
        // Neutral basic strikes preserve finite uses only when no legal move offers more useful effect.
        return best;
    }

    private static int GuardianIntentDamage(BattleState battle,PassiveKind playerPassive,PassiveKind enemyPassive)
    {
        var move=battle.EnemyIntentSkill;bool damaging=move==null||GuardianDamaging(move);long offence=battle.EnemyAttack;
        if(enemyPassive==PassiveKind.Momentum&&(long)battle.EnemyHp*2>battle.EnemyMaxHp)offence=(offence*110+50)/100;
        if(battle.GetStatusTurns(true,StatusKind.Empower)>0)offence=(offence*130+50)/100;
        if(battle.GetStatusTurns(true,StatusKind.Weaken)>0)offence=Math.Max(1,(offence*75+50)/100);
        if(enemyPassive==PassiveKind.LastStand&&(long)battle.EnemyHp*100<battle.EnemyMaxHp*35L)offence=(offence*120+50)/100;
        long defence=battle.PlayerDefence;if(move!=null&&move.Behavior==SkillBehavior.Piercing)defence/=2;
        int effectiveness=move==null?100:Elements.EffectivenessPercent(move.Element,battle.PlayerElement);
        long damage=damaging?Math.Max(GameBalance.Current.MinimumDamage,(offence*(move==null?100:move.PowerPercent)*effectiveness+5000)/10000-defence*GameBalance.Current.DamageDefencePercent/100):0;
        if(playerPassive==PassiveKind.Stonehide&&damage>0)damage=Math.Max(1,(damage*90+50)/100);
        double expected=damage*(1+battle.EnemyCriticalChance*(GameBalance.Current.CriticalPercent/100.0-1));
        expected=Math.Max(0,expected-battle.PlayerShield);
        if(battle.GetStatusTurns(false,StatusKind.Poison)>0)expected+=Math.Max(1,battle.PlayerMaxHp/20);
        return (int)Math.Min(int.MaxValue,Math.Ceiling(expected));
    }

}
