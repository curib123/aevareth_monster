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
        [Tooltip("Official Atlas order. Campaign chapters precede the endless world.")]
        public MapDefinition[] Worlds = Array.Empty<MapDefinition>();
        [Tooltip("Explicit opt-in for the new scenario definitions. Existing empty exploration stays empty until enabled.")]
        public bool ScenariosEnabled;
        public int Revision { get; private set; }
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
        private ScenarioQuestDefinition[] _scenarios;
        private ScenarioSpawnDefinition[] _scenarioSpawns;
        private ScenarioEncounterDefinition[] _scenarioEncounters;
        private ScenarioReward[] _scenarioRewards;
        private ScenarioEndingDefinition[] _scenarioEndings;
        private Dictionary<string, ScenarioQuestDefinition> _scenarioIndex;
        private Dictionary<string, ScenarioSpawnDefinition> _spawnIndex;
        private Dictionary<string, ScenarioEncounterDefinition> _encounterIndex;
        private Dictionary<string, ScenarioReward> _rewardIndex;
        private Dictionary<string, ScenarioEndingDefinition> _endingIndex;

        public RealmChapter[] Chapters { get { EnsureMerged(); return _allChapters; } set { _chapters = value; Invalidate(); } }
        public AdventureActivity[] Activities { get { EnsureMerged(); return _allActivities; } set { _activities = value; Invalidate(); } }
        public RealmQuest[] Quests { get { EnsureMerged(); return _allQuests; } set { _quests = value; Invalidate(); } }
        public RealmChallenge[] Challenges { get { EnsureMerged(); return _allChallenges; } set { _challenges = value; Invalidate(); } }
        public IReadOnlyList<RealmWorldStory> WorldStories => _worldStories ?? Array.Empty<RealmWorldStory>();
        public ScenarioQuestDefinition[] Scenarios { get { EnsureMerged(); return _scenarios; } }
        public ScenarioSpawnDefinition[] ScenarioSpawns { get { EnsureMerged(); return _scenarioSpawns; } }
        public ScenarioEncounterDefinition[] ScenarioEncounters { get { EnsureMerged(); return _scenarioEncounters; } }
        public ScenarioReward[] ScenarioRewards { get { EnsureMerged(); return _scenarioRewards; } }
        public ScenarioEndingDefinition[] ScenarioEndings { get { EnsureMerged(); return _scenarioEndings; } }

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
            // Worlds without a dedicated asset retain their catalog-wide content.
            return !Array.Exists(_worldStories, story => story != null && story.WorldId == worldId);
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
        private void Invalidate()
        {
            _allChapters = null; _cachedRevision = -1; _validatedRevision = -1;
            unchecked { Revision++; }
        }

        private void EnsureMerged()
        {
            if (_allChapters != null && _cachedRevision == RealmWorldStory.Revision) return;
            _usableStories = SelectUsableStories();
            _allChapters = Merge(_chapters, _usableStories, story => story.Chapters, _chapterOrder, item => item?.MapId);
            _allActivities = Merge(_activities, _usableStories, story => story.Activities, _activityOrder, item => item?.Id);
            _allQuests = Merge(_quests, _usableStories, story => story.Quests, _questOrder, item => item?.Id);
            _allChallenges = Merge(_challenges, _usableStories, story => story.Challenges, _challengeOrder, item => item?.Id);
            // Keep invalid draft rows visible to the explicit validator. Ambiguous IDs never resolve at runtime.
            _scenarios = Collect(_worldStories, story => story.Scenarios);
            _scenarioSpawns = Collect(_worldStories, story => story.ScenarioSpawns);
            _scenarioEncounters = Collect(_worldStories, story => story.ScenarioEncounters);
            _scenarioRewards = Collect(_worldStories, story => story.ScenarioRewards);
            _scenarioEndings = Collect(_worldStories, story => story.ScenarioEndings);
            _scenarioIndex = Index(_scenarios, row => row?.Id);
            _spawnIndex = Index(_scenarioSpawns, row => row?.Id);
            _encounterIndex = Index(_scenarioEncounters, row => row?.Id);
            _rewardIndex = Index(_scenarioRewards, row => row?.Id);
            _endingIndex = Index(_scenarioEndings, row => row?.Id);
            _cachedRevision = RealmWorldStory.Revision;
        }

        private static T[] Collect<T>(RealmWorldStory[] worlds, Func<RealmWorldStory, T[]> select)
        {
            var result = new List<T>();
            foreach (var story in worlds ?? Array.Empty<RealmWorldStory>())
                if (story != null) result.AddRange(select(story) ?? Array.Empty<T>());
            return result.ToArray();
        }

        private static Dictionary<string, T> Index<T>(T[] rows, Func<T, string> key)
        {
            var result = new Dictionary<string, T>(StringComparer.Ordinal);
            var duplicates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows)
            {
                string id = key(row);
                if (string.IsNullOrWhiteSpace(id) || duplicates.Contains(id)) continue;
                if (result.ContainsKey(id)) { result.Remove(id); duplicates.Add(id); }
                else result.Add(id, row);
            }
            return result;
        }

        public ScenarioQuestDefinition FindScenario(string id)
        { EnsureMerged(); return id != null && _scenarioIndex.TryGetValue(id, out var row) ? row : null; }
        public ScenarioSpawnDefinition FindScenarioSpawn(string id)
        { EnsureMerged(); return id != null && _spawnIndex.TryGetValue(id, out var row) ? row : null; }
        public ScenarioEncounterDefinition FindScenarioEncounter(string id)
        { EnsureMerged(); return id != null && _encounterIndex.TryGetValue(id, out var row) ? row : null; }
        public ScenarioReward FindScenarioReward(string id)
        { EnsureMerged(); return id != null && _rewardIndex.TryGetValue(id, out var row) ? row : null; }
        public ScenarioEndingDefinition FindScenarioEnding(string id)
        { EnsureMerged(); return id != null && _endingIndex.TryGetValue(id, out var row) ? row : null; }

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

        internal int CampaignChapterIndex(string worldId) => Worlds?.Length > 0
            ? Array.FindIndex(Worlds, map => map != null && !map.IsEndless && map.Id == worldId)
            : Array.IndexOf(PostgameRules.WorldIds, worldId);

        internal static bool IsKnownCampaignWorld(string worldId) =>
            (Load()?.CampaignChapterIndex(worldId) ?? Array.IndexOf(PostgameRules.WorldIds, worldId)) >= 0;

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
