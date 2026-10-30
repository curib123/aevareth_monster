using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    [CreateAssetMenu(menuName = "Aevareth/Realm Adventure Catalog", fileName = "RealmAdventureCatalog")]
    public sealed class RealmAdventureCatalog : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Adventure/RealmAdventureCatalog";
        public RealmChapter[] Chapters = Array.Empty<RealmChapter>();
        public AdventureActivity[] Activities = Array.Empty<AdventureActivity>();
        public RealmQuest[] Quests = Array.Empty<RealmQuest>();
        public RealmChallenge[] Challenges = Array.Empty<RealmChallenge>();

        public static RealmAdventureCatalog Load() => Resources.Load<RealmAdventureCatalog>(ResourcePath);
        public AdventureActivity FindActivity(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (AdventureActivity activity in Activities)
                if (activity != null && activity.Id == id) return activity;
            return null;
        }
        public AdventureActivity FindAt(string mapId, string nodeId)
        {
            if (string.IsNullOrEmpty(mapId) || string.IsNullOrEmpty(nodeId)) return null;
            foreach (AdventureActivity activity in Activities)
                if (activity != null && activity.MapId == mapId && activity.NodeId == nodeId) return activity;
            return null;
        }
        public RealmChallenge FindChallenge(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (RealmChallenge challenge in Challenges)
                if (challenge != null && challenge.Id == id) return challenge;
            return null;
        }
    }
}
