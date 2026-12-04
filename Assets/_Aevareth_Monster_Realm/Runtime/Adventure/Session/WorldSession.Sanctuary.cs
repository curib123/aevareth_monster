using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class HealthData { public string monsterId; public int hp; }
        public bool CanBattleWith(string id, string starterId, MonsterDefinition[] catalog)
        {
            foreach (var monster in GetOwnedMonsters(starterId, catalog))
                if (monster.Id == id)
                {
                    if (!IsMonsterEquipped(id, starterId, catalog)) { LastError = "Equip this companion before entering battle."; return false; }
                    if (!string.IsNullOrEmpty(_loadError)) return FarmError(_loadError);
                    if (IsMonsterInBattle(id)) return FarmError("This companion is already in battle.");
                    if (IsMonsterRecoveringFromFaint(monster)) return FarmError("This companion must finish HP and skill recovery before battle.");
                    if (IsMonsterSleeping(monster)) return FarmError("This companion is sleeping and recovering. Wake it before battle.");
                    if (!IsReadyForBattle(monster)) return FarmError("Recover HP and skill charges before battle.");
                    LastError = string.Empty;
                    return true;
                }
            LastError = "Choose an owned companion from your collection."; return false;
        }
        public BattleState CreateBattle(string starterId, MonsterDefinition[] catalog, int seed)
        {
            if(Encounter!=null && ReferenceEquals(Encounter,_activeBattleEncounter) && _activeBattle!=null) return _activeBattle;
            if(HasPendingBattle)throw new InvalidOperationException("Resume the saved battle before creating another encounter.");
            if (!TryUpdateRecovery(starterId, catalog)) throw new InvalidOperationException(LastError);
            var monster = Encounter?.CompanionDefinition ?? GetBattleReadyMonster(starterId, catalog);
            if (monster == null) throw new InvalidOperationException("Wake a healthy equipped companion before battle.");
            if (!TryBindEncounterCompanion(monster.Id, starterId, catalog))throw new InvalidOperationException(LastError);
            var equipped = GetEquippedMonsters(starterId, catalog);
            var ready = new List<MonsterDefinition>();
            foreach (var member in equipped) if (IsReadyForBattle(member)) ready.Add(member);
            bool leadEquipped = false;
            foreach (var member in ready) if (member.Id == monster.Id) leadEquipped = true;
            if (!leadEquipped || Progress.GetMonsterHp(monster) <= 0) throw new InvalidOperationException("Choose a healthy equipped companion.");
            WorldProgress assigned = Progress.Copy();
            foreach (var member in ready)
            {
                assigned.MaterializeSkills(member);
                assigned.SetRecovery(member.Id, RecoveryNow, assigned.RecoveryFraction(member.Id), true);
            }
            if (IsEndlessSlot(Encounter.Map, Encounter.Node)) seed = EndlessSeed(Encounter.Map, Encounter.Node, "battle");
            var strategy = EncounterStrategy(Encounter.Map, Encounter.Node);
            int difficulty = EncounterDifficulty(Encounter.Map, Encounter.Node);
            int enemySkillSeed = SkillLearning.Seed(seed, Encounter.Enemy.Id);
            bool tutorialTarget = TutorialCaptureOffered && !HasUsedTutorialCapture &&
                Encounter.Enemy.Kind == MonsterKind.Wild && !OwnsOpponent(null);
            var enemyInstanceSkills = CanRollEncounterSkills(Encounter) && !tutorialTarget
                ? ElementalLearnsets.ForInstance(Encounter.Enemy, SkillLearning.Seed(assigned.SkillSeed, Encounter.InstanceId))
                : null;
            var pending=new BattleState(monster, Encounter.Enemy, Encounter.IsTrainer, seed,
                assigned.GetMonsterLevel(monster.Id), Encounter.Level, assigned.GetMonsterHp(monster),
                assigned.GetMonsterStats(monster), assigned.GetEquippedSkills(monster), assigned.GetBattleSkillUses(monster), enemySkillSeed,
                EncounterEnemyStats(Encounter.Enemy,Encounter.Level,strategy,difficulty,Encounter.Stage),
                strategy,difficulty,Encounter.Node.CaptureResistance,inventoryCaptureOnly:true,
                playerStage:assigned.GetMonsterStage(monster),enemyStage:Encounter.Stage,
                playerInstanceSkills:assigned.GetInstanceSkillUnlocks(monster.Id),enemyInstanceSkills:enemyInstanceSkills);
            var party = new List<BattlePartyMember>();
            AddBattlePartyMember(party, monster, assigned);
            foreach (var member in ready) if (member.Id != monster.Id) AddBattlePartyMember(party, member, assigned);
            pending.ConfigurePlayerParty(party);
            if (Encounter.IsTrainer)
            {
                if (!TryGetEncounterTeam(Encounter.Map, Encounter.Node, out var trainerTeam, out string error)) throw new InvalidOperationException(error);
                if (trainerTeam[0].Monster.Id != Encounter.Enemy.Id || trainerTeam[0].Level != Encounter.Level ||
                    trainerTeam[0].Monster.ResolveEvolutionStage(trainerTeam[0].Level, trainerTeam[0].Stage) != Encounter.Stage)
                    throw new InvalidOperationException("The trainer team changed before battle.");
                var enemies = new List<BattleEnemyMember>();
                for (int i = 0; i < trainerTeam.Length; i++)
                {
                    var member = trainerTeam[i];
                    int stage = member.Monster.ResolveEvolutionStage(member.Level, member.Stage);
                    int skillSeed = i == 0 ? pending.EnemySkillSeed : TrainerMemberSeed(seed, member.Monster.Id, i);
                    enemies.Add(new BattleEnemyMember(member.Monster, member.Level,
                        EncounterEnemyStats(member.Monster, member.Level, strategy, difficulty, stage, reserve: i > 0),
                        skillSeed, strategy, pending.DifficultyTier,
                        stage:stage));
                }
                pending.ConfigureTrainerTeam(enemies);
            }
            pending.SetDivineCaptureFailures(assigned.GetDivineCaptureFailures(Encounter.Enemy.Id));
            pending.SetEndlessChallenge(EncounterChallenge(Encounter.Map,Encounter.Node));
            OpenTutorialCaptureTarget(pending);
            if(!PrepareScenarioBattle(assigned))throw new InvalidOperationException(LastError);
            assigned.PendingItemBattle=MakeBattleCheckpoint(pending);
            if(!assigned.PendingItemBattle.IsValid)throw new InvalidOperationException("This encounter cannot be checkpointed safely.");
            if(!TrySave(assigned,battleCheckpoint:true))throw new InvalidOperationException(LastError);
            Progress=assigned;_committedItemBattle=null;_activeBattleEncounter=Encounter;_activeBattle=pending;return pending;
        }

        private static bool CanRollEncounterSkills(EncounterContext encounter) =>
            !encounter.IsTrainer && encounter.Node.Trigger == NodeTrigger.Wild && !encounter.Node.RequiresCapture &&
            string.IsNullOrEmpty(encounter.Node.ScenarioEncounterId);

        private static void AddBattlePartyMember(List<BattlePartyMember> party, MonsterDefinition monster, WorldProgress progress)
        {
            party.Add(new BattlePartyMember(monster, progress.GetMonsterLevel(monster.Id), progress.GetMonsterHp(monster),
                progress.GetMonsterStats(monster), progress.GetEquippedSkills(monster), progress.GetBattleSkillUses(monster),
                stage:progress.GetMonsterStage(monster),instanceSkills:progress.GetInstanceSkillUnlocks(monster.Id)));
        }

        private static int TrainerMemberSeed(int battleSeed,string monsterId,int slot) =>
            SkillLearning.Seed(battleSeed,monsterId+"/trainer/"+slot);
        public bool ResolveBattle(BattleState battle)
        {
            if(battle!=null&&ReferenceEquals(battle,_committedItemBattle)){LastError=string.Empty;return true;}
            if (battle == null || !ReferenceEquals(battle,_activeBattle) || !ReferenceEquals(Encounter,_activeBattleEncounter) || !battle.IsOver || Encounter?.CompanionDefinition == null)
            { LastError = "Finish the current battle before saving its result."; return false; }
            return ResolveEncounterCore(battle.Victory, battle.Captured, battle);
        }
        public string GetAvailableFarmResidentId(int slot, MonsterDefinition[] catalog)
        {
            string id = Progress.GetFarmMonster(slot);
            return IsRetiredMonster(id, catalog) ? string.Empty : id;
        }

        public bool TryAssignFarm(int slot, string id, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanManageFarm() || slot < 0 || slot >= WorldProgress.FarmCapacity) return FarmError("Choose a valid paddock.");
            if (Progress.IsResting(id)) return FarmError("This companion already has a paddock.");
            if (!string.IsNullOrEmpty(GetAvailableFarmResidentId(slot, catalog))) return FarmError("Withdraw the current resident first.");
            bool owned = false;
            foreach (var m in GetOwnedMonsters(starterId, catalog)) if (m.Id == id) owned = true;
            if (!owned) return FarmError("Only your owned companions can stay at the farm.");
            var updated = Progress.Copy(); updated.SetFarmMonster(slot, id); return CommitSanctuary(updated);
        }
        public bool TryWithdrawFarm(int slot)
        {
            if (!CanManageFarm() || slot < 0 || slot >= WorldProgress.FarmCapacity) return FarmError("Choose a valid paddock.");
            var updated = Progress.Copy(); updated.SetFarmMonster(slot, string.Empty); return CommitSanctuary(updated);
        }
        public bool TryRestFarm(string starterId, MonsterDefinition[] catalog)
        {
            if (!CanManageFarm()) return false;
            var updated = Progress.Copy(); bool any = false;
            foreach (var m in GetOwnedMonsters(starterId, catalog))
                if (Progress.IsResting(m.Id))
                { updated.SetMonsterHp(m.Id, updated.GetMonsterStats(m).MaxHp); updated.ReconcileRecovery(m, RecoveryNow); updated.RestoreSkillUses(m.Id); any = true; }
            if (!any) return FarmError("Place a companion in a paddock to help it recover.");
            updated.GrantStoryFlag("sanctuary-first-rest");
            if (updated.HasStoryFlag("lanterns-homecoming")) updated.GrantStoryFlag("sanctuary-epilogue");
            if (!CommitSanctuary(updated)) return false;
            RecoveryRevision++;
            return true;
        }
        private bool CanManageFarm()
        {
            if (!string.IsNullOrEmpty(_loadError)) return FarmError(_loadError);
            if (Encounter != null || IsTravelling || HasPendingBattle) return FarmError("Finish your current journey action before tending the farm.");
            return true;
        }
        private bool FarmError(string message) { LastError = message; return false; }
        private bool CommitSanctuary(WorldProgress updated)
        { if (!TrySave(updated)) return false; Progress = updated; return true; }
        private static bool ValidHealth(HealthData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in records) if (r == null || !ValidMonsterId(r.monsterId) || r.hp < 0 || !ids.Add(r.monsterId)) return false;
            return true;
        }
        private static bool ValidFarm(string[] slots)
        {
            if (slots == null) return true;
            if (slots.Length != WorldProgress.FarmCapacity) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in slots)
                if (!string.IsNullOrEmpty(id) && (!ValidMonsterId(id) || !ids.Add(id))) return false;
            return true;
        }
        private static IEnumerable<KeyValuePair<string, int>> ReadHealth(HealthData[] records)
        {
            if (records != null) foreach (var r in records) yield return new KeyValuePair<string, int>(r.monsterId, r.hp);
        }
        private static HealthData[] ToHealth(WorldProgress progress)
        {
            var records = new List<HealthData>();
            foreach (var r in progress.MonsterHealth) records.Add(new HealthData { monsterId = r.Key, hp = r.Value });
            return records.ToArray();
        }
    }
}
