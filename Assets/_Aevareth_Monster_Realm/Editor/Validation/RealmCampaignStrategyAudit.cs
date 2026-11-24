using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Simulates campaign decisions through WorldSession and its real battle commands, without course physics.</summary>
    public static class RealmCampaignStrategyAudit
    {
        public enum Strategy { MainStory, Balanced, OptionalQuests, Practice }
        private const string Data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
        private static readonly DateTime TrialTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        [Serializable]
        public sealed class Report
        {
            public string Policy, Starter, Blocker;
            public int Seed, StartingPrisms, OpeningCoins, OpeningCrystals;
            public bool Completed, ShopPurchasesAllowed;
            public WorldResult[] Worlds;
        }

        [Serializable]
        public sealed class WorldResult
        {
            public string World;
            public int Coins, Crystals, BattleXp, QuestXp, CatchUpXp, Camps, Jobs, Investigations, Chests, PracticeWins;
            public int CoinBalance, CrystalBalance, ShopCoinsSpent;
            // Wild battles fought in earlier worlds to level benched companions after a lost required fight.
            public int TrainingBattles, TrainingWins, TrainingXp;
            public string[] Party, RemainingItems;
            public BattleResult[] Battles;
        }

        [Serializable]
        public sealed class BattleResult
        {
            public string Location, Opponent, Lead, Outcome;
            public int AttemptsAtLocation, EnemyLevel, LeadLevel, LeadHp, LeadMaxHp, Turns, Xp, Coins, SkillUses, PrismsUsed, HealingUsed;
            public int[] EnemyLevels, PartyLevels;
        }

        [Serializable]
        private sealed class ReportSet
        {
            public Report[] Runs;
        }

        public static void Run()
        {
            string output = RealmBalanceAudit.ReadOnlyOutputPath();
            var reports = new List<Report>();
            foreach (Strategy policy in Enum.GetValues(typeof(Strategy)))
            foreach (string starter in new[] { "leafkit", "aquafin", "flampio" })
            foreach (int seed in new[] { 7, 43, 109 })
                reports.Add(Simulate(policy, starter, seed));
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output, "realm-campaign-strategies.json"),
                JsonUtility.ToJson(new ReportSet { Runs = reports.ToArray() }, true));
            Debug.Log($"Campaign strategy audit completed {reports.Count(report => report.Completed)}/{reports.Count} journeys.");
        }

        public static Report Simulate(Strategy policy, string starter, int seed) =>
            Simulate(policy, starter, seed, allowShopPurchases: true);

        public static Report Simulate(Strategy policy, string starter, int seed, bool allowShopPurchases) =>
            WithJourney(policy, starter, seed, journey => journey.Play(), allowShopPurchases);

        // The physical PlayMode fixture supplies an approach for every stop in its loaded course.
        public static void ReachHiddenRefuge(string worldId,
            Action<WorldSession, MapDefinition, MapNodeDefinition> approach)
        {
            WithJourney(Strategy.MainStory, "leafkit", 7, journey =>
            {
                var report = journey.Play(worldId, approach);
                journey.ReachHiddenRefuge(worldId, report.Blocker);
                return report;
            });
        }

        private static T WithJourney<T>(Strategy policy, string starter, int seed, Func<Journey, T> play,
            bool allowShopPurchases = true)
        {
            if (!JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a batch Editor with AEVARETH_TEST_SESSION.");
            if (seed <= 0) throw new ArgumentOutOfRangeException(nameof(seed));
            string directory = JourneySavePaths.DirectoryPath;
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, "campaign-strategy-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                return play(new Journey(path, policy, starter, seed, allowShopPurchases));
            }
            finally { File.Delete(path); }
        }

        private sealed class Journey
        {
            private readonly WorldSession _session;
            private readonly Strategy _policy;
            private readonly string _starter;
            private readonly int _seed;
            private readonly bool _allowShopPurchases;
            private readonly RealmAdventureCatalog _catalog = RealmAdventureCatalog.Load();
            private readonly CommerceCatalog _commerce = CommerceCatalog.Load();
            private readonly MapDefinition[] _maps = RealmAdventureContent.WorldIds
                .Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Data + "Maps/" + id + ".asset")).ToArray();
            private readonly MonsterDefinition[] _monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Data + "Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .OrderBy(monster => monster.Id, StringComparer.Ordinal).ToArray();
            private readonly List<WorldResult> _worlds = new List<WorldResult>();
            private readonly List<BattleResult> _battles = new List<BattleResult>();
            private MapDefinition _map;
            private WorldResult _result;
            private Action<WorldSession, MapDefinition, MapNodeDefinition> _approach;
            private int _coinsAtEntry, _crystalsAtEntry;

            public Journey(string path, Strategy policy, string starter, int seed, bool allowShopPurchases)
            {
                _policy = policy; _starter = starter; _seed = seed;
                _allowShopPurchases = allowShopPurchases;
                var fresh = new WorldSession(path, () => TrialTime);
                if (!fresh.TryInitializeAdventure(_catalog, _commerce, starter, _monsters))
                    throw new InvalidOperationException(fresh.LastError);
                // Pin the generated journey seed after the real starter kit is saved and before learning any moves.
                string document = File.ReadAllText(path);
                var seedField = new Regex(@"(""skillSeed""\s*:\s*)[0-9]+");
                if (seedField.Matches(document).Count != 1)
                    throw new InvalidOperationException("The fresh journey did not save a unique skill seed.");
                File.WriteAllText(path, seedField.Replace(document,
                    match => match.Groups[1].Value + seed.ToString(CultureInfo.InvariantCulture), 1));
                _session = new WorldSession(path, () => TrialTime);
            }

            public Report Play(string refugeWorldId = null, Action<WorldSession, MapDefinition, MapNodeDefinition> approach = null)
            {
                Require(_session.TryInitializeAdventure(_catalog, _commerce, _starter, _monsters));
                Require(_session.EnsureStarterLevel(_starter, _monsters));
                _session.SelectMap(_maps[0]);
                var report = new Report
                {
                    Policy = _policy.ToString(), Starter = _starter, Seed = _seed,
                    OpeningCoins = _session.Progress.Coins,
                    OpeningCrystals = _session.Progress.Crystals,
                    ShopPurchasesAllowed = _allowShopPurchases,
                    StartingPrisms = _commerce.Items.Where(item => item.IsPrism).Sum(item => _session.Progress.GetItemCount(item.Id))
                };
                for (int step = 0; step < 400 && !PostgameRules.LegacyAdventureComplete(_session.Progress); step++)
                {
                    var map = _maps.Single(candidate => candidate.Id == _session.Progress.CurrentMapId);
                    if (_map != map) BeginWorld(map);
                    _approach = map.Id == refugeWorldId ? approach : null;
                    var next = ExplorationGuidance.Destination(_session, map) ?? ExplorationGuidance.NextStep(_session, map);
                    if (next == null)
                    {
                        report.Blocker = map.Id + ": " + _session.GetQuestObjective();
                        break;
                    }
                    if (_approach != null && next.Trigger == NodeTrigger.Boss) return report;
                    var stop = ChooseOptional(next) ?? next;
                    if (stop.Trigger == NodeTrigger.Portal)
                    {
                        Reach(stop);
                        Require(_session.TryUsePortal(map, stop, _maps.Single(target => target.Id == stop.TargetWorldId)));
                        FinishWorld();
                        continue;
                    }
                    var activity = _session.GetAdventureActivity(map, stop);
                    bool encounter = activity?.Kind == AdventureKind.Challenge ||
                        activity == null && (stop.Trigger == NodeTrigger.Trainer || stop.Trigger == NodeTrigger.Wild || stop.Trigger == NodeTrigger.Boss);
                    if (encounter)
                    {
                        // The introductory meadow is attempted at its earned level and carried health.
                        if (map != _maps[0] || stop.Id != "wild-meadow" || Attempts(stop) > 0) RestBefore(stop);
                        PrepareParty(stop);
                    }
                    Reach(stop);
                    if (!Visit(stop, activity, stop != next))
                    {
                        string outcome = _battles.Last().Outcome;
                        if (outcome != "stalled" && (stop != next && !IsJobEncounter(stop) || Attempts(stop) < (stop == next ? RequiredFightAttempts : 3)))
                        {
                            // Battle EXP goes only to companions who fight, so a lost story fight sends the bench to train.
                            if (stop == next && outcome == "defeat") TrainBench(stop);
                            continue;
                        }
                        report.Blocker = map.Id + "/" + stop.Id + ": " + outcome;
                        break;
                    }
                }
                FinishWorld();
                report.Completed = PostgameRules.LegacyAdventureComplete(_session.Progress);
                if (!report.Completed && report.Blocker == null) report.Blocker = "The journey exceeded its decision limit.";
                report.Worlds = _worlds.ToArray();
                return report;
            }

            public void ReachHiddenRefuge(string worldId, string blocker)
            {
                if (_map?.Id != worldId || _approach == null || blocker != null)
                    throw new InvalidOperationException("Could not reach " + worldId + ": " + blocker);
                var refuge = _map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
                var gate = _map.Nodes.Single(node => node.Id == "wild-ruins");
                for (int attempt = 0; attempt < 3 && !_session.Progress.HasCompleted(_map.Id, gate.Id); attempt++)
                {
                    RestBefore(gate);
                    PrepareParty(gate);
                    Reach(gate);
                    Visit(gate, _session.GetAdventureActivity(_map, gate), false);
                }
                if (!_session.Progress.HasCompleted(_map.Id, gate.Id))
                    throw new InvalidOperationException(worldId + "/" + gate.Id + " must be won to open the hidden refuge.");
                if (!_session.IsNodeVisible(_map, refuge) || !_session.CanReachPlatformerLocation(_map, refuge, out _))
                    throw new InvalidOperationException(worldId + "/" + refuge.Id + " did not open after the ruins battle.");
                _approach(_session, _map, refuge);
            }

            private void BeginWorld(MapDefinition map)
            {
                _map = map;
                _result = new WorldResult { World = map.Id };
                _coinsAtEntry = _session.Progress.Coins;
                _crystalsAtEntry = _session.Progress.Crystals;
                _battles.Clear();
                _worlds.Add(_result);
                var arrival = _session.GetCurrentNode(map);
                if (arrival?.Trigger == NodeTrigger.None && !_session.Progress.HasCompleted(map.Id, arrival.Id))
                    Require(_session.CompleteNode(map, arrival));
            }

            private void FinishWorld()
            {
                if (_result == null || _result.Battles != null) return;
                _result.CoinBalance = _session.Progress.Coins;
                _result.CrystalBalance = _session.Progress.Crystals;
                _result.Coins = _result.CoinBalance - _coinsAtEntry;
                _result.Crystals = _result.CrystalBalance - _crystalsAtEntry;
                _result.Jobs = _catalog.Quests.Count(quest => quest.MapId == _map.Id && _session.IsLocalJobFinished(quest));
                _result.Investigations = OptionalInvestigations().Count(quest => quest.ActivityIds.All(_session.IsAdventureComplete));
                _result.Party = _session.GetEquippedMonsters(_starter, _monsters)
                    .Select(monster => monster.Id + ":" + _session.Progress.GetMonsterLevel(monster.Id)).ToArray();
                _result.RemainingItems = _session.Progress.Inventory.OrderBy(item => item.Key, StringComparer.Ordinal)
                    .Select(item => item.Key + ":" + item.Value).ToArray();
                _result.Battles = _battles.ToArray();
            }

            private MapNodeDefinition ChooseOptional(MapNodeDefinition next)
            {
                if (_policy == Strategy.OptionalQuests)
                {
                    foreach (var quest in _catalog.Quests.Where(quest => quest.MapId == _map.Id && quest.IsLocalJob && !quest.Retired))
                    {
                        var node = _map.Nodes.FirstOrDefault(candidate => candidate.Id == _session.NextLocalJobNode(quest));
                        if (node != null && CanVisit(node)) return node;
                    }
                    if (next.Trigger == NodeTrigger.Boss || next.Trigger == NodeTrigger.Portal)
                    {
                        foreach (var quest in OptionalInvestigations())
                        {
                            var id = quest.ActivityIds.FirstOrDefault(activityId => !_session.IsAdventureComplete(activityId));
                            if (id == null) continue;
                            var step = _catalog.FindActivity(id);
                            var node = _map.Nodes.FirstOrDefault(candidate => candidate.Id == step.NodeId);
                            if (node != null && CanVisit(node) && _session.GetAdventureActivity(_map, node) == step &&
                                ExplorationGuidance.HasUnfinishedInteraction(_session, _map, node)) return node;
                        }
                    }
                }
                // Optional combat and rewards are a deliberate detour once the shrine objective opens.
                if (next.Trigger != NodeTrigger.Boss && next.Trigger != NodeTrigger.Portal) return null;
                if (_policy == Strategy.Balanced)
                {
                    if (_result.Chests == 0)
                    {
                        var chest = _map.Nodes.FirstOrDefault(node => node.Trigger == NodeTrigger.Treasure &&
                            ExplorationGuidance.HasUnfinishedInteraction(_session, _map, node) && CanVisit(node));
                        if (chest != null) return chest;
                    }
                    if (!_battles.Any(battle => battle.Location.StartsWith("roaming-wild-", StringComparison.Ordinal)))
                    {
                        var habitat = _map.Nodes.FirstOrDefault(node => node.Id.StartsWith("roaming-wild-", StringComparison.Ordinal) &&
                            node.IsFiniteWild && _session.HasNodeEvent(_map, node) && CanVisit(node));
                        if (habitat != null) return habitat;
                    }
                    var main = _catalog.Chapters.Single(chapter => chapter.MapId == _map.Id).MainActivityIds;
                    if (!_battles.Any(battle => !main.Any(id => _catalog.FindActivity(id).NodeId == battle.Location) &&
                        _map.Nodes.Any(node => node.Id == battle.Location && node.Trigger == NodeTrigger.Trainer)))
                        return _map.Nodes.Where(node => node.Trigger == NodeTrigger.Trainer && CanVisit(node) &&
                                ExplorationGuidance.HasUnfinishedInteraction(_session, _map, node) &&
                                !_session.Progress.HasCompleted(_map.Id, node.Id))
                            .OrderBy(node => node.Level).FirstOrDefault();
                }
                if (_policy == Strategy.Practice)
                {
                    var reserve = _map.Nodes.Single(node => node.PracticeReserve);
                    if (Attempts(reserve) < 3 && CanVisit(reserve)) return reserve;
                    return _map.Nodes.FirstOrDefault(node => reserve.PrerequisiteNodeIds.Contains(node.Id) &&
                        !_session.Progress.HasCompleted(_map.Id, node.Id) && Attempts(node) < 3 &&
                        CanVisit(node) && _session.HasNodeEvent(_map, node));
                }
                return null;
            }

            private bool CanVisit(MapNodeDefinition node) =>
                _session.IsNodeVisible(_map, node) && _session.CanReachPlatformerLocation(_map, node, out _);

            private IEnumerable<RealmQuest> OptionalInvestigations() => _catalog.Quests.Where(quest =>
                quest.MapId == _map.Id && quest.Optional && !quest.IsLocalJob && !quest.Retired &&
                quest.ActivityIds.All(id => _catalog.FindActivity(id)?.Postgame == false));

            private bool IsJobEncounter(MapNodeDefinition node) => _catalog.Quests.Any(quest =>
                quest.MapId == _map.Id && quest.IsLocalJob && quest.EncounterNodeIds.Contains(node.Id));

            private int Attempts(MapNodeDefinition node) => _battles.Count(battle => battle.Location == node.Id);

            private void RestBefore(MapNodeDefinition node)
            {
                // GetAdventureActivity resolves explicit current-world bindings and filters retired camps.
                var camps = _map.Nodes.Select(stop => (Node: stop, Activity: _session.GetAdventureActivity(_map, stop)))
                    .Where(camp => camp.Activity?.Kind == AdventureKind.Camp && !camp.Activity.Postgame &&
                        PostgameRules.HasFlags(_session.Progress, camp.Activity.RequiredFlags) && CanVisit(camp.Node)).ToArray();
                var camp = camps.FirstOrDefault(candidate => candidate.Activity.Id == _map.Id + "-camp-" + node.Id);
                if (camp.Node == null)
                    camp = camps.OrderBy(candidate => (candidate.Node.FieldPosition - node.FieldPosition).sqrMagnitude).FirstOrDefault();
                if (camp.Node == null) return;
                Reach(camp.Node);
                ResolveActivity(camp.Activity);
            }

            private void PrepareParty(MapNodeDefinition node)
            {
                var lead = _session.GetBattleReadyMonster(_starter, _monsters);
                if (lead == null) return;
                if (node.Trigger != NodeTrigger.Trainer && node.Trigger != NodeTrigger.Boss)
                {
                    Train(lead);
                    return;
                }
                if (!node.TryGetTrainerTeam(out var team, out string error)) throw new InvalidOperationException(error);
                var party = _session.GetEquippedMonsters(_starter, _monsters);
                foreach (var member in party)
                {
                    Train(member);
                    EquipForEncounter(member, team);
                }
                if (Attempts(node) > 0 && party.Count > 1)
                {
                    var tactics = party.Where(member => member != lead && _session.CanBattleWith(member.Id, _starter, _monsters))
                        .OrderByDescending(member => _session.Progress.GetMonsterStats(member).Offence *
                            _session.Progress.GetEquippedSkills(member).Where(skill => skill != null && skill.DealsDamage)
                                .Select(skill => DamageRank(skill, team)).DefaultIfEmpty(10000).Max()).FirstOrDefault();
                    if (tactics != null) Require(_session.TrySetActiveMonster(tactics.Id, _starter, _monsters));
                }
            }

            private void Train(MonsterDefinition monster)
            {
                while (_session.Progress.GetFreeStatPoints(monster) > 0)
                {
                    var spent = _session.Progress.GetAllocation(monster.Id);
                    var stat = spent.Offence <= spent.Defence + spent.Hp ? MonsterStat.Offence :
                        spent.Defence <= spent.Hp ? MonsterStat.Defence : MonsterStat.Hp;
                    Require(_session.TryAllocateStat(monster.Id, stat, _starter, _monsters));
                }
            }

            private void EquipForEncounter(MonsterDefinition monster, TrainerTeamMember[] team)
            {
                var available = _session.Progress.GetKnownSkillIds(monster).Select(BattleSkills.Find).ToArray();
                var shield = available.Where(skill => skill.Kind == SkillKind.Shield)
                    .OrderByDescending(skill => skill.ShieldHpPercent).FirstOrDefault();
                var wanted = available.Where(skill => skill.DealsDamage).OrderByDescending(skill => DamageRank(skill, team))
                    .Take(shield == null ? 4 : 3).ToList();
                if (shield != null) wanted.Add(shield);
                foreach (var receipt in _session.GetPendingProgression(new[] { monster }))
                {
                    foreach (var evolution in receipt.Evolutions)
                        Require(_session.TryCompleteEvolution(monster.Id, evolution.Stage));
                    foreach (var skill in receipt.NewSkills)
                    {
                        bool needsChoice = _session.GetPendingSkillUnlockSlot(monster.Id, skill.Id) == WorldSession.PendingSkillChoice;
                        Require(_session.TryRevealSkillUnlock(monster.Id, skill.Id));
                        if (!needsChoice) continue;
                        var equipped = _session.Progress.GetEquippedSkills(monster);
                        int slot = wanted.Contains(skill)
                            ? Enumerable.Range(0, equipped.Count).First(index => !wanted.Contains(equipped[index]))
                            : WorldSession.PendingSkillChoice;
                        Require(_session.TryResolveSkillUnlock(monster.Id, skill.Id, slot,
                            slot >= 0 ? equipped[slot]?.Id : null, _starter, _monsters));
                    }
                }
                foreach (var skill in wanted)
                {
                    var equipped = _session.Progress.GetEquippedSkills(monster);
                    if (equipped.Contains(skill)) continue;
                    int slot = Enumerable.Range(0, equipped.Count).First(index => !wanted.Contains(equipped[index]));
                    if (_session.Progress.GetItemCount(ItemIds.LearnSkillItem) == 0)
                    {
                        if (!_allowShopPurchases) continue;
                        var item = _commerce.FindItem(ItemIds.LearnSkillItem);
                        if (_session.Progress.Coins < item.Price) continue;
                        int before = _session.Progress.Coins;
                        Require(_session.TryPurchaseItem(_commerce, item.Id, 1, Token()));
                        _result.ShopCoinsSpent += before - _session.Progress.Coins;
                    }
                    Require(_session.TryLearnSkill(monster.Id, skill.Id, slot, equipped[slot]?.Id, _starter, _monsters, Token()));
                }
            }

            private static int DamageRank(BattleSkill skill, TrainerTeamMember[] team) =>
                skill.PowerPercent * team.Sum(member => Elements.EffectivenessPercent(skill.Element, member.Monster.Element)) / team.Length;

            private void Reach(MapNodeDefinition node)
            {
                _approach?.Invoke(_session, _map, node);
                if (_session.GetCurrentNode(_map) == node) return;
                Require(_session.TryBeginPlatformerTravel(_map, node.Id));
                Require(_session.ArriveAtNode());
            }

            private bool Visit(MapNodeDefinition node, AdventureActivity activity, bool optional)
            {
                if (activity != null && activity.Kind != AdventureKind.Challenge)
                {
                    ResolveActivity(activity);
                    return true;
                }
                int attempt = Attempts(node) + 1;
                int seed = SkillLearning.Seed(_seed, _map.Id + "/" + node.Id + "/" + attempt);
                bool completed = _session.Progress.HasCompleted(_map.Id, node.Id);
                switch (_session.VisitNode(_map, node.Id, seed))
                {
                    case NodeVisitResult.Dialogue:
                        Require(_session.CompleteNode(_map, node));
                        return true;
                    case NodeVisitResult.Empty:
                        if (node.Trigger == NodeTrigger.Treasure && !completed && _session.Progress.HasCompleted(_map.Id, node.Id))
                            _result.Chests++;
                        return true;
                    case NodeVisitResult.Battle:
                        return Fight(node, attempt, seed, completed, optional);
                    default:
                        throw new InvalidOperationException(_map.Id + "/" + node.Id + ": " + _session.LastError);
                }
            }

            private void ResolveActivity(AdventureActivity activity)
            {
                var choices = activity.Choices.Where(choice => choice.Correct && PostgameRules.HasFlags(_session.Progress, choice.RequiredFlags));
                var selection = choices.FirstOrDefault(choice => choice.Id == "route-a") ?? choices.First();
                int priorXp = TotalXp();
                Require(_session.TryResolveAdventureActivity(_catalog, activity.Id, selection.Id, _starter, _monsters, Token()));
                if (activity.Kind == AdventureKind.Camp)
                {
                    _result.Camps++;
                    _result.CatchUpXp += TotalXp() - priorXp;
                }
                else _result.QuestXp += TotalXp() - priorXp;
            }

            private bool Fight(MapNodeDefinition node, int attempt, int seed, bool completed, bool optional)
            {
                var ready = _session.GetBattleReadyMonster(_starter, _monsters);
                if (ready == null)
                {
                    _session.CancelEncounter();
                    _battles.Add(new BattleResult { Location = node.Id, AttemptsAtLocation = attempt, Outcome = "no ready companion" });
                    return false;
                }
                int oldCoins = _session.Progress.Coins;
                // Compare XP on the participants only, excluding the starting XP of a new catch or Guardian reward.
                var before = _session.GetEquippedMonsters(_starter, _monsters)
                    .ToDictionary(monster => monster.Id, monster => _session.Progress.GetMonsterExperience(monster.Id));
                var battle = _session.CreateBattle(_starter, _monsters, seed);
                var result = new BattleResult
                {
                    Location = node.Id, Opponent = battle.EnemyMonster.Id, Lead = battle.PlayerMonster.Id,
                    AttemptsAtLocation = attempt, EnemyLevel = battle.EnemyLevel, LeadLevel = battle.GetPartyMember(0).Level,
                    LeadHp = battle.PlayerHp, LeadMaxHp = battle.PlayerMaxHp,
                    EnemyLevels = Enumerable.Range(0, battle.EnemyTeamCount).Select(index => battle.GetEnemyTeamMember(index).Level).ToArray(),
                    PartyLevels = Enumerable.Range(0, battle.PlayerPartyCount).Select(index => battle.GetPartyMember(index).Level).ToArray()
                };
                _battles.Add(result);
                bool capture = optional && _policy == Strategy.Balanced && !completed && node.IsFiniteWild &&
                    before.Count < WorldSession.PartyCapacity && battle.EnemyMonster.Id != _starter &&
                    !_session.Progress.CapturedMonsterIds.Contains(battle.EnemyMonster.Id);
                for (int commands = 0; commands < 180 && !battle.IsOver; commands++) Turn(battle, result, capture);
                result.Turns = battle.TurnNumber;
                if (!battle.IsOver)
                {
                    result.Outcome = "stalled";
                    return false;
                }
                result.Outcome = battle.Captured ? "captured" : battle.Victory ? "victory" : "defeat";
                result.Xp = before.Sum(member => _session.Progress.GetMonsterExperience(member.Key) - member.Value);
                result.Coins = _session.Progress.Coins - oldCoins;
                _result.BattleXp += result.Xp;
                if (node.PracticeReserve && completed && battle.Victory) _result.PracticeWins++;
                if (battle.Captured && capture || node.Trigger == NodeTrigger.Boss && battle.Victory &&
                    before.Count < WorldSession.PartyCapacity && _session.Progress.CapturedMonsterIds.Contains(battle.EnemyMonster.Id))
                    Require(_session.TryEquipMonster(battle.EnemyMonster.Id, _starter, _monsters));
                return battle.Victory || battle.Captured;
            }

            private const int TrainingBattleLimit = 2000;
            // A required story fight is retried after each bench-training detour, as a determined player would.
            private const int RequiredFightAttempts = 5;
            private int _trainingBattles;

            /// <summary>
            /// The grinding detour a player takes after losing a required fight: the strongest benched companions lead
            /// replayable wild battles in the highest unlocked world they can handle until they reach the failed team's support level.
            /// </summary>
            private void TrainBench(MapNodeDefinition failed)
            {
                if (!failed.TryGetTrainerTeam(out var team, out string error)) throw new InvalidOperationException(error);
                var home = _map;
                int attempts = Attempts(failed);
                var party = _session.GetEquippedMonsters(_starter, _monsters);
                var lead = party.OrderByDescending(member => _session.Progress.GetMonsterLevel(member.Id)).First();
                int support = team.Length > 1 ? team.Skip(1).Max(member => member.Level) + 2 : team[0].Level - 8;
                int target = Math.Min(MonsterGrowth.MaxLevel, support + 6 * (attempts - 1));
                // The lost fight usually leaves the bench fainted; each training fight rests at a camp first.
                var trainees = party.Where(member => member != lead)
                    .OrderByDescending(member => _session.Progress.GetMonsterLevel(member.Id)).Take(attempts).ToList();
                int experience = TotalXp();
                foreach (var trainee in trainees) Grind(trainee, target, home);
                if (_map != home) EnterForTraining(home);
                _result.TrainingXp += TotalXp() - experience;
                Require(_session.TrySetActiveMonster(lead.Id, _starter, _monsters));
            }

            private void Grind(MonsterDefinition trainee, int target, MapDefinition home)
            {
                int homeIndex = Array.IndexOf(_maps, home);
                while (_session.Progress.GetMonsterLevel(trainee.Id) < target && _trainingBattles < TrainingBattleLimit)
                {
                    int level = _session.Progress.GetMonsterLevel(trainee.Id);
                    // Each world's one replayable habitat is its practice reserve. Train in the highest unlocked world
                    // whose reserve is at most three levels above the trainee, else in the first world.
                    var world = _maps.Take(homeIndex + 1).Where(_session.IsWorldUnlocked)
                        .LastOrDefault(map => Reserve(map).Level <= level + 3) ?? _maps[0];
                    EnterForTraining(world);
                    var reserve = Reserve(world);
                    var node = _session.IsUnlocked(world, reserve) ? reserve : world.Nodes.FirstOrDefault(candidate =>
                        reserve.PrerequisiteNodeIds.Contains(candidate.Id) && !_session.Progress.HasCompleted(world.Id, candidate.Id));
                    if (node == null || !_session.HasNodeEvent(world, node) || !CanVisit(node))
                        throw new InvalidOperationException(world.Id + " has no practice habitat for training " + trainee.Id + ".");
                    TrainingFight(trainee, world, node);
                }
            }

            private static MapNodeDefinition Reserve(MapDefinition map) => map.Nodes.Single(node => node.PracticeReserve);

            private void EnterForTraining(MapDefinition map)
            {
                Require(_session.TryEnterWorld(map));
                _map = map;
            }

            private void TrainingFight(MonsterDefinition trainee, MapDefinition world, MapNodeDefinition node)
            {
                RestBefore(node);
                Require(_session.TrySetActiveMonster(trainee.Id, _starter, _monsters));
                PrepareParty(node);
                // Evolve, learn and equip the trainee's new moves against this habitat, as a player would between fights.
                var foe = node.WildPool?.FirstOrDefault(monster => monster != null) ?? world.EncounterPool?.FirstOrDefault(monster => monster != null);
                if (foe != null) EquipForEncounter(trainee, new[] { new TrainerTeamMember { Monster = foe, Level = node.Level } });
                Reach(node);
                int seed = SkillLearning.Seed(_seed, "training/" + world.Id + "/" + node.Id + "/" + _trainingBattles);
                if (_session.VisitNode(world, node.Id, seed) != NodeVisitResult.Battle)
                    throw new InvalidOperationException(world.Id + "/" + node.Id + ": " + _session.LastError);
                var battle = _session.CreateBattle(_starter, _monsters, seed);
                var receipt = new BattleResult();
                for (int commands = 0; commands < 180 && !battle.IsOver; commands++) Turn(battle, receipt, false, useItems: false);
                if (!battle.IsOver) throw new InvalidOperationException(world.Id + "/" + node.Id + ": a training battle stalled.");
                _trainingBattles++;
                _result.TrainingBattles++;
                if (battle.Victory || battle.Captured) _result.TrainingWins++;
            }

            private void Turn(BattleState battle, BattleResult result, bool capture, bool useItems = true)
            {
                if (battle.NeedsPlayerReplacement)
                {
                    int slot = Enumerable.Range(0, battle.PlayerPartyCount).First(battle.CanSwitchPlayer);
                    Require(_session.TrySwitchBattleMonster(battle, slot, Token(), battle.TurnNumber));
                    return;
                }
                if (capture && result.PrismsUsed < 2)
                {
                    var prism = _commerce.Items.Where(item => item.IsPrism && _session.BattleItemUseError(battle, item).Length == 0)
                        .OrderByDescending(item => _session.PrismCaptureChance(battle, item)).FirstOrDefault();
                    if (prism != null)
                    {
                        int basicDamage = Math.Max(1, battle.PlayerAttack - battle.EnemyDefence / 2);
                        if (battle.EnemyHp * 2 <= battle.EnemyMaxHp || basicDamage >= battle.EnemyHp)
                        {
                            Require(_session.TryCapturePrism(battle, prism.Id, Token(), battle.TurnNumber));
                            result.PrismsUsed++;
                        }
                        else Require(_session.TryBattleAttack(battle));
                        return;
                    }
                }
                if (useItems && battle.PlayerHp * 4 < battle.PlayerMaxHp)
                {
                    var medicine = _commerce.Items.Where(item => item.Effect == ItemEffect.Heal)
                        .OrderBy(item => item.Percent).FirstOrDefault(item =>
                            _session.BattleItemUseError(battle, item, battle.ActivePlayerIndex).Length == 0);
                    if (medicine != null)
                    {
                        Require(_session.TryUseBattleItem(battle, medicine, Token()));
                        result.HealingUsed++;
                        return;
                    }
                }
                int skill = RealmBalanceAudit.ChooseMove(battle, battle.PlayerMonster.Passive, battle.EnemyMonster.Passive);
                int usesBefore = skill < 0 ? 0 : battle.GetSkillUses(skill);
                Require(_session.TryExecuteBattleCommand(battle, skill < 0 ? BattleCommandKind.Attack : BattleCommandKind.Skill,
                    skill, Token(), battle.TurnNumber));
                if (skill >= 0) result.SkillUses += usesBefore - battle.GetSkillUses(skill);
            }

            private int TotalXp() => _session.Progress.MonsterExperience.Values.Sum();
            private static string Token() => Guid.NewGuid().ToString("N");

            private void Require(bool success)
            {
                if (!success) throw new InvalidOperationException((_map?.Id ?? _starter) + " " +
                    (_map == null ? "" : _session.GetCurrentNode(_map)?.Id) + ": " + _session.LastError);
            }
        }
    }
}
