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
        public ScenarioQuestDefinition[] Scenarios = Array.Empty<ScenarioQuestDefinition>();
        public ScenarioSpawnDefinition[] ScenarioSpawns = Array.Empty<ScenarioSpawnDefinition>();
        public ScenarioEncounterDefinition[] ScenarioEncounters = Array.Empty<ScenarioEncounterDefinition>();
        public ScenarioReward[] ScenarioRewards = Array.Empty<ScenarioReward>();
        public ScenarioEndingDefinition[] ScenarioEndings = Array.Empty<ScenarioEndingDefinition>();

        internal static int Revision { get; private set; }
        private void OnValidate() => Revision++;
    }
}
