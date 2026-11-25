using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public IReadOnlyList<MonsterDefinition> LastGuardianRewards { get; private set; } = Array.Empty<MonsterDefinition>();

        public bool HasUnclaimedGuardianReward(MapNodeDefinition node)
        {
            foreach (var guardian in GuardianRewardsForNode(node))
                if (!Progress.HasCommerceClaim(GuardianClaim(guardian))) return true;
            return false;
        }

        private static bool IsGuardianReward(MapNodeDefinition node, MonsterDefinition monster) =>
            node != null && node.Trigger == NodeTrigger.Boss && monster != null &&
            monster.Type == MonsterType.AncientGuardian && ValidMonsterId(monster.Id) &&
            ValidCommerceToken(GuardianClaim(monster));

        private static string GuardianClaim(MonsterDefinition monster) => "guardian-monster:" + monster.Id;

        private static IEnumerable<MonsterDefinition> GuardianRewardsForNode(MapNodeDefinition node)
        {
            if (node == null || node.Trigger != NodeTrigger.Boss || !node.TryGetTrainerTeam(out var team, out _)) yield break;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var member in team)
                if (IsGuardianReward(node, member.Monster) && ids.Add(member.Monster.Id)) yield return member.Monster;
        }

        private bool CanReceiveEncounterGuardians(string starterId, MonsterDefinition[] catalog)
        {
            if (Encounter?.Node.Trigger != NodeTrigger.Boss) return true;
            var reserved = Progress.Copy();
            foreach (var guardian in GuardianRewardsForNode(Encounter.Node))
            {
                if (reserved.HasCommerceClaim(GuardianClaim(guardian))) continue;
                string capacity = CollectionCapacityError(guardian, starterId, catalog, reserved);
                if (capacity.Length > 0) return CommerceFail(capacity + " Free room before challenging these guardians.");
                if (guardian.Id != starterId) reserved.Capture(guardian.Id);
            }
            return true;
        }

        private bool GrantDefeatedGuardians(WorldProgress updated, BattleState battle, List<MonsterDefinition> rewards)
        {
            if (Encounter.Node.Trigger != NodeTrigger.Boss) return true;
            for (int i = 0; i < battle.EnemyTeamCount; i++)
            {
                var member = battle.GetEnemyTeamMember(i);
                if (member.IsDefeated && IsGuardianReward(Encounter.Node, member.Definition) &&
                    !TryGrantGuardianCompanion(updated, member.Definition, Encounter.StarterId, _battleCollectionCatalog, rewards)) return false;
            }
            return true;
        }

        private bool TryGrantGuardianCompanion(WorldProgress updated, MonsterDefinition guardian, string starterId,
            MonsterDefinition[] catalog, List<MonsterDefinition> rewards)
        {
            string claim = GuardianClaim(guardian);
            if (updated.HasCommerceClaim(claim)) return true;
            if (guardian.Id != starterId && !updated.CapturedMonsterIds.Contains(guardian.Id))
            {
                string capacity = CollectionCapacityError(guardian, starterId, catalog, updated);
                if (capacity.Length > 0) return CommerceFail(capacity);
                bool retainedProgress = HasRetainedGuardianProgress(updated, guardian.Id);
                updated.Capture(guardian.Id);
                updated.InitializeMonsterExperience(guardian.Id, 1);
                if (!retainedProgress) updated.SetCapturedMonsterForm(guardian, 1, 1);
                if (!updated.HasRandomSkills(guardian.Id))
                    updated.SetSkillSeed(guardian.Id, SkillLearning.Seed(updated.SkillSeed, guardian.Id));
                updated.MaterializeSkills(guardian);
                if (!retainedProgress) updated.SetMonsterHp(guardian.Id, updated.GetMonsterStats(guardian).MaxHp);
                updated.ReconcileRecovery(guardian, RecoveryNow);
                rewards.Add(guardian);
            }
            updated.ClaimCommerce(claim);
            return true;
        }

        private static bool HasRetainedGuardianProgress(WorldProgress progress, string monsterId) =>
            progress.MonsterExperience.ContainsKey(monsterId) || progress.GetAllocation(monsterId).Total > 0 ||
            progress.MonsterForms.Any(form => form.monsterId == monsterId);

        private bool TryReconcileGuardianRewards(string starterId, MonsterDefinition[] catalog, MapDefinition[] maps)
        {
            if (maps == null || catalog == null) return true;
            var updated = Progress.Copy();
            var rewards = new List<MonsterDefinition>();
            bool changed = false;
            foreach (var map in maps)
            {
                if (map == null || string.IsNullOrEmpty(map.Id)) continue;
                string nodeId = !string.IsNullOrEmpty(map.CampaignGuardianNodeId) ? map.CampaignGuardianNodeId :
                    !string.IsNullOrEmpty(map.GuardianChallengeNodeId) ? map.GuardianChallengeNodeId : "guardian";
                var node = FindNode(map, nodeId);
                if (node == null || !updated.HasCompleted(map.Id, nodeId)) continue;
                // The saved canonical boss completion is the historical entitlement, including older
                // worlds whose common boss was later replaced by its produced Ancient Guardian.
                foreach (var configured in GuardianRewardsForNode(node))
                {
                    var guardian = Array.Find(catalog, value => value != null && value.Id == configured.Id);
                    if (!IsGuardianReward(node, guardian) || updated.HasCommerceClaim(GuardianClaim(guardian))) continue;
                    bool owned = guardian.Id == starterId || updated.CapturedMonsterIds.Contains(guardian.Id);
                    // A retained species record may belong to an intentionally released companion.
                    // A real future victory can reacquire it without resetting its prior training.
                    if (!owned && HasRetainedGuardianProgress(updated, guardian.Id)) continue;
                    if (CollectionCapacityError(guardian, starterId, catalog, updated).Length > 0) continue;
                    if (!TryGrantGuardianCompanion(updated, guardian, starterId, catalog, rewards)) return false;
                    changed = true;
                }
            }
            if (!changed) return true;
            if (!CommitCommerce(updated)) return false;
            LastGuardianRewards = rewards.AsReadOnly();
            RecoveryRevision++;
            return true;
        }
    }
}
