using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive authoring for the one-shot captured-party lesson.</summary>
    public static class MonsterManagementTutorialAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string SequencePath = Root + "/Data/Tutorial/MonsterManagementTutorialSequence.asset";
        public const string HomeScenePath = Root + "/Scenes/Home/Home.unity";
        private const string MapPath = Root + "/Data/Adventure/Maps/verdant-reach.asset";

        [MenuItem("Tools/Aevareth/Tutorial/Author Monster Management Tutorial")]
        public static void AuthorAll()
        {
            Require();
            var sequence = AuthorSequence();
            AuthorHomeScene(sequence);
            AssetDatabase.SaveAssets();
            Debug.Log("Monster management tutorial authored.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.MonsterManagementTutorialAuthoring.AuthorAllBatch</summary>
        public static void AuthorAllBatch() => AuthorAll();

        private static void Require()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
        }

        public static HomeTutorialSequence AuthorSequence()
        {
            var existing = AssetDatabase.LoadAssetAtPath<HomeTutorialSequence>(SequencePath);
            if (existing != null) return existing;
            EnsureFolder(Root + "/Data/Tutorial");
            var sequence = ScriptableObject.CreateInstance<HomeTutorialSequence>();
            var script = AssetDatabase.LoadAssetAtPath<BattleTutorialScript>(Root + "/Data/Tutorial/BattleTutorialScript.asset");
            sequence.Speaker = script != null ? script.Speaker : "Lira";
            sequence.GuidePortrait = script != null ? script.GuidePortrait : null;
            if (sequence.GuidePortrait == null)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
                if (map != null && map.Nodes != null)
                    foreach (var node in map.Nodes)
                        if (node != null && node.Id == "keeper") { sequence.GuidePortrait = node.Portrait; break; }
            }
            sequence.SkipLabel = "Skip lesson";
            sequence.SkipTitle = "Skip this lesson?";
            sequence.SkipBody = "You can manage your party from the Codex any time. This lesson will not interrupt you again.";
            sequence.SkipYes = "Skip";
            sequence.SkipNo = "Keep learning";
            sequence.FallbackSeconds = 5f;
            sequence.Steps = BuildSteps();
            AssetDatabase.CreateAsset(sequence, SequencePath);
            AssetDatabase.SaveAssets();
            return sequence;
        }

        private static TutorialBeat Say(TutorialContext context, params string[] lines) =>
            new TutorialBeat { Kind = TutorialBeatKind.Say, Context = context, Lines = lines };

        private static TutorialBeat Point(TutorialContext context, string id, TutorialContext expected)
            => new TutorialBeat { Kind = TutorialBeatKind.Point, Context = context, TargetIds = new[] { id }, ExpectContext = expected };

        private static TutorialStepDefinition[] BuildSteps() => new[]
        {
            new TutorialStepDefinition { Id = "open-codex", Beats = new[]
            {
                Say(TutorialContext.Home, "A new companion joined your team! The Codex is where you manage who travels with you."),
                Point(TutorialContext.Home, "home.codex", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "choose-owned", Beats = new[]
            {
                Say(TutorialContext.Codex, "Open Captured / Equipped to see the monsters you own. The party appears first, followed by captured reserves."),
                Point(TutorialContext.Codex, "codex.ownedTab", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "equip", Beats = new[]
            {
                Say(TutorialContext.Codex, "A reserve monster is ready to join the active team. Tap its Equip action when you want to bring it along."),
                Point(TutorialContext.Codex, "codex.partyAction", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "remove", Beats = new[]
            {
                Say(TutorialContext.Codex, "The same action now says Remove. Removing takes this monster out of the active team, but keeps it safely in your collection."),
                Point(TutorialContext.Codex, "codex.partyAction", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "reequip", Beats = new[]
            {
                Say(TutorialContext.Codex, "You can re-equip that reserve whenever you like. The active team can hold up to four companions."),
                Point(TutorialContext.Codex, "codex.partyAction", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "switch-active", Beats = new[]
            {
                Say(TutorialContext.Codex, "Equipped companions travel together. Your Home party strip lets you switch which one is active for the next adventure."),
                Point(TutorialContext.Codex, "codex.home", TutorialContext.Home),
                Say(TutorialContext.Home, "Tap the reserve companion's Home card to make it active. This changes the lead monster without removing anyone from the team."),
                Point(TutorialContext.Home, "home.reserve", TutorialContext.Home)
            } },
            new TutorialStepDefinition { Id = "remove-active", Beats = new[]
            {
                Say(TutorialContext.Home, "To remove the active companion from the party, return to the Codex and use its Remove action. Collection removal is a separate confirmation and is permanent."),
                Point(TutorialContext.Home, "home.codex", TutorialContext.Codex),
                Point(TutorialContext.Codex, "codex.ownedTab", TutorialContext.Codex),
                Point(TutorialContext.Codex, "codex.partyAction", TutorialContext.Codex),
                Say(TutorialContext.Codex, "That is the full loop: equip a reserve, re-equip it later, switch the active lead from Home, or remove it from the active team while keeping the capture."),
            } }
        };

        private static void AuthorHomeScene(HomeTutorialSequence sequence)
        {
            var scene = SceneManager.GetSceneByPath(HomeScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Additive);
            try
            {
                var canvasObject = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Home Canvas");
                if (canvasObject == null) throw new InvalidOperationException("The Home scene has no Home Canvas.");
                var canvas = canvasObject.transform;
                bool changed = false;
                changed |= AddTargetAt(canvas, "Monster Codex Screen/Codex Portrait/Codex Library/Codex Party Tabs/Captured Equipped Monsters", "codex.ownedTab");
                changed |= AddTargetAt(canvas, "Monster Codex Screen/Codex Portrait/Codex Library/Codex Party Tabs/All Monster Codex", "codex.allTab");

                var existing = canvasObject.GetComponentsInChildren<MonsterManagementTutorialController>(true).SingleOrDefault();
                if (existing == null)
                {
                    var home = canvasObject.GetComponent<HomeScreen>();
                    var commerce = canvasObject.GetComponent<CommerceHost>();
                    var codex = canvas.Find("Monster Codex Screen")?.GetComponent<MonsterCodexView>();
                    var adapter = canvasObject.GetComponentsInChildren<TutorialDialogueAdapter>(true).FirstOrDefault();
                    var arrow = canvasObject.GetComponentsInChildren<TutorialArrowPresenter>(true).SingleOrDefault();
                    var story = canvasObject.GetComponentsInChildren<StoryDialogueView>(true).FirstOrDefault();
                    var skip = canvasObject.GetComponentsInChildren<SaveDialog>(true).FirstOrDefault(dialog => dialog.name == "Tutorial Skip Dialog");
                    if (home == null || commerce == null || codex == null || adapter == null || story == null || arrow == null || skip == null)
                        throw new InvalidOperationException("The Home scene must be authored with the shared tutorial dialogue, arrow and skip dialog first.");

                    var host = new GameObject("Monster Management Tutorial", typeof(RectTransform), typeof(MonsterManagementTutorialController));
                    host.layer = canvasObject.layer;
                    host.transform.SetParent(canvas, false);
                    var rect = (RectTransform)host.transform;
                    rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var fields = new SerializedObject(host.GetComponent<MonsterManagementTutorialController>());
                    fields.FindProperty("_sequence").objectReferenceValue = sequence;
                    fields.FindProperty("_dialogue").objectReferenceValue = adapter;
                    fields.FindProperty("_arrow").objectReferenceValue = arrow;
                    fields.FindProperty("_home").objectReferenceValue = home;
                    fields.FindProperty("_commerce").objectReferenceValue = commerce;
                    fields.FindProperty("_codex").objectReferenceValue = codex;
                    fields.FindProperty("_skipDialog").objectReferenceValue = skip;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
                if (!changed) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Home scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool AddTargetAt(Transform canvas, string path, string id)
        {
            var found = canvas.Find(path);
            if (found == null) throw new InvalidOperationException("The Home scene is missing '" + path + "'.");
            foreach (var existing in found.GetComponents<TutorialTarget>()) if (existing.Id == id) return false;
            var target = found.gameObject.AddComponent<TutorialTarget>();
            var fields = new SerializedObject(target);
            fields.FindProperty("_id").stringValue = id;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
