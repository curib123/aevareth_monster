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
        [SerializeField] private bool postgameActive;
        [SerializeField] private string campaignReturnWorldId;
        [SerializeField] private PostgameWorldProgress[] postgameWorlds;

        public int RunSeed => runSeed;
        public int Depth => depth;
        public int BestDepth => bestDepth;
        public string CheckpointId => checkpointId;
        public bool PostgameActive => postgameActive;
        public string CampaignReturnWorldId => campaignReturnWorldId ?? string.Empty;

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
            var copy = Copy(depth, bestDepth, slotId);
            copy.resolvedSlots = resolved;
            return copy;
        }

        internal EndlessProgress WithCheckpoint(string location) => Copy(depth, bestDepth, location);

        internal EndlessProgress Advance(string location)
        {
            int next = depth + 1;
            var copy = Copy(next, Math.Max(bestDepth, next), location);
            copy.resolvedSlots = null;
            return copy;
        }

        private EndlessProgress Copy(int nextDepth, int nextBest, string location) =>
            new EndlessProgress(runSeed, nextDepth, nextBest, location)
            {
                resolvedSlots = this.resolvedSlots, postgameActive = this.postgameActive,
                campaignReturnWorldId = this.campaignReturnWorldId, postgameWorlds = this.postgameWorlds
            };

        internal EndlessProgress SetPostgameMode(bool active, string campaignReturn, PostgameWorldProgress[] worlds = null)
        {
            var copy = WithCheckpoint(checkpointId);
            copy.postgameActive = active;
            if (active) copy.campaignReturnWorldId = campaignReturn;
            if (worlds != null) copy.postgameWorlds = worlds;
            return copy;
        }

        internal PostgameWorldProgress GetPostgameWorld(string worldId)
        {
            if (postgameWorlds != null)
                foreach (var world in postgameWorlds)
                    if (world.WorldId == worldId) return world;
            return null;
        }

        internal EndlessProgress WithPostgameWorld(PostgameWorldProgress world)
        {
            var copy = WithCheckpoint(checkpointId);
            copy.postgameWorlds = (PostgameWorldProgress[])postgameWorlds.Clone();
            for (int index = 0; index < copy.postgameWorlds.Length; index++)
                if (copy.postgameWorlds[index].WorldId == world.WorldId)
                {
                    copy.postgameWorlds[index] = world;
                    return copy;
                }
            throw new ArgumentException("The postgame world is not registered.", nameof(world));
        }

        internal bool IsValid => runSeed > 0 && depth >= 0 && bestDepth >= depth &&
            WorldProgress.ValidScenarioId(checkpointId) && ValidResolvedSlots() && ValidPostgameWorlds();

        private bool ValidPostgameWorlds()
        {
            if (!WorldProgress.ValidScenarioId(campaignReturnWorldId, true)) return false;
            if (postgameWorlds == null || postgameWorlds.Length == 0)
                return !postgameActive && string.IsNullOrEmpty(campaignReturnWorldId);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var world in postgameWorlds)
                if (world == null || !world.IsValid || !seen.Add(world.WorldId)) return false;
            return string.IsNullOrEmpty(campaignReturnWorldId) || seen.Contains(campaignReturnWorldId);
        }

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
            string.IsNullOrEmpty(progress.checkpointId) && (progress.resolvedSlots?.Length ?? 0) == 0 &&
            !progress.postgameActive && string.IsNullOrEmpty(progress.campaignReturnWorldId) &&
            (progress.postgameWorlds?.Length ?? 0) == 0;
    }

    [Serializable]
    internal sealed class PostgameWorldProgress
    {
        [SerializeField] private string worldId;
        [SerializeField] private string checkpointId;
        [SerializeField] private int generation;
        [SerializeField] private int initialChallengeDepth;
        [SerializeField] private long initialVisitUtcTicks;
        [SerializeField] private PostgameSlotProgress[] slots;
        [SerializeField] private int objectiveRound;
        [SerializeField] private bool objectiveClaimed;
        [SerializeField] private string[] objectiveSlots;

        internal string WorldId => worldId;
        internal string CheckpointId => checkpointId ?? string.Empty;
        internal int Generation => generation;
        internal long InitialVisitUtcTicks => initialVisitUtcTicks;
        internal int ObjectiveRound => objectiveRound;
        internal bool ObjectiveClaimed => objectiveClaimed;
        internal bool HasObjectiveSlot(string slotId) => objectiveSlots != null && Array.IndexOf(objectiveSlots, slotId) >= 0;

        internal PostgameWorldProgress(string worldId, string checkpointId = null, int generation = 0,
            PostgameSlotProgress[] slots = null)
        {
            this.worldId = worldId;
            this.checkpointId = checkpointId;
            this.generation = generation;
            this.slots = slots;
        }

        private PostgameWorldProgress Copy(string nodeId, int nextGeneration, PostgameSlotProgress[] nextSlots) =>
            new PostgameWorldProgress(worldId, nodeId, nextGeneration, nextSlots)
            {
                objectiveRound = this.objectiveRound, objectiveClaimed = this.objectiveClaimed, objectiveSlots = this.objectiveSlots,
                initialChallengeDepth = this.initialChallengeDepth, initialVisitUtcTicks = this.initialVisitUtcTicks
            };

        internal PostgameWorldProgress WithCheckpoint(string nodeId) => Copy(nodeId, generation, slots);

        internal PostgameWorldProgress WithInitialVisit(int depth, long utcTicks)
        {
            var copy = Copy(checkpointId, generation, slots);
            if (string.IsNullOrEmpty(checkpointId)) copy.initialChallengeDepth = depth;
            copy.initialVisitUtcTicks = utcTicks;
            return copy;
        }

        internal PostgameWorldProgress AdvanceGeneration(int latestSlotGeneration) =>
            Copy(checkpointId, Math.Max(generation + 1, latestSlotGeneration), slots);

        internal PostgameWorldProgress RecordObjectiveSlot(string slotId)
        {
            if (objectiveClaimed || HasObjectiveSlot(slotId)) return this;
            var copy = Copy(checkpointId, generation, slots);
            var recorded = new List<string>(objectiveSlots ?? Array.Empty<string>()) { slotId };
            copy.objectiveSlots = recorded.ToArray();
            return copy;
        }

        internal PostgameWorldProgress ClaimObjective()
        {
            var copy = Copy(checkpointId, generation, slots);
            copy.objectiveClaimed = true;
            return copy;
        }

        internal PostgameWorldProgress NextObjectiveRound()
        {
            if (objectiveRound == int.MaxValue || !objectiveClaimed) return this;
            var copy = Copy(checkpointId, generation, slots);
            copy.objectiveRound++;
            copy.objectiveClaimed = false;
            copy.objectiveSlots = null;
            return copy;
        }

        internal PostgameSlotProgress GetSlot(string nodeId)
        {
            if (slots != null)
                foreach (var slot in slots)
                    if (slot.slotId == nodeId) return slot;
            return new PostgameSlotProgress { slotId = nodeId, challengeDepth = initialChallengeDepth };
        }

        internal PostgameWorldProgress WithSlot(PostgameSlotProgress slot)
        {
            var next = new List<PostgameSlotProgress>(slots ?? Array.Empty<PostgameSlotProgress>());
            int index = next.FindIndex(item => item.slotId == slot.slotId);
            if (index < 0) next.Add(slot);
            else next[index] = slot;
            return Copy(checkpointId, generation, next.ToArray());
        }

        internal bool IsValid
        {
            get
            {
                if (!WorldProgress.ValidScenarioId(worldId) || !WorldProgress.ValidScenarioId(checkpointId, true) ||
                    generation < 0 || objectiveRound < 0 || initialChallengeDepth < 0 ||
                    initialVisitUtcTicks < 0 || initialVisitUtcTicks > DateTime.MaxValue.Ticks) return false;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (string slotId in objectiveSlots ?? Array.Empty<string>())
                    if (!WorldProgress.ValidScenarioId(slotId) || !seen.Add(slotId)) return false;
                seen.Clear();
                foreach (var slot in slots ?? Array.Empty<PostgameSlotProgress>())
                    if (!WorldProgress.ValidScenarioId(slot.slotId) || !seen.Add(slot.slotId) ||
                        slot.generation < 0 || slot.generation > generation || slot.challengeDepth < 0 || slot.nextChallengeDepth < 0 ||
                        slot.generationUtcTicks < 0 || slot.generationUtcTicks > DateTime.MaxValue.Ticks ||
                        slot.resolvedAtUtcTicks < 0 || slot.resolvedAtUtcTicks > DateTime.MaxValue.Ticks) return false;
                return true;
            }
        }
    }

    [Serializable]
    internal struct PostgameSlotProgress
    {
        public string slotId;
        public int generation, challengeDepth;
        public int nextChallengeDepth;
        public long generationUtcTicks;
        public long resolvedAtUtcTicks;
        public bool Resolved => resolvedAtUtcTicks > 0;
    }
}
