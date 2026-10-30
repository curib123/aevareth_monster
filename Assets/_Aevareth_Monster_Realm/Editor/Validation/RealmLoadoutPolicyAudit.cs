using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;
namespace Aevareth.Editor
{
    /// <summary>Bounded explicit-library comparison; no granting skills, XP, saves or balance changes.</summary>
    public static class RealmLoadoutPolicyAudit
    {
        [Serializable] public sealed class Row {public string World,Library,LevelBand;public bool AssumesExplicitTraining;public RealmBalanceAudit.Trial Combat;}
        [Serializable] public sealed class Group {public string World,Library,LevelBand,Build;public int Battles,Wins,Stalls,IllegalActions;public float MeanTurns,MeanRemainingHp;}
        [Serializable] private sealed class Report
        {
            public string Note="Fixed tactical four-slot heuristic, not exhaustive optimal play or seed selection. Native-generated uses only actual seeded automatic known moves. Native-trained and counter-trained assume the player explicitly used existing free training on the selected eligible moves; these are not initially learned library claims. No inventory items, battle healing purchases, skill refill or extra EXP. All observations use the same normal BattleState and bot.";
            public int[] Seeds;public Group[] Groups;public Row[] Rows;
        }
        private static bool Damaging(BattleSkill skill)=>skill.Kind==SkillKind.Ranged||skill.Kind==SkillKind.Direct||skill.Kind==SkillKind.Debuff&&skill.PowerPercent>0;
        public static IReadOnlyList<BattleSkill> SelectEquipment(MonsterDefinition player,MonsterDefinition enemy,int level,string build,int seed,string library)
        {
            var stats=RealmBalanceAudit.StatsForAudit(player,level,build);List<BattleSkill> known;
            if(library=="native-generated")known=SkillLearning.Generate(player,level,stats,SkillLearning.Seed(seed,player.Id)).ToList();
            else if(library=="native-trained"||library=="counter-trained")known=BattleSkills.All.Where(s=>SkillLearning.Eligible(s,player,level,stats,library=="native-trained")).ToList();
            else throw new ArgumentException("Unknown explicitly labelled audit library.",nameof(library));
            var result=new List<BattleSkill>();Action<BattleSkill> add=s=>{if(s!=null&&result.Count<4&&!result.Contains(s))result.Add(s);};
            Func<BattleSkill,double> hit=s=>s.PowerPercent*Elements.EffectivenessPercent(s.Element,enemy.Element);
            var strongest=known.Where(Damaging).OrderByDescending(hit).ThenByDescending(s=>s.Element==player.Element).ThenBy(s=>s.Id,StringComparer.Ordinal).FirstOrDefault();add(strongest);
            bool sustain=build=="balanced"||build=="defence";
            var direct=known.Where(s=>s.Kind==SkillKind.Direct&&s.UnlockLevel<40&&!result.Contains(s))
                .OrderByDescending(s=>hit(s)*(sustain&&s.Behavior==SkillBehavior.Drain?1.3:1)).ThenBy(s=>s.Id,StringComparer.Ordinal).FirstOrDefault();
            add(direct??known.Where(s=>Damaging(s)&&s.UnlockLevel<40&&!result.Contains(s)).OrderByDescending(hit).FirstOrDefault());
            // Full shields are preferred for guardian burst; a generated cleansing shield remains legal when it is the only known shield.
            add(known.Where(s=>s.Kind==SkillKind.Shield).OrderByDescending(s=>s.Behavior!=SkillBehavior.Cleanse).ThenByDescending(s=>s.Element==player.Element).ThenBy(s=>s.Id,StringComparer.Ordinal).FirstOrDefault());
            // A highest-level Sunder is not automatically the best fourth slot against a heavy telegraphed opening.
            add(known.Where(s=>s.Kind==SkillKind.Debuff&&!result.Contains(s)).OrderByDescending(s=>s.Status==StatusKind.Weaken?3:s.Status==StatusKind.Poison?2:1).ThenByDescending(hit).ThenBy(s=>s.Id,StringComparer.Ordinal).FirstOrDefault()
                ??known.FirstOrDefault(s=>s.Kind==SkillKind.Buff&&!result.Contains(s)));
            foreach(var skill in known)if(skill.UnlockLevel<40)add(skill);
            if(result.Count!=4||result.Count(s=>s.UnlockLevel>=40)>1||result.Any(s=>!known.Contains(s)||!SkillLearning.Eligible(s,player,level,stats)))throw new InvalidOperationException("Audit selected illegal or unlearned equipment.");
            return result.AsReadOnly();
        }
        public static void Run()
        {
            string output=Environment.GetEnvironmentVariable("AEVARETH_REALM_OUTPUT");if(string.IsNullOrWhiteSpace(output))output="C:/Users/studi/aevareth-sigil-validation/Logs/RealmExpansion";
            output=Path.GetFullPath(output);RealmBalanceAudit.ValidateTarget(Path.GetFullPath(Path.Combine(Application.dataPath,"..")),PlayerSettings.companyName,PlayerSettings.productName,output);
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Run the audit in the idle validation Editor.");
            string source=Path.Combine(output,"realm-balance-audit.json");if(!File.Exists(source))throw new InvalidOperationException("Run the current canonical balance audit first.");
            var campaign=JsonUtility.FromJson<RealmBalanceAudit.Report>(File.ReadAllText(source));var rows=new List<Row>();int[] seeds={0,7,47,143,2026};
            foreach(string world in new[]{"zephyr-heights","umbral-hollow"})
            {
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+world+".asset");if(map==null)throw new InvalidOperationException("Missing audited map: "+world);
                var boss=map.Nodes.Single(n=>n.Id=="guardian");
                foreach(string starter in new[]{"leafkit","aquafin","flampio"})
                {
                    var player=AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/"+starter+".asset");
                    foreach(string band in new[]{"equal-boss-level","solo-main-path","party3-earned-rest"})
                    {
                        int level=band=="equal-boss-level"?boss.Level:campaign.Campaigns.Single(c=>c.Policy==(band=="solo-main-path"?"expanded-solo":"expanded-party3-free-earned-rest")).Worlds.Single(w=>w.World==world).ActiveBeforeGuardian;
                        foreach(string build in new[]{"none","balanced","offence","defence"})foreach(int seed in seeds)foreach(string library in new[]{"native-generated","native-trained","counter-trained"})
                        {
                            var skills=SelectEquipment(player,boss.TrainerMonster,level,build,seed,library);
                            var result=RealmBalanceAudit.SimulateWithEquipment(player,boss.TrainerMonster,level,boss.Level,build,boss.Strategy,boss.DifficultyTier,seed,120,true,skills);
                            result.Scenario="tactical-library:"+world+":"+library;
                            rows.Add(new Row{World=world,Library=library,LevelBand=band,AssumesExplicitTraining=library!="native-generated",Combat=result});
                        }
                    }
                }
            }
            if(rows.Count!=1080)throw new InvalidOperationException("The bounded policy matrix omitted a case.");
            var groups=rows.GroupBy(r=>r.World+"|"+r.Library+"|"+r.LevelBand+"|"+r.Combat.Build).Select(g=>new Group{World=g.First().World,Library=g.First().Library,LevelBand=g.First().LevelBand,Build=g.First().Combat.Build,
                Battles=g.Count(),Wins=g.Count(r=>r.Combat.Victory),Stalls=g.Count(r=>r.Combat.Stalled),IllegalActions=g.Sum(r=>r.Combat.IllegalActions),MeanTurns=(float)g.Average(r=>r.Combat.Turns),MeanRemainingHp=(float)g.Average(r=>r.Combat.PlayerHp/(double)r.Combat.PlayerMaxHp)}).ToArray();
            Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"realm-loadout-policy-audit.json"),JsonUtility.ToJson(new Report{Seeds=seeds,Groups=groups,Rows=rows.ToArray()},true));
            Debug.Log("Explicit-library tactical comparison recorded1080actual seeded battles; no gameplay or saved knowledge was changed.");
        }
    }
}
