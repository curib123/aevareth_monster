using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit read-only seeded domain simulation; never enters Play Mode or uses player saves.</summary>
    public static class RealmBalanceAudit
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private const string ValidationProject="C:/Users/studi/aevareth-sigil-validation";
        private static readonly int[] Levels={1,10,20,40,80,100};
        private static readonly int[] Seeds={0,7,47,143,2026};
        private static readonly string[] Builds={"none","balanced","offence","defence"};
        private static readonly string[] Starters={"leafkit","aquafin","flampio"};
        [Serializable] public sealed class Trial
        {
            public string Scenario,Player,Enemy,Build,Strategy;
            public int Seed,PlayerLevel,EnemyLevel,Turns,UsesSpent,BasicStrikes,IllegalActions,MinimumRemainingUses;
            public int PlayerHp,EnemyHp,PlayerMaxHp,EnemyMaxHp,PlayerOffence,PlayerDefence,EnemyOffence,EnemyDefence,Experience;
            public bool Victory,Stalled;
            public int ShieldActions,BuffActions,DebuffActions,DrainActions,EnemyUsesSpent,EnemyBasicStrikes,EnemyShieldActions,EnemyBuffActions,EnemyDebuffActions,EnemyDrainActions;
            public MoveUse[] Moves;
        }
        [Serializable] public sealed class MoveUse {public string Id,Kind,Behavior;public int Started,Spent,Remaining;}
        [Serializable] public sealed class Trials {public Trial[] Rows;}
        [Serializable] public sealed class Summary
        {
            public string Group;public int Battles,Wins,Losses,Stalls,IllegalActions,MinimumTurns,MaximumTurns;
            public float ObservedWinFraction,MeanTurns,MedianTurns,MeanUses,MeanBasicStrikes,MeanRemainingHpFraction;
        }
        [Serializable] public sealed class CaptureRow
        {
            public string Prism,Target;public int Rarity;public float Resistance;public bool Legendary;
            public double FullHp,HalfHp,OneHp,WeakenedExpectedAttempts,WeakenedAttemptsFor90Percent;
        }
        [Serializable] public sealed class RoleBound
        {
            public string Species;public int Level,Budget;public float OffenceRatio,DefenceRatio,HpRatio;public bool Bounded;
        }
        [Serializable] public sealed class CampaignWorld
        {
            public string World;public int GuardianLevel,ActiveBeforeGuardian,MainActivities,RequiredWitnessActivities,TrialVictories,OriginalVictories;
            public int QuestExperience,RawQuestExperience,BattleExperience,AppliedExperience,DiscardedAtCap,CatchUpExperience;public int[] PartyLevels,PartyExperience;
        }
        [Serializable] public sealed class Campaign
        {
            public string Policy;public CampaignWorld[] Worlds;public int OriginalVictories,TrialVictories,Activities,FirstCapWorld=-1;
        }
        [Serializable] public sealed class Report
        {
            public string Unity,Identity,TimestampUtc,BotPolicy,CampaignOrder,Limitations,RulesResource;
            public int Species,Worlds,MaximumRounds,UniqueCapturePairs,ProbabilityObservations;
            public int[] Levels,Seeds;public string[] Builds,Findings,UsedPlayerSkillIds,UnusedPlayerSkillIds;
            public Summary[] Summaries,SpeciesSummaries;public RoleBound[] RoleBounds;public CaptureRow[] Captures;public Campaign[] Campaigns;
        }

        public static void ValidateTarget(string project,string company,string product,string output)
        {
            string resolved=Path.GetFullPath(project).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(resolved,Path.GetFullPath(ValidationProject),StringComparison.OrdinalIgnoreCase)||company!="CodexValidation"||product!="AevarethExplorationValidated")
                throw new InvalidOperationException("Balance audit requires the disposable validation project and validation save identity.");
            string destination=Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string assets=Path.Combine(resolved,"Assets"),productionAssets=Path.GetFullPath("C:/Users/studi/aevareth_monster/Assets");
            if(string.Equals(destination,assets,StringComparison.OrdinalIgnoreCase)||destination.StartsWith(assets+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
                string.Equals(destination,productionAssets,StringComparison.OrdinalIgnoreCase)||destination.StartsWith(productionAssets+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Balance audit output must be outside Assets.");
        }

        [MenuItem("Aevareth/Validation/Realm Balance Audit")]
        public static void Run()
        {
            string output=ReadOnlyOutputPath();
            var maps=RealmAdventureContent.WorldIds.Select(id=>AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/"+id+".asset")).ToArray();
            if(maps.Any(m=>m==null))throw new InvalidOperationException("The ten canonical maps must be authored before the audit.");
            var species=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"/Data/Adventure/Monsters"}).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(m=>m!=null&&m.Type==MonsterType.Common)
                .OrderBy(m=>(int)m.Element).ThenBy(m=>m.Id,StringComparer.Ordinal).ToArray();
            if(species.Length!=50||species.Select(m=>m.Id).Distinct(StringComparer.Ordinal).Count()!=50)throw new InvalidOperationException("Audit needs all fifty canonical unique species.");
            var catalog=RealmAdventureCatalog.Load();if(catalog==null)throw new InvalidOperationException("Build the realm adventure resource before the audit.");
            var expected=RealmAdventureContent.CreateDefaults();
            try
            {
                if(catalog.Activities.Length!=expected.Activities.Length||catalog.Chapters.Any(c=>!c.MainActivityIds.SequenceEqual(expected.Chapters.Single(e=>e.MapId==c.MapId).MainActivityIds)))
                    throw new InvalidOperationException("The authored catalog does not match current content. Rebuild it before measuring balance.");
            }
            finally{UnityEngine.Object.DestroyImmediate(expected);}
            ValidateFirstClearBattles(catalog,maps);
            var campaigns=new[]{CampaignAudit(catalog,maps,"expanded-solo",1,true),CampaignAudit(catalog,maps,"expanded-party3-round-robin",3,true),CampaignAuditWithCatchUp(catalog,maps,"expanded-party3-free-earned-rest",3,true,true),CampaignAudit(catalog,maps,"original-51-only",1,false)};
            var trials=new List<Trial>();
            foreach(var monster in species)
            {
                int world=Array.FindIndex(maps,m=>m.Element==monster.Element);var pool=maps[world].EncounterPool;
                int role=Array.FindIndex(pool,m=>m!=null&&m.Id==monster.Id);if(role<0)throw new InvalidOperationException("A canonical species is absent from its native habitat: "+monster.Id);
                MonsterDefinition other=maps[(world+5)%10].EncounterPool[role%maps[(world+5)%10].EncounterPool.Length];
                foreach(int level in Levels)foreach(string build in Builds)foreach(int seed in Seeds)
                {
                    var mirror=Simulate(monster,monster,level,level,build,EnemyStrategy.Balanced,1,seed,120,false);mirror.Scenario="native-mirror";trials.Add(mirror);
                    var cross=Simulate(monster,other,level,level,build,(EnemyStrategy)(world%5),1,seed,120,false);cross.Scenario="other-realm-role-peer";trials.Add(cross);
                }
            }
            foreach(string starter in Starters)foreach(var map in maps)
            {
                var player=species.Single(m=>m.Id==starter);var boss=map.Nodes.Single(n=>n.Id=="guardian");
                int campaignLevel=campaigns[0].Worlds.Single(w=>w.World==map.Id).ActiveBeforeGuardian;
                foreach(string build in Builds)foreach(int seed in Seeds)foreach(bool campaign in new[]{false,true})
                {
                    var row=SimulateGuardian(map,boss,player,campaign?campaignLevel:boss.Level,build,seed);
                    row.Scenario=(campaign?"starter-at-campaign-level:":"starter-at-boss-level:")+map.Id;trials.Add(row);
                }
            }
            var bounds=species.SelectMany(m=>Levels.Select(level=>Bounds(m,level))).ToArray();var captures=CaptureAudit();
            var findings=new List<string>();
            foreach(var campaign in campaigns.Where(c=>c.Policy!="original-51-only"))
            {
                if(campaign.FirstCapWorld>=0&&campaign.FirstCapWorld<9)findings.Add(campaign.Policy+" reaches level100 by realm "+(campaign.FirstCapWorld+1)+"; flat quest EXP and battle density need a regional EXP budget before final tuning.");
                foreach(var w in campaign.Worlds.Where(w=>w.ActiveBeforeGuardian-w.GuardianLevel>8))findings.Add(campaign.Policy+" reaches "+w.World+" guardian at active level"+w.ActiveBeforeGuardian+" versus guardian"+w.GuardianLevel+". Compare main reward budgets and original encounter levels together.");
            }
            if(trials.Any(t=>t.IllegalActions>0)||bounds.Any(b=>!b.Bounded))findings.Add("Invariant failure: inspect illegal bot actions or effective-stat bounds before using outcome comparisons.");
            if(trials.Any(t=>t.Stalled))findings.Add("Some seeded matches reached the120-round cap; report stalls separately from losses and inspect native sustain/defence matchups.");
            findings.Add("Retuning node levels requires pending encounter-level compatibility so an existing saved battle keeps its accepted capture initialization and result EXP level.");
            var report=new Report{Unity=Application.unityVersion,Identity=PlayerSettings.companyName+"/"+PlayerSettings.productName,TimestampUtc=DateTime.UtcNow.ToString("O"),
                Species=species.Length,Worlds=maps.Length,MaximumRounds=120,UniqueCapturePairs=100,ProbabilityObservations=captures.Length*3,Levels=Levels,Seeds=Seeds,Builds=Builds,
                RulesResource=GameBalance.ResourcePath,BotPolicy="Native seeded generated learnset; enemy equips four actual moves; visible enemy intent power/status/passives inform survival estimates; four slots chosen for high damage, a sustainable direct move and shield/debuff; legal finite uses; finishing hit, survival shield/cleanse, drain and status estimates; neutral basic strike after useful moves deplete. Enemy uses actual deterministic authored strategy and bounded training. Full HP/uses reset only between independent trials; no items or cross-element manual training.",
                CampaignOrder="The current campaign follows the saved MainActivityIds and their prerequisite activity/choice closure. The original 51-fight row is a historical comparison. The three-companion projection rotates active recipients and applies the configured entry and Guardian camp floors in its earned-rest variant. This projection assumes every scheduled battle is won and excludes shared EXP, capture and loot.",
                Limitations="Seeded bot observations are reproducible comparisons, not optimal-play or statistical win-rate certification. Solo path is optimistic successful-first-attempt completion with free rest and no optional/postgame/repeat encounters. World travel feasibility is owned by content graph validation. Fixed-HP capture attempt estimates assume independent rolls and exclude changing HP, stock and enemy responses. Several level1builds coincide because their point budget is zero. No human hours, mobile performance, audio or subjective difficulty claim.",
                Findings=findings.ToArray(),UsedPlayerSkillIds=trials.SelectMany(t=>t.Moves).Where(m=>m.Spent>0).Select(m=>m.Id).Distinct(StringComparer.Ordinal).OrderBy(id=>id,StringComparer.Ordinal).ToArray(),
                UnusedPlayerSkillIds=BattleSkills.All.Select(s=>s.Id).Except(trials.SelectMany(t=>t.Moves).Where(m=>m.Spent>0).Select(m=>m.Id),StringComparer.Ordinal).OrderBy(id=>id,StringComparer.Ordinal).ToArray(),
                Summaries=Summarize(trials),SpeciesSummaries=Summarize(trials,true),RoleBounds=bounds,Captures=captures,Campaigns=campaigns};
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"realm-balance-audit.json"),JsonUtility.ToJson(report,true));
            File.WriteAllText(Path.Combine(output,"realm-balance-trials.json"),JsonUtility.ToJson(new Trials{Rows=trials.ToArray()},true));
            File.WriteAllText(Path.Combine(output,"realm-balance-settings.json"),JsonUtility.ToJson(GameBalance.Current,true));
            Debug.Log("Realm balance audit wrote "+trials.Count+" seeded battle simulations, "+captures.Length*3+" capture probabilities and "+campaigns.Length+" campaign curves to "+output);
        }

        internal static string ReadOnlyOutputPath()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_REALM_OUTPUT");
            if (string.IsNullOrWhiteSpace(output))
                output = Path.Combine(Application.dataPath, "..", "Logs", "RealmBalance");
            string destination = Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string assets = Path.GetFullPath(Application.dataPath);
            if (string.Equals(destination, assets, StringComparison.OrdinalIgnoreCase) ||
                destination.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Balance audit output must be outside Assets.");
            return destination;
        }

        public static void ValidateFirstClearBattles(RealmAdventureCatalog catalog, MapDefinition[] maps)
        {
            foreach (var map in maps)
            {
                var chapter = catalog.Chapters.Single(candidate => candidate.MapId == map.Id);
                var battles = chapter.MainActivityIds.Select(catalog.FindActivity)
                    .Where(activity => activity?.Kind == AdventureKind.Challenge)
                    .Select(activity => map.Nodes.SingleOrDefault(node => node.Id == activity.NodeId)).ToArray();
                if (battles.Length != 2 || battles[0] == null || battles[1] == null ||
                    (battles[0].Trigger != NodeTrigger.Wild && battles[0].Trigger != NodeTrigger.Trainer) ||
                    battles[1].Trigger != NodeTrigger.Boss || battles[1].Id != "guardian")
                    throw new InvalidOperationException(map.Id + " must bind both canonical first-clear battles.");
            }
        }

        public static MonsterStats StatsForAudit(MonsterDefinition monster,int level,string build)=>MonsterStats.For(monster,level,Allocation(monster,level,build));
        public static Trial Simulate(MonsterDefinition player,MonsterDefinition enemy,int playerLevel,int enemyLevel,string build,EnemyStrategy strategy,int tier,int seed,int maximumRounds,bool boss)
            =>SimulateCore(player,enemy,playerLevel,enemyLevel,build,strategy,tier,seed,maximumRounds,boss,null);
        public static Trial SimulateGuardian(MapDefinition map,MapNodeDefinition guardian,MonsterDefinition player,int playerLevel,
            string build,int seed,IReadOnlyList<BattleSkill> equipment=null)
        {
            if(!guardian.TryGetTrainerTeam(out var team,out string error))throw new InvalidOperationException(error);
            var opponent=team[0];
            return SimulateCore(player,opponent.Monster,playerLevel,opponent.Level,build,guardian.Strategy,guardian.DifficultyTier,
                seed,120,true,equipment,GameBalance.Current.EnemyStats(map,guardian,opponent.Monster,opponent.Level));
        }
        private static Trial SimulateCore(MonsterDefinition player,MonsterDefinition enemy,int playerLevel,int enemyLevel,string build,EnemyStrategy strategy,int tier,int seed,int maximumRounds,bool boss,IReadOnlyList<BattleSkill> equipmentOverride,MonsterStats? encounterStats=null)
        {
            if(player==null||enemy==null||maximumRounds<1||maximumRounds>120)throw new ArgumentException("Simulation requires valid monsters and a cap of1–120 rounds.");
            playerLevel=MonsterGrowth.ClampLevel(playerLevel);enemyLevel=MonsterGrowth.ClampLevel(enemyLevel);
            MonsterStats stats=MonsterStats.For(player,playerLevel,Allocation(player,playerLevel,build));
            var skills=equipmentOverride??Equipment(player,playerLevel,stats,SkillLearning.Seed(seed,player.Id));
            var battle=new BattleState(player,enemy,boss,seed,playerLevel,enemyLevel,null,stats,skills,null,SkillLearning.Seed(seed,enemy.Id),encounterStats??GameBalance.Current.EnemyStats(enemy,enemyLevel,strategy,tier),strategy,tier);
            var row=new Trial{Player=player.Id,Enemy=enemy.Id,Build=build,Strategy=strategy.ToString(),Seed=seed,PlayerLevel=playerLevel,EnemyLevel=enemyLevel,
                PlayerMaxHp=battle.PlayerMaxHp,EnemyMaxHp=battle.EnemyMaxHp,PlayerOffence=stats.Offence,PlayerDefence=stats.Defence,EnemyOffence=battle.EnemyAttack,EnemyDefence=battle.EnemyDefence};
            int initial=0;for(int i=0;i<skills.Count;i++)initial+=battle.GetSkillUses(i);
            while(!battle.IsOver&&battle.TurnNumber<maximumRounds)
            {
                int choice=ChooseMove(battle,player.Passive,enemy.Passive);
                if(choice<0){battle.Attack(false);row.BasicStrikes++;}
                else if(!battle.TryUseSkill(choice)){row.IllegalActions++;battle.Attack(false);row.BasicStrikes++;}
                else{var used=skills[choice];if(used.Kind==SkillKind.Shield)row.ShieldActions++;if(used.Kind==SkillKind.Buff)row.BuffActions++;if(used.Kind==SkillKind.Debuff)row.DebuffActions++;if(used.Behavior==SkillBehavior.Drain)row.DrainActions++;}
                if(battle.LastEnemyActed){var used=battle.LastEnemySkill;if(used==null)row.EnemyBasicStrikes++;else{row.EnemyUsesSpent++;if(used.Kind==SkillKind.Shield)row.EnemyShieldActions++;if(used.Kind==SkillKind.Buff)row.EnemyBuffActions++;if(used.Kind==SkillKind.Debuff)row.EnemyDebuffActions++;if(used.Behavior==SkillBehavior.Drain)row.EnemyDrainActions++;}}
            }
            int remaining=0;row.MinimumRemainingUses=int.MaxValue;
            for(int i=0;i<skills.Count;i++){int uses=battle.GetSkillUses(i);remaining+=uses;row.MinimumRemainingUses=Math.Min(row.MinimumRemainingUses,uses);}
            row.Moves=skills.Select((skill,index)=>new MoveUse{Id=skill.Id,Kind=skill.Kind.ToString(),Behavior=skill.Behavior.ToString(),Started=skill.MaxUses,Remaining=battle.GetSkillUses(index),Spent=skill.MaxUses-battle.GetSkillUses(index)}).ToArray();
            if(row.EnemyUsesSpent>battle.EnemySkills.Sum(skill=>skill.MaxUses))row.IllegalActions++;
            row.UsesSpent=initial-remaining;row.Turns=battle.TurnNumber;row.Victory=battle.Victory;row.Stalled=!battle.IsOver;row.PlayerHp=battle.PlayerHp;row.EnemyHp=battle.EnemyHp;
            row.Experience=row.Victory?MonsterGrowth.RewardExperience(enemyLevel,boss,boss,playerLevel):0;return row;
        }

        private static StatAllocation Allocation(MonsterDefinition monster,int level,string build)
        {
            int points=MonsterGrowth.PointBudget(level,Math.Max(1,monster.EvolutionFront?.Length??1));
            if(build=="none")return default;if(build=="offence")return new StatAllocation{Offence=points};if(build=="defence")return new StatAllocation{Defence=points};
            if(build!="balanced")throw new ArgumentException("Unknown audit allocation build.",nameof(build));
            int offence=points*35/100,defence=points*25/100,critical=points/10;
            return new StatAllocation{Offence=offence,Defence=defence,Critical=critical,Hp=points-offence-defence-critical};
        }
        private static IReadOnlyList<BattleSkill> Equipment(MonsterDefinition monster,int level,MonsterStats stats,int seed)
        {
            var learned=SkillLearning.Generate(monster,level,stats,seed).ToList();var result=new List<BattleSkill>();
            var strongest=learned.Where(Damaging).OrderByDescending(s=>s.PowerPercent).FirstOrDefault();if(strongest!=null)result.Add(strongest);
            var sustained=learned.Where(s=>s.Kind==SkillKind.Direct&&!result.Contains(s)).OrderByDescending(s=>s.PowerPercent).FirstOrDefault()??learned.Where(s=>Damaging(s)&&!result.Contains(s)).OrderByDescending(s=>s.PowerPercent).FirstOrDefault();
            if(sustained!=null)result.Add(sustained);
            var shield=learned.FirstOrDefault(s=>s.Kind==SkillKind.Shield);if(shield!=null)result.Add(shield);
            var utility=learned.Where(s=>s.Kind==SkillKind.Debuff).OrderByDescending(s=>s.UnlockLevel).FirstOrDefault()??learned.FirstOrDefault(s=>s.Kind==SkillKind.Buff);
            if(utility!=null&&!result.Contains(utility))result.Add(utility);
            foreach(var skill in learned)if(result.Count<4&&!result.Contains(skill))result.Add(skill);
            if(result.Count==0)throw new InvalidOperationException("Audit equipment must contain an unlocked move.");return result.AsReadOnly();
        }
        private static bool Damaging(BattleSkill skill)=>skill.Kind==SkillKind.Ranged||skill.Kind==SkillKind.Direct||skill.Kind==SkillKind.Debuff&&skill.PowerPercent>0;
        internal static int ChooseMove(BattleState battle,PassiveKind playerPassive,PassiveKind enemyPassive)
        {
            int best=-1,bestDamage=1;int basic=Math.Max(1,battle.PlayerAttack-battle.EnemyDefence/2);double bestScore=Math.Max(0,basic-battle.EnemyShield)+Math.Min(basic,battle.EnemyShield)*.75;int incoming=PredictedIntentDamage(battle,playerPassive,enemyPassive);
            for(int i=0;i<battle.Skills.Count;i++)if(battle.CanUseSkill(i))bestDamage=Math.Max(bestDamage,Math.Max(0,battle.PreviewSkillDamage(i)-battle.EnemyShield));
            int estimatedRounds=Math.Min(5,Math.Max(1,(int)Math.Ceiling(battle.EnemyHp/(double)bestDamage)));
            for(int i=0;i<battle.Skills.Count;i++)
            {
                if(!battle.CanUseSkill(i))continue;var skill=battle.Skills[i];int raw=battle.PreviewSkillDamage(i),damage=Math.Max(0,raw-battle.EnemyShield);double score=damage+Math.Min(raw,battle.EnemyShield)*.75;
                if(skill.Behavior==SkillBehavior.Shatter)score=raw+battle.EnemyShield*.8;
                if(Damaging(skill)&&raw>=battle.EnemyHp+(skill.Behavior==SkillBehavior.Shatter?0:battle.EnemyShield))return i;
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

        private static int PredictedIntentDamage(BattleState battle,PassiveKind playerPassive,PassiveKind enemyPassive)
        {
            var move=battle.EnemyIntentSkill;bool damaging=move==null||Damaging(move);long offence=battle.EnemyAttack;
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

        private static RoleBound Bounds(MonsterDefinition monster,int level)
        {
            int budget=MonsterGrowth.PointBudget(level,Math.Max(1,monster.EvolutionFront?.Length??1));var basis=MonsterStats.For(monster,level);
            var offenceBuild=MonsterStats.For(monster,level,new StatAllocation{Offence=budget});var defenceBuild=MonsterStats.For(monster,level,new StatAllocation{Defence=budget});var hpBuild=MonsterStats.For(monster,level,new StatAllocation{Hp=budget});
            float offence=offenceBuild.Offence/(float)basis.Offence,defence=basis.Defence==0?1:defenceBuild.Defence/(float)basis.Defence,hp=hpBuild.MaxHp/(float)basis.MaxHp;
            bool fixedGains=offenceBuild.Offence-basis.Offence==budget&&defenceBuild.Defence-basis.Defence==budget&&hpBuild.MaxHp-basis.MaxHp==budget*5;
            return new RoleBound{Species=monster.Id,Level=level,Budget=budget,OffenceRatio=offence,DefenceRatio=defence,HpRatio=hp,Bounded=fixedGains};
        }
        private static CaptureRow[] CaptureAudit()
        {
            var rows=new List<CaptureRow>();foreach(var prism in Elements.All)foreach(var target in Elements.All)foreach(int rarity in new[]{0,2})foreach(float resistance in new[]{1f,3f})foreach(bool legendary in new[]{false,true})
            {
                double full=PrismRules.Chance(prism,target,100,100,rarity,resistance,legendary),half=PrismRules.Chance(prism,target,50,100,rarity,resistance,legendary),low=PrismRules.Chance(prism,target,1,100,rarity,resistance,legendary);
                double matching=PrismRules.Chance(target,target,1,100,rarity,resistance,legendary);
                if(legendary)
                {
                    if(full!=0||half!=0||matching<=0||matching>=1||low!=(prism==target?matching:0))
                        throw new InvalidOperationException("Legendary Prism eligibility invariant failed.");
                    if(prism!=target)continue;
                }
                else if(full<=0||low>=1||full>half||half>low||matching<low)
                    throw new InvalidOperationException("Capture monotonic/bounded invariant failed.");
                rows.Add(new CaptureRow{Prism=Elements.DisplayName(prism),Target=Elements.DisplayName(target),Rarity=rarity,Resistance=resistance,Legendary=legendary,FullHp=full,HalfHp=half,OneHp=low,WeakenedExpectedAttempts=1/low,WeakenedAttemptsFor90Percent=Math.Ceiling(Math.Log(.1)/Math.Log(1-low))});
            }
            return rows.ToArray();
        }
        private static Summary[] Summarize(IEnumerable<Trial> trials,bool bySpecies=false)=>trials.GroupBy(t=>t.Scenario+"|"+(bySpecies?t.Player+"|":"")+t.Build+"|level"+t.PlayerLevel).Select(g=>
        {
            var rows=g.ToArray();var turns=rows.Select(t=>t.Turns).OrderBy(t=>t).ToArray();int wins=rows.Count(t=>t.Victory);
            return new Summary{Group=g.Key,Battles=rows.Length,Wins=wins,Losses=rows.Count(t=>!t.Victory&&!t.Stalled),Stalls=rows.Count(t=>t.Stalled),IllegalActions=rows.Sum(t=>t.IllegalActions),MinimumTurns=turns[0],MaximumTurns=turns[turns.Length-1],
                ObservedWinFraction=wins/(float)rows.Length,MeanTurns=(float)rows.Average(t=>t.Turns),MedianTurns=(turns[(turns.Length-1)/2]+turns[turns.Length/2])*.5f,MeanUses=(float)rows.Average(t=>t.UsesSpent),MeanBasicStrikes=(float)rows.Average(t=>t.BasicStrikes),MeanRemainingHpFraction=(float)rows.Average(t=>t.PlayerHp/(double)t.PlayerMaxHp)};
        }).ToArray();

        private static bool IsMainTrial(MapNodeDefinition node)=>node.Id.StartsWith("adv-",StringComparison.Ordinal)&&node.Id.Contains("-act-")&&(node.Id.EndsWith("-trial-a",StringComparison.Ordinal)||node.Id.EndsWith("-trial-b",StringComparison.Ordinal));
        private sealed class CampaignSimulator
        {
            internal RealmAdventureCatalog Catalog;internal MapDefinition[] Maps;internal int[] Xp;internal bool Expanded,CatchUp;
            internal int Events;internal HashSet<string> Completed=new HashSet<string>(StringComparer.Ordinal),Flags=new HashSet<string>(StringComparer.Ordinal),Visiting=new HashSet<string>(StringComparer.Ordinal);
            internal CampaignWorld World;internal Campaign Result;
            internal void ApplyFloor(int level)
            {
                int floor=MonsterGrowth.ExperienceForLevel(level);
                for(int i=0;i<Xp.Length;i++)
                {
                    int add=Math.Max(0,floor-Xp[i]);Xp[i]+=add;World.CatchUpExperience+=add;
                }
            }
            internal void Award(int amount,bool quest)
            {int index=Events%Xp.Length,before=Xp[index];Xp[index]=(int)Math.Min(MonsterGrowth.MaxExperience,(long)Xp[index]+Math.Max(0,amount));World.AppliedExperience+=Xp[index]-before;World.DiscardedAtCap+=amount-(Xp[index]-before);if(quest)World.QuestExperience+=amount;else World.BattleExperience+=amount;Events++;}
            internal void Battle(MapDefinition map,MapNodeDefinition node)
            {
                string key=map.Id+"/"+node.Id;if(!Completed.Add(key))return;
                if(Expanded)foreach(string flag in node.AdventureRequiredFlags)Require(flag);
                int level=MonsterGrowth.LevelFromExperience(Xp[Events%Xp.Length]);bool trainer=node.Trigger==NodeTrigger.Trainer||node.Trigger==NodeTrigger.Boss;
                if(node.Id=="guardian")World.ActiveBeforeGuardian=level;
                Award(MonsterGrowth.RewardExperience(node.Level,trainer,node.Trigger==NodeTrigger.Boss,level),false);
                // In the Falling Star every mandatory fight is counted once as a campaign victory, even where it stands on a retired act's trial node.
                if(!Expanded&&IsMainTrial(node)){World.TrialVictories++;Result.TrialVictories++;}else{World.OriginalVictories++;Result.OriginalVictories++;}
                if(!string.IsNullOrEmpty(node.GrantedStoryFlag))Flags.Add(node.GrantedStoryFlag);
            }
            internal void Require(string flag)
            {
                if(string.IsNullOrEmpty(flag)||Flags.Contains(flag))return;
                if(flag.StartsWith("adventure-complete-",StringComparison.Ordinal))
                {
                    string id=flag.Substring("adventure-complete-".Length);var activity=Catalog.FindActivity(id);
                    if(activity!=null){Activity(activity,false);return;}
                    foreach(var map in Maps){var battle=map.Nodes.FirstOrDefault(n=>n.GrantedStoryFlag==flag);if(battle!=null){Battle(map,battle);return;}}
                    throw new InvalidOperationException("Unresolved required campaign flag: "+flag);
                }
                if(flag.StartsWith("adventure-choice-",StringComparison.Ordinal))throw new InvalidOperationException("Canonical campaign choice dependency was not satisfied: "+flag);
                // Legacy story flags are outside the XP model; their zero-EXP route is owned by graph validation.
                Flags.Add(flag);
            }
            internal void Activity(AdventureActivity activity,bool canonical)
            {
                if(Completed.Contains(activity.Id))return;if(activity.Postgame)throw new InvalidOperationException("Postgame activity entered mandatory campaign.");
                if(!Visiting.Add(activity.Id))throw new InvalidOperationException("Cyclic main activity prerequisite: "+activity.Id);
                foreach(string flag in activity.RequiredFlags)Require(flag);
                var choices=activity.Choices.Where(c=>c!=null&&c.Correct).ToArray();AdventureChoice selected=null;
                foreach(var choice in choices)
                {
                    bool possible=true;foreach(string flag in choice.RequiredFlags)
                    {if(flag.StartsWith("adventure-choice-",StringComparison.Ordinal)&&!Flags.Contains(flag)){possible=false;break;}}
                    if(!possible)continue;foreach(string flag in choice.RequiredFlags)Require(flag);selected=choice;break;
                }
                if(selected==null)throw new InvalidOperationException("No valid canonical choice for "+activity.Id);
                Completed.Add(activity.Id);Flags.Add(AdventureFlags.Done(activity.Id));Flags.Add(AdventureFlags.Choice(activity.Id,selected.Id));foreach(string flag in selected.GrantedFlags)Flags.Add(flag);
                World.RawQuestExperience+=activity.RewardExperience;if(activity.RewardExperience>0)Award(MonsterGrowth.RewardQuestExperience(activity.RewardExperience),true);Result.Activities++;
                if(canonical)World.MainActivities++;else World.RequiredWitnessActivities++;Visiting.Remove(activity.Id);
            }
        }
        public static Campaign CampaignAudit(RealmAdventureCatalog catalog,MapDefinition[] maps,string policy,int partySize,bool expanded)
            =>CampaignAuditWithCatchUp(catalog,maps,policy,partySize,expanded,false);
        private static Campaign CampaignAuditWithCatchUp(RealmAdventureCatalog catalog,MapDefinition[] maps,string policy,int partySize,bool expanded,bool catchUp)
        {
            if(catalog==null||maps==null||maps.Length!=10||partySize<1||partySize>3)throw new ArgumentException("Canonical campaign audit requires ten maps and one to three active recipients.");
            var sim=new CampaignSimulator{Catalog=catalog,Maps=maps,Xp=new int[partySize],Expanded=expanded,CatchUp=catchUp,Result=new Campaign{Policy=policy}};var worlds=new List<CampaignWorld>();
            sim.Xp[0] = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
            for(int world=0;world<maps.Length;world++)
            {
                var map=maps[world];sim.World=new CampaignWorld{World=map.Id,GuardianLevel=map.Nodes.Single(n=>n.Id=="guardian").Level};
                if(sim.CatchUp&&GameBalance.Current.EarnedCatchUpEnabled)sim.ApplyFloor(GameBalance.Current.CatchUpLevel(world));
                if(expanded)
                {
                    // The Falling Star: seven steps per world. The fought ones (a friendly duel and the Guardian) are battles; the rest are quest steps.
                    foreach(string id in catalog.Chapters.Single(c=>c.MapId==map.Id).MainActivityIds)
                    {
                        var step=catalog.FindActivity(id);
                        if(step.Kind==AdventureKind.Challenge)
                        {
                            if(step.NodeId=="guardian"&&sim.CatchUp&&GameBalance.Current.EarnedCatchUpEnabled)
                                sim.ApplyFloor(GameBalance.Current.GuardianReadyLevel(world));
                            sim.Battle(map,map.Nodes.Single(n=>n.Id==step.NodeId));
                            sim.Completed.Add(step.Id);sim.Flags.Add(AdventureFlags.Done(step.Id));sim.World.MainActivities++;
                        }
                        else sim.Activity(step,true);
                    }
                }
                else
                {
                    foreach(string id in new[]{"wild-meadow","wild-canopy","wild-ruins"})sim.Battle(map,map.Nodes.Single(n=>n.Id==id));
                    sim.Battle(map,map.Nodes.Single(n=>n.Id=="sentinel"));
                    if(world==1){var land=maps[0];sim.Battle(land,land.Nodes.Single(n=>n.Id=="root-warden"));}
                    sim.Battle(map,map.Nodes.Single(n=>n.Id=="guardian"));
                }
                sim.World.PartyExperience=(int[])sim.Xp.Clone();sim.World.PartyLevels=sim.Xp.Select(MonsterGrowth.LevelFromExperience).ToArray();worlds.Add(sim.World);
                if(sim.Result.FirstCapWorld<0&&sim.World.PartyLevels.Any(l=>l==100))sim.Result.FirstCapWorld=world;
            }
            sim.Result.Worlds=worlds.ToArray();if(sim.Result.OriginalVictories!=(expanded?20:51)||sim.Result.TrialVictories!=(expanded?0:sim.Result.TrialVictories))throw new InvalidOperationException("Campaign audit omitted or duplicated mandatory victories.");return sim.Result;
        }
    }
}
