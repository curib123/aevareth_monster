using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Aevareth.Adventure
{
    [CreateAssetMenu(menuName = "Aevareth/Realm Adventure Catalog", fileName = "RealmAdventureCatalog")]
    public sealed class RealmAdventureCatalog : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/Adventure/RealmAdventureCatalog";
        [SerializeField, FormerlySerializedAs("Chapters")] private RealmChapter[] _chapters = Array.Empty<RealmChapter>();
        [SerializeField, FormerlySerializedAs("Activities")] private AdventureActivity[] _activities = Array.Empty<AdventureActivity>();
        [SerializeField, FormerlySerializedAs("Quests")] private RealmQuest[] _quests = Array.Empty<RealmQuest>();
        [SerializeField, FormerlySerializedAs("Challenges")] private RealmChallenge[] _challenges = Array.Empty<RealmChallenge>();
        [SerializeField] private RealmWorldStory[] _worldStories = Array.Empty<RealmWorldStory>();
        [SerializeField, HideInInspector] private string[] _chapterOrder = Array.Empty<string>();
        [SerializeField, HideInInspector] private string[] _activityOrder = Array.Empty<string>();
        [SerializeField, HideInInspector] private string[] _questOrder = Array.Empty<string>();
        [SerializeField, HideInInspector] private string[] _challengeOrder = Array.Empty<string>();
        private RealmChapter[] _allChapters;
        private AdventureActivity[] _allActivities;
        private RealmQuest[] _allQuests;
        private RealmChallenge[] _allChallenges;
        private RealmWorldStory[] _usableStories;
        private int _cachedRevision = -1;
        private int _validatedRevision = -1;
        private bool _validWorldStories;

        public RealmChapter[] Chapters { get { EnsureMerged(); return _allChapters; } set { _chapters = value; Invalidate(); } }
        public AdventureActivity[] Activities { get { EnsureMerged(); return _allActivities; } set { _activities = value; Invalidate(); } }
        public RealmQuest[] Quests { get { EnsureMerged(); return _allQuests; } set { _quests = value; Invalidate(); } }
        public RealmChallenge[] Challenges { get { EnsureMerged(); return _allChallenges; } set { _challenges = value; Invalidate(); } }
        public IReadOnlyList<RealmWorldStory> WorldStories => _worldStories ?? Array.Empty<RealmWorldStory>();

        public bool HasValidWorldStories()
        {
            if (_validatedRevision == RealmWorldStory.Revision) return _validWorldStories;
            _validWorldStories = ValidateWorldStories();
            _validatedRevision = RealmWorldStory.Revision;
            return _validWorldStories;
        }

        private bool ValidateWorldStories()
        {
            if (_worldStories == null || _worldStories.Length == 0) return true;
            EnsureMerged();
            return _usableStories.Length == _worldStories.Length;
        }

        public bool IsWorldStoryValid(string worldId)
        {
            if (_worldStories == null || _worldStories.Length == 0) return true;
            EnsureMerged();
            foreach (var story in _usableStories) if (story.WorldId == worldId) return true;
            return false;
        }

        private RealmWorldStory[] SelectUsableStories()
        {
            if (_worldStories == null || _worldStories.Length == 0) return Array.Empty<RealmWorldStory>();
            var valid = new bool[_worldStories.Length];
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < _worldStories.Length; i++)
            {
                var story = _worldStories[i];
                if (story == null || string.IsNullOrWhiteSpace(story.WorldId)) continue;
                counts.TryGetValue(story.WorldId, out int count);
                counts[story.WorldId] = count + 1;
                bool matches = true;
                foreach (var chapter in story.Chapters ?? Array.Empty<RealmChapter>())
                    if (chapter == null || chapter.MapId != story.WorldId) matches = false;
                foreach (var activity in story.Activities ?? Array.Empty<AdventureActivity>())
                    if (activity == null || activity.MapId != story.WorldId) matches = false;
                foreach (var quest in story.Quests ?? Array.Empty<RealmQuest>())
                    if (quest == null || quest.MapId != story.WorldId) matches = false;
                foreach (var challenge in story.Challenges ?? Array.Empty<RealmChallenge>())
                    if (challenge == null || challenge.MapId != story.WorldId) matches = false;
                valid[i] = matches && Unique(story.Activities, item => item?.Id) &&
                    Unique(story.Quests, item => item?.Id) && Unique(story.Challenges, item => item?.Id);
            }
            for (int i = 0; i < valid.Length; i++)
                if (valid[i] && counts[_worldStories[i].WorldId] != 1) valid[i] = false;
            ExcludeCollisions(valid, _activities, story => story.Activities, item => item?.Id);
            ExcludeCollisions(valid, _quests, story => story.Quests, item => item?.Id);
            ExcludeCollisions(valid, _challenges, story => story.Challenges, item => item?.Id);
            var result = new List<RealmWorldStory>();
            for (int i = 0; i < valid.Length; i++) if (valid[i]) result.Add(_worldStories[i]);
            return result.ToArray();
        }

        private void ExcludeCollisions<T>(bool[] valid, T[] shared, Func<RealmWorldStory, T[]> select, Func<T, string> key) where T : class
        {
            var owners = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var item in shared ?? Array.Empty<T>())
            {
                string id = key(item);
                if (!string.IsNullOrEmpty(id)) owners[id] = -1;
            }
            for (int i = 0; i < valid.Length; i++)
            {
                if (!valid[i]) continue;
                var items = select(_worldStories[i]) ?? Array.Empty<T>();
                var conflicts = new HashSet<int>();
                foreach (var item in items)
                {
                    string id = key(item);
                    if (owners.TryGetValue(id, out int owner) && (owner < 0 || valid[owner])) conflicts.Add(owner);
                }
                if (conflicts.Count > 0)
                {
                    valid[i] = false;
                    foreach (int owner in conflicts) if (owner >= 0) valid[owner] = false;
                    continue;
                }
                foreach (var item in items) owners[key(item)] = i;
            }
        }

        private static bool Unique<T>(T[] items, Func<T, string> key) where T : class
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in items ?? Array.Empty<T>())
            {
                string id = key(item);
                if (string.IsNullOrWhiteSpace(id) || !ids.Add(id)) return false;
            }
            return true;
        }

        private void OnEnable() => Invalidate();
        private void OnValidate() => Invalidate();
        private void Invalidate() { _allChapters = null; _cachedRevision = -1; _validatedRevision = -1; }

        private void EnsureMerged()
        {
            if (_allChapters != null && _cachedRevision == RealmWorldStory.Revision) return;
            _usableStories = SelectUsableStories();
            _allChapters = Merge(_chapters, _usableStories, story => story.Chapters, _chapterOrder, item => item?.MapId);
            _allActivities = Merge(_activities, _usableStories, story => story.Activities, _activityOrder, item => item?.Id);
            _allQuests = Merge(_quests, _usableStories, story => story.Quests, _questOrder, item => item?.Id);
            _allChallenges = Merge(_challenges, _usableStories, story => story.Challenges, _challengeOrder, item => item?.Id);
            _cachedRevision = RealmWorldStory.Revision;
        }

        private static T[] Merge<T>(T[] shared, RealmWorldStory[] worlds, Func<RealmWorldStory, T[]> select,
            string[] savedOrder, Func<T, string> key) where T : class
        {
            if (worlds == null || worlds.Length == 0) return shared ?? Array.Empty<T>();
            var order = new Dictionary<string, int>(StringComparer.Ordinal);
            if (savedOrder != null)
                for (int i = 0; i < savedOrder.Length; i++)
                    if (!string.IsNullOrEmpty(savedOrder[i]) && !order.ContainsKey(savedOrder[i])) order.Add(savedOrder[i], i);
            var ranked = new List<(T item, int order, int sequence)>();
            void Add(T[] items)
            {
                if (items == null) return;
                foreach (T item in items)
                {
                    string id = key(item);
                    int position = id != null && order.TryGetValue(id, out int index) ? index : int.MaxValue;
                    ranked.Add((item, position, ranked.Count));
                }
            }
            Add(shared);
            foreach (var world in worlds) if (world != null) Add(select(world));
            ranked.Sort((a, b) => { int comparison = a.order.CompareTo(b.order); return comparison != 0 ? comparison : a.sequence.CompareTo(b.sequence); });
            var result = new T[ranked.Count];
            for (int i = 0; i < result.Length; i++) result[i] = ranked[i].item;
            return result;
        }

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
        public RealmQuest FindQuest(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (RealmQuest quest in Quests)
                if (quest != null && quest.Id == id) return quest;
            return null;
        }
        /// <summary>True for an activity of a quest that has been taken out of play.</summary>
        public bool IsRetired(AdventureActivity activity) => activity != null && FindQuest(activity.QuestId)?.Retired == true;
        public RealmChallenge FindChallenge(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (RealmChallenge challenge in Challenges)
                if (challenge != null && challenge.Id == id) return challenge;
            return null;
        }
    }
}
