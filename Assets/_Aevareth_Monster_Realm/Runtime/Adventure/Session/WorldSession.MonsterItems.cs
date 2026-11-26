using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public static bool IsMonsterItem(string itemId) => itemId == ItemIds.TrainingResetSeed ||
            itemId == ItemIds.GrowthBerry || itemId == ItemIds.SpiritFruit || itemId == ItemIds.ElderNectar || itemId == ItemIds.AstralFeast ||
            ItemIds.IsEvolutionRelic(itemId);

        public int GetMonsterItemExperience(ItemDefinition item, MonsterDefinition monster)
        {
            if (item == null || item.Effect != ItemEffect.MonsterExperience || !item.IsValid || monster == null)
                return 0;
            int experience = Progress.GetMonsterExperience(monster.Id);
            int span = MonsterGrowth.ExperienceToNextLevel(experience);
            long grant = ((long)span * item.Percent + 99) / 100;
            return (int)Math.Min(MonsterGrowth.MaxExperience - experience, grant);
        }

        public string MonsterItemUseError(ItemDefinition item, string monsterId, string starterId,
            MonsterDefinition[] monsters) => MonsterItemTargetError(item, monsterId, starterId, monsters, out _, out _);

        public bool TryUseMonsterItem(CommerceCatalog catalog, string itemId, string monsterId, string starterId,
            MonsterDefinition[] monsters, string transactionId)
        {
            if (!IsMonsterItem(itemId)) return CommerceFail("Choose an available companion item.");
            string operation = "use-monster-item:" + itemId + ":" + monsterId;
            if (!CheckCommerceReceipt(transactionId, operation, out bool done)) return false;
            if (done) return true;
            ItemDefinition item = catalog != null && catalog.IsValid ? catalog.FindItem(itemId) : null;
            string error = MonsterItemTargetError(item, monsterId, starterId, monsters, out var monster, out int experience);
            if (error.Length > 0) return CommerceFail(error);

            var updated = Progress.Copy();
            long now = RecoveryNow;
            updated.AdvanceRecovery(monster, now, false, null);
            int hp = updated.GetMonsterHp(monster);
            int oldMax = updated.GetMonsterStats(monster).MaxHp;
            bool resetTraining = item.Effect == ItemEffect.ResetTraining;
            if (resetTraining) updated.SetAllocation(monsterId, default);
            else if (item.Effect == ItemEffect.UltimateEvolution) updated.UnlockUltimateForm(monster);
            else updated.AddMonsterExperience(monster, experience);

            int newMax = updated.GetMonsterStats(monster).MaxHp;
            if (newMax != oldMax)
            {
                // Food preserves existing HP. Resetting HP training preserves health proportion and cannot faint a living companion.
                int resizedHp = resetTraining && hp > 0 ? Math.Max(1, (int)((long)hp * newMax / oldMax)) : hp;
                updated.SetMonsterHp(monsterId, resizedHp);
            }
            updated.ReconcileRecovery(monster, now);
            if (!updated.ChangeItem(itemId, -1)) return CommerceFail("No items remaining.");
            updated.RecordCommerceReceipt(transactionId, operation);
            if (!CommitCommerce(updated)) return false;
            RecoveryRevision++;
            return true;
        }

        private string MonsterItemTargetError(ItemDefinition item, string monsterId, string starterId,
            MonsterDefinition[] monsters, out MonsterDefinition monster, out int experience)
        {
            monster = null;
            experience = 0;
            if (item == null || !item.IsValid || !IsMonsterItem(item.Id)) return "This companion item is unavailable.";
            string error = TrainingMonsterError(monsterId, starterId, monsters, out monster);
            if (error.Length > 0) return error;
            if (Progress.GetItemCount(item.Id) <= 0) return "No items remaining.";
            if (item.Effect == ItemEffect.ResetTraining)
                return Progress.GetAllocation(monsterId).Total > 0 ? string.Empty : "This companion has no spent stat points.";
            if (item.Effect == ItemEffect.UltimateEvolution)
            {
                if (!monster.CanUltimateEvolve) return "This companion has no available ultimate form.";
                if (Progress.GetMonsterStage(monster) != 4) return "A Stage 4 companion is required.";
                if (ItemIds.EvolutionRelicFor(monster) != item.Id) return "This relic does not match this companion.";
                if (HasPendingProgressionFor(monsterId)) return "Finish pending growth and skill reveals first.";
                return string.Empty;
            }
            experience = GetMonsterItemExperience(item, monster);
            return experience > 0 ? string.Empty : "This companion is already level 100.";
        }
    }
}
