using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    [Serializable]
    internal sealed class ScenarioQuestRecord
    {
        public string id, nodeId;
        public ScenarioQuestStatus status;
        public ScenarioQuestRecord Copy() => (ScenarioQuestRecord)MemberwiseClone();
    }

    [Serializable] internal sealed class ScenarioValueRecord { public string id, value; }
    [Serializable] internal sealed class ScenarioCounterRecord { public string id; public int value; }
    [Serializable]
    internal sealed class ScenarioEncounterRecord
    {
        public string id, occurrenceId;
        public bool resolved, captured;
        public ScenarioEncounterRecord Copy() => (ScenarioEncounterRecord)MemberwiseClone();
    }

    [Serializable]
    internal sealed class ScenarioSaveData
    {
        public string mainQuestId, trackedQuestId;
        public int playerExperience;
        public ScenarioQuestRecord[] quests;
        public ScenarioValueRecord[] choices, endings;
        public ScenarioCounterRecord[] counters;
        public ScenarioEncounterRecord[] encounters;
        public string[] unlockedWorlds, completedWorlds, achievements, captureOpportunities, completedSteps;
    }

    public sealed partial class WorldProgress
    {
        private readonly Dictionary<string, ScenarioQuestRecord> _scenarioQuests = new Dictionary<string, ScenarioQuestRecord>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _scenarioChoices = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _scenarioEndings = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _scenarioCounters = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, ScenarioEncounterRecord> _scenarioEncounters = new Dictionary<string, ScenarioEncounterRecord>(StringComparer.Ordinal);
        private readonly HashSet<string> _scenarioWorlds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _scenarioCompletedWorlds = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _scenarioAchievements = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _scenarioCaptureOpportunities = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> _scenarioCompletedSteps = new HashSet<string>(StringComparer.Ordinal);
        public string MainScenarioId { get; internal set; } = string.Empty;
        public string TrackedScenarioId { get; internal set; } = string.Empty;
        public int PlayerExperience { get; private set; }
        public ScenarioQuestStatus GetScenarioStatus(string id) => !string.IsNullOrEmpty(id) && _scenarioQuests.TryGetValue(id, out var value) ? value.status : ScenarioQuestStatus.Inactive;
        public string GetScenarioNode(string id) => !string.IsNullOrEmpty(id) && _scenarioQuests.TryGetValue(id, out var value) ? value.nodeId ?? string.Empty : string.Empty;
        public string GetScenarioChoice(string key) => !string.IsNullOrEmpty(key) && _scenarioChoices.TryGetValue(key, out var value) ? value : string.Empty;
        public int GetScenarioCounter(string id) => !string.IsNullOrEmpty(id) && _scenarioCounters.TryGetValue(id, out int value) ? value : 0;
        public string GetScenarioEnding(string groupId) => !string.IsNullOrEmpty(groupId) && _scenarioEndings.TryGetValue(groupId, out var value) ? value : string.Empty;
        public bool IsScenarioWorldUnlocked(string id) => id == PostgameRules.WorldIds[0] || !string.IsNullOrEmpty(id) && _scenarioWorlds.Contains(id);
        public bool IsScenarioWorldCompleted(string id) => !string.IsNullOrEmpty(id) && _scenarioCompletedWorlds.Contains(id);
        public bool HasScenarioAchievement(string id) => !string.IsNullOrEmpty(id) && _scenarioAchievements.Contains(id);
        public bool HasScenarioCaptureOpportunity(string id) => !string.IsNullOrEmpty(id) && _scenarioCaptureOpportunities.Contains(id);
        public bool HasAcquiredScenarioMonster(string id, string starterId = null) => !string.IsNullOrEmpty(id) &&
            (id == starterId || _capturedMonsterIds.Contains(id) || _monsterExperience.ContainsKey(id));
        public bool HasCompletedScenarioNode(string questId, string nodeId) => !string.IsNullOrEmpty(questId) && !string.IsNullOrEmpty(nodeId) &&
            _scenarioCompletedSteps.Contains(ScenarioStepKey(questId, nodeId));
        private static string ScenarioStepKey(string questId, string nodeId) => questId.Length + ":" + questId + ":" + nodeId;
        public bool HasScenarioEncounterResolved(string id, string occurrenceId)
        {
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(occurrenceId)) return false;
            if (TryTrainingOccurrence(id, occurrenceId, out int training)) return training <= GetScenarioCounter("encounter-resolved:" + id);
            return _scenarioEncounters.TryGetValue(EncounterRecordKey(id, occurrenceId), out var record) && record.resolved;
        }
        public bool HasScenarioEncounterCaptured(string id) => !string.IsNullOrEmpty(id) && _scenarioEncounters.Values.Any(record => record.id == id && record.captured);
        internal IEnumerable<string> ScenarioQuestIds => _scenarioQuests.Keys;
        internal int ScenarioQuestCount => _scenarioQuests.Count;
        private static string EncounterRecordKey(string id, string occurrenceId) => id.Length + ":" + id + ":" + occurrenceId;

        internal void SetScenarioProgress(string id, ScenarioQuestStatus status, string nodeId)
        {
            _scenarioQuests[id] = new ScenarioQuestRecord { id = id, status = status, nodeId = nodeId ?? string.Empty };
            if (status != ScenarioQuestStatus.Active)
            {
                if (MainScenarioId == id) MainScenarioId = string.Empty;
                if (TrackedScenarioId == id) TrackedScenarioId = string.Empty;
            }
        }
        internal void SetScenarioChoice(string key, string value) => _scenarioChoices[key] = value;
        internal void AddScenarioCounter(string id, int amount) => _scenarioCounters[id] = (int)Math.Max(0L, Math.Min(int.MaxValue, (long)GetScenarioCounter(id) + amount));
        internal void UnlockScenarioWorld(string id) => _scenarioWorlds.Add(id);
        internal void CompleteScenarioWorld(string id) => _scenarioCompletedWorlds.Add(id);
        internal void GrantScenarioAchievement(string id) => _scenarioAchievements.Add(id);
        internal void GrantScenarioCaptureOpportunity(string id) => _scenarioCaptureOpportunities.Add(id);
        internal void ConsumeScenarioCaptureOpportunity(string id) { if (!string.IsNullOrEmpty(id)) _scenarioCaptureOpportunities.Remove(id); }
        internal void SetScenarioEnding(string groupId, string id) => _scenarioEndings[groupId] = id;
        internal void AddPlayerExperience(int amount) => PlayerExperience = (int)Math.Min(int.MaxValue, (long)PlayerExperience + Math.Max(0, amount));
        internal void CompleteScenarioLocation(string worldId, string nodeId) => AddUnique(_completedNodes, NodeKey(worldId, nodeId));
        internal void CompleteScenarioNode(string questId, string nodeId) => _scenarioCompletedSteps.Add(ScenarioStepKey(questId, nodeId));
        internal void RecordScenarioEncounter(string id, string occurrenceId, bool resolved, bool captured)
        {
            if (TryTrainingOccurrence(id, occurrenceId, out int training))
            {
                // A monotone completion watermark prevents repeat-training history growing once per battle.
                if (resolved) _scenarioCounters["encounter-resolved:" + id] = Math.Max(training, GetScenarioCounter("encounter-resolved:" + id));
                if (!captured) return;
            }
            string key = EncounterRecordKey(id, occurrenceId);
            if (!_scenarioEncounters.TryGetValue(key, out var record))
                _scenarioEncounters.Add(key, record = new ScenarioEncounterRecord { id = id, occurrenceId = occurrenceId });
            record.resolved |= resolved;
            record.captured |= captured;
        }

        private static bool TryTrainingOccurrence(string id, string occurrenceId, out int value)
        {
            string prefix = id + ":training:";
            value = 0;
            return occurrenceId.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(occurrenceId.Substring(prefix.Length), System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out value) && value > 0;
        }

        internal ScenarioSaveData ExportScenarios() => new ScenarioSaveData
        {
            mainQuestId = MainScenarioId, trackedQuestId = TrackedScenarioId, playerExperience = PlayerExperience,
            quests = _scenarioQuests.Values.OrderBy(x => x.id, StringComparer.Ordinal).Select(x => x.Copy()).ToArray(),
            choices = _scenarioChoices.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new ScenarioValueRecord { id = x.Key, value = x.Value }).ToArray(),
            endings = _scenarioEndings.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new ScenarioValueRecord { id = x.Key, value = x.Value }).ToArray(),
            counters = _scenarioCounters.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => new ScenarioCounterRecord { id = x.Key, value = x.Value }).ToArray(),
            encounters = _scenarioEncounters.Values.OrderBy(x => EncounterRecordKey(x.id, x.occurrenceId), StringComparer.Ordinal).Select(x => x.Copy()).ToArray(),
            unlockedWorlds = _scenarioWorlds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            completedWorlds = _scenarioCompletedWorlds.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            achievements = _scenarioAchievements.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            captureOpportunities = _scenarioCaptureOpportunities.OrderBy(x => x, StringComparer.Ordinal).ToArray(),
            completedSteps = _scenarioCompletedSteps.OrderBy(x => x, StringComparer.Ordinal).ToArray()
        };

        internal void InitializeScenarios(ScenarioSaveData data)
        {
            if (data == null) return;
            MainScenarioId = data.mainQuestId ?? string.Empty;
            TrackedScenarioId = data.trackedQuestId ?? string.Empty;
            PlayerExperience = data.playerExperience;
            foreach (var value in data.quests ?? Array.Empty<ScenarioQuestRecord>()) _scenarioQuests.Add(value.id, value.Copy());
            foreach (var value in data.choices ?? Array.Empty<ScenarioValueRecord>()) _scenarioChoices.Add(value.id, value.value);
            foreach (var value in data.endings ?? Array.Empty<ScenarioValueRecord>()) _scenarioEndings.Add(value.id, value.value);
            foreach (var value in data.counters ?? Array.Empty<ScenarioCounterRecord>()) _scenarioCounters.Add(value.id, value.value);
            foreach (var value in data.encounters ?? Array.Empty<ScenarioEncounterRecord>()) _scenarioEncounters.Add(EncounterRecordKey(value.id, value.occurrenceId), value.Copy());
            _scenarioWorlds.UnionWith(data.unlockedWorlds ?? Array.Empty<string>());
            _scenarioCompletedWorlds.UnionWith(data.completedWorlds ?? Array.Empty<string>());
            _scenarioAchievements.UnionWith(data.achievements ?? Array.Empty<string>());
            _scenarioCaptureOpportunities.UnionWith(data.captureOpportunities ?? Array.Empty<string>());
            _scenarioCompletedSteps.UnionWith(data.completedSteps ?? Array.Empty<string>());
        }

        internal static bool ValidScenarioSave(ScenarioSaveData data)
        {
            if (data == null) return true;
            if (data.playerExperience < 0 || !ValidScenarioId(data.mainQuestId, true) || !ValidScenarioId(data.trackedQuestId, true)) return false;
            var questIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in data.quests ?? Array.Empty<ScenarioQuestRecord>())
                if (value == null || !ValidScenarioId(value.id) || !questIds.Add(value.id) ||
                    !Enum.IsDefined(typeof(ScenarioQuestStatus), value.status) || !ValidScenarioId(value.nodeId, value.status == ScenarioQuestStatus.Inactive)) return false;
            if (!string.IsNullOrEmpty(data.mainQuestId) && !Array.Exists(data.quests ?? Array.Empty<ScenarioQuestRecord>(), q => q.id == data.mainQuestId && q.status == ScenarioQuestStatus.Active)) return false;
            if (!string.IsNullOrEmpty(data.trackedQuestId) && !Array.Exists(data.quests ?? Array.Empty<ScenarioQuestRecord>(), q => q.id == data.trackedQuestId && q.status == ScenarioQuestStatus.Active)) return false;
            foreach (var values in new[] { data.choices, data.endings })
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var value in values ?? Array.Empty<ScenarioValueRecord>())
                    if (value == null || !ValidScenarioId(value.id) || !ValidScenarioId(value.value) || !ids.Add(value.id)) return false;
            }
            var counterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in data.counters ?? Array.Empty<ScenarioCounterRecord>())
                if (value == null || !ValidScenarioId(value.id) || value.value < 0 || !counterIds.Add(value.id)) return false;
            var encounterIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in data.encounters ?? Array.Empty<ScenarioEncounterRecord>())
                if (value == null || !ValidScenarioId(value.id) || !ValidScenarioId(value.occurrenceId) || value.captured && !value.resolved ||
                    !encounterIds.Add(EncounterRecordKey(value.id, value.occurrenceId))) return false;
            foreach (var values in new[] { data.unlockedWorlds, data.completedWorlds, data.achievements, data.captureOpportunities, data.completedSteps })
            {
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (string value in values ?? Array.Empty<string>()) if (!ValidScenarioId(value) || !ids.Add(value)) return false;
            }
            return true;
        }

        internal static bool ValidScenarioId(string id, bool allowEmpty = false)
        {
            if (string.IsNullOrEmpty(id)) return allowEmpty;
            if (id.Length > 384 || string.IsNullOrWhiteSpace(id)) return false;
            foreach (char c in id) if (!char.IsLetterOrDigit(c) && c != '-' && c != '_' && c != '.' && c != ':' && c != '/' && c != '%') return false;
            return true;
        }
    }
}
