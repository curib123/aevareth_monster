using System;
using UnityEngine;

namespace Aevareth.Adventure
{
    /// <summary>Authored story content owned by one world; progress remains in WorldProgress.</summary>
    [CreateAssetMenu(menuName = "Aevareth/World Story", fileName = "WorldStory")]
    public sealed class RealmWorldStory : ScriptableObject
    {
        public string WorldId;
        public RealmChapter[] Chapters = Array.Empty<RealmChapter>();
        public AdventureActivity[] Activities = Array.Empty<AdventureActivity>();
        public RealmQuest[] Quests = Array.Empty<RealmQuest>();
        public RealmChallenge[] Challenges = Array.Empty<RealmChallenge>();

        internal static int Revision { get; private set; }
        private void OnValidate() => Revision++;
    }
}
