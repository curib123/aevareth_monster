using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aevareth.Adventure
{
    [Serializable]
    public sealed class EndlessProgress
    {
        [SerializeField] private int runSeed;
        [SerializeField] private int depth;
        [SerializeField] private int bestDepth;
        [SerializeField] private string checkpointId;
        [SerializeField] private string[] resolvedSlots;

        public int RunSeed => runSeed;
        public int Depth => depth;
        public int BestDepth => bestDepth;
        public string CheckpointId => checkpointId;

        internal EndlessProgress(int runSeed, int depth, int bestDepth, string checkpointId)
        {
            this.runSeed = runSeed;
            this.depth = depth;
            this.bestDepth = bestDepth;
            this.checkpointId = checkpointId;
        }

        internal bool HasResolvedSlot(string slotId) => resolvedSlots != null && Array.IndexOf(resolvedSlots, slotId) >= 0;

        internal EndlessProgress ResolveSlot(string slotId)
        {
            if (HasResolvedSlot(slotId)) return this;
            var resolved = new string[(resolvedSlots?.Length ?? 0) + 1];
            resolvedSlots?.CopyTo(resolved, 0);
            resolved[resolved.Length - 1] = slotId;
            return new EndlessProgress(runSeed, depth, bestDepth, slotId) { resolvedSlots = resolved };
        }

        internal EndlessProgress WithCheckpoint(string location) =>
            new EndlessProgress(runSeed, depth, bestDepth, location) { resolvedSlots = this.resolvedSlots };

        internal bool IsValid => runSeed > 0 && depth >= 0 && bestDepth >= depth &&
            WorldProgress.ValidScenarioId(checkpointId) && ValidResolvedSlots();

        private bool ValidResolvedSlots()
        {
            if (resolvedSlots == null || resolvedSlots.Length == 0) return true;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string slot in resolvedSlots)
                if (!WorldProgress.ValidScenarioId(slot) || !seen.Add(slot)) return false;
            return true;
        }

        internal static bool ValidSave(EndlessProgress progress) => progress == null || progress.IsValid ||
            progress.runSeed == 0 && progress.depth == 0 && progress.bestDepth == 0 &&
            string.IsNullOrEmpty(progress.checkpointId) && (progress.resolvedSlots?.Length ?? 0) == 0;
    }
}
