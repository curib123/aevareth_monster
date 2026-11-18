using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        public static string LocalJobActiveFlag(string id) => "local-job-active-" + id;
        private static string TrackedFlag(string id) => "local-job-tracked-" + id;

        public bool IsLocalJobActive(RealmQuest job) =>
            job != null && job.IsLocalJob && Progress.HasStoryFlag(LocalJobActiveFlag(job.Id));

        public bool IsTrackingLocalJob(RealmQuest job) =>
            job != null && job.IsLocalJob && Progress.HasStoryFlag(TrackedFlag(job.Id));

        public bool IsLocalJobFinished(RealmQuest job) => job != null && job.IsLocalJob &&
            job.ActivityIds.Length > 0 && IsAdventureComplete(job.ActivityIds[job.ActivityIds.Length - 1]);

        public bool CanOfferLocalJob(RealmQuest job)
        {
            if (job == null || !job.IsLocalJob || job.Retired || job.MapId != Progress.CurrentMapId ||
                IsLocalJobActive(job) || IsLocalJobFinished(job)) return false;
            var offer = AdventureCatalog.FindActivity(job.OfferActivityId);
            return offer != null && PostgameRules.HasFlags(Progress, offer.RequiredFlags);
        }

        private RealmQuest JobFor(AdventureActivity activity)
        {
            if (activity == null || string.IsNullOrEmpty(activity.QuestId)) return null;
            var job = AdventureCatalog?.FindQuest(activity.QuestId);
            return job != null && job.IsLocalJob ? job : null;
        }

        internal bool IsLocalJobActionAvailable(AdventureActivity activity)
        {
            var job = JobFor(activity);
            if (job == null) return true;
            if (job.OfferActivityId == activity.Id) return CanOfferLocalJob(job);
            return IsLocalJobActive(job) && !IsLocalJobFinished(job) &&
                string.Equals(NextLocalJobNode(job), activity.NodeId, StringComparison.Ordinal);
        }

        public string NextLocalJobNode(RealmQuest job)
        {
            if (job == null || !job.IsLocalJob || IsLocalJobFinished(job)) return null;
            if (!IsLocalJobActive(job))
                return CanOfferLocalJob(job) ? AdventureCatalog.FindActivity(job.OfferActivityId)?.NodeId : null;
            foreach (var id in job.EncounterNodeIds ?? Array.Empty<string>())
                if (!Progress.HasCompleted(job.MapId, id)) return id;
            foreach (var id in job.ActivityIds)
                if (!IsAdventureComplete(id)) return AdventureCatalog.FindActivity(id)?.NodeId;
            return null;
        }

        internal RealmQuest TrackedLocalJob(string worldId)
        {
            foreach (var job in AdventureCatalog?.Quests ?? Array.Empty<RealmQuest>())
                if (job != null && job.MapId == worldId && !job.Retired && IsTrackingLocalJob(job) &&
                    NextLocalJobNode(job) != null) return job;
            return null;
        }

        private void SelectJob(WorldProgress updated, RealmQuest selected)
        {
            foreach (var job in AdventureCatalog.Quests)
                if (job != null && job.IsLocalJob) updated.RemoveStoryFlag(TrackedFlag(job.Id));
            if (selected != null) updated.GrantStoryFlag(TrackedFlag(selected.Id));
        }

        public bool TryTrackLocalJob(string id, bool track)
        {
            var job = AdventureCatalog?.FindQuest(id);
            if (!CanChangeLocalJob(job) || track && NextLocalJobNode(job) == null)
                return CommerceFail("This job is unavailable here.");
            if (IsTrackingLocalJob(job) == track) return true;
            var updated = Progress.Copy();
            SelectJob(updated, track ? job : null);
            return CommitCommerce(updated);
        }

        public bool TryAbandonLocalJob(string id)
        {
            var job = AdventureCatalog?.FindQuest(id);
            if (!CanChangeLocalJob(job) || !IsLocalJobActive(job)) return CommerceFail("This job is not active here.");
            var updated = Progress.Copy();
            updated.RemoveStoryFlag(LocalJobActiveFlag(id));
            updated.RemoveStoryFlag(TrackedFlag(id));
            return CommitCommerce(updated);
        }

        private bool CanChangeLocalJob(RealmQuest job) => job != null && job.IsLocalJob && !job.Retired &&
            Progress.CurrentMapId == job.MapId && !HasPendingBattle && Encounter == null && !IsTravelling;
    }
}
