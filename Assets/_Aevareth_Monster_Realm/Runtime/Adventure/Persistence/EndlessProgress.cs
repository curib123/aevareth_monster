using System;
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

        internal bool IsValid => runSeed > 0 && depth >= 0 && bestDepth >= depth &&
            WorldProgress.ValidScenarioId(checkpointId);

        internal static bool ValidSave(EndlessProgress progress) => progress == null || progress.IsValid ||
            progress.runSeed == 0 && progress.depth == 0 && progress.bestDepth == 0 && string.IsNullOrEmpty(progress.checkpointId);
    }
}
