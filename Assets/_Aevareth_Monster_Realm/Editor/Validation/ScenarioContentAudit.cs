using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit read-only validation; no authoring, Play Mode, save writes or import hooks.</summary>
    public static class ScenarioContentAudit
    {
        private const string Data = "Assets/_Aevareth_Monster_Realm/Data/Adventure";

        public static IReadOnlyList<string> Inspect(bool includeDisabled = false)
        {
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Data })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Data })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            return ScenarioValidation.Validate(RealmAdventureCatalog.Load(), maps, monsters, CommerceCatalog.Load(), includeDisabled);
        }

        [MenuItem("Tools/Aevareth/Validation/Scenario Content")]
        public static void Run()
        {
            var errors = Inspect();
            foreach (string error in errors) Debug.LogError("Scenario content: " + error);
            if (errors.Count == 0)
            {
                var catalog = RealmAdventureCatalog.Load();
                Debug.Log("Scenario content references and graph structure passed. Runtime opt-in: " + catalog.ScenariosEnabled +
                    ". This does not certify conditional paths, combat balance or device performance.");
            }
        }

        /// <summary>Call with an isolated state and the session's reward applicator. Missing reward effects are reported as incomplete.</summary>
        public static ScenarioSimulationResult Simulate(string questId, WorldProgress initialState,
            Func<WorldProgress, string, string, bool> applyReward = null, int maxStates = 2048, string starterId = null,
            Func<WorldProgress, ScenarioNode, bool> completeEncounter = null) =>
            ScenarioSimulation.Explore(RealmAdventureCatalog.Load(), questId, initialState, applyReward,
                maxStates: maxStates, starterId: starterId, completeEncounter: completeEncounter);
    }
}
