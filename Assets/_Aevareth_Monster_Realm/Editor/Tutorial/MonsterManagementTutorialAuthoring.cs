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

        internal static void UpgradeGuidance()
        {
            var sequence = AuthorSequence();
            if (sequence.ContextualSteps.Length != 0) return;
            sequence.Steps = BuildSteps();
            sequence.ContextualSteps = BuildContextualSteps();
            EditorUtility.SetDirty(sequence);
        }

        internal static void AuthorCodexGuidance()
        {
            var sequence = AuthorSequence();
            var revised = BuildSteps();
            if (!sequence.Steps.Select(step => step.Id).SequenceEqual(revised.Select(step => step.Id)))
                throw new InvalidOperationException("The saved lesson order must stay compatible with journey progress.");
            foreach (var step in revised.Skip(1))
            {
                var existing = sequence.Steps.Single(saved => saved.Id == step.Id);
                existing.Beats = step.Beats;
            }
            var tips = sequence.ContextualSteps.ToList();
            foreach (var tip in BuildContextualSteps())
                if (!tips.Any(saved => saved.Id == tip.Id)) tips.Add(tip);
            sequence.ContextualSteps = tips.ToArray();
            EditorUtility.SetDirty(sequence);
        }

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
            sequence.ContextualSteps = BuildContextualSteps();
            AssetDatabase.CreateAsset(sequence, SequencePath);
            AssetDatabase.SaveAssets();
            return sequence;
        }

        private static TutorialBeat Say(TutorialContext context, params string[] lines) =>
            new TutorialBeat { Kind = TutorialBeatKind.Say, Context = context, Lines = lines };

        private static TutorialBeat Point(TutorialContext context, string id, TutorialContext expected,
            TutorialExpectation outcome = TutorialExpectation.None, string fallback = null)
            => new TutorialBeat { Kind = TutorialBeatKind.Point, Context = context, TargetIds = new[] { id },
                ExpectContext = expected, Expect = outcome, FallbackLine = fallback };

        private static TutorialStepDefinition[] BuildSteps() => new[]
        {
            new TutorialStepDefinition { Id = "open-codex", Beats = new[]
            {
                Say(TutorialContext.Home, "You have more than one companion now. Open the Codex to manage your party."),
                Point(TutorialContext.Home, "home.codex", TutorialContext.Codex)
            } },
            new TutorialStepDefinition { Id = "choose-owned", Beats = new[]
            {
                Say(TutorialContext.Codex, "Open My Monsters. Your four battle slots sit above your reserves."),
                Point(TutorialContext.Codex, "codex.ownedTab", TutorialContext.CodexOwned)
            } },
            new TutorialStepDefinition { Id = "equip", Beats = new[]
            {
                Say(TutorialContext.CodexOwned, "Use the Equip action on a reserve to fill an empty battle slot."),
                Point(TutorialContext.CodexOwned, "codex.partyAction", TutorialContext.CodexOwned,
                    TutorialExpectation.CompanionEquipped, "With four slots filled, Equip lets you choose a companion to replace.")
            } },
            new TutorialStepDefinition { Id = "remove", Beats = new[]
            {
                Say(TutorialContext.CodexOwned, "Use Unequip on a party slot to return that companion to your reserves. Its training stays with it.")
            } },
            new TutorialStepDefinition { Id = "reequip", Beats = new[]
            {
                Say(TutorialContext.CodexOwned, "Equip brings a reserve back. If all four slots are full, choose who returns to the reserves.")
            } },
            new TutorialStepDefinition { Id = "switch-active", Beats = new[]
            {
                Say(TutorialContext.CodexOwned, "The crown marks your lead. Choose Make Lead on another ready companion, or switch from Home."),
                Point(TutorialContext.CodexOwned, "codex.home", TutorialContext.Home),
                Say(TutorialContext.Home, "Tap another ready companion on the Home strip to lead your next adventure."),
                Point(TutorialContext.Home, "home.reserve", TutorialContext.Home, TutorialExpectation.ActiveCompanionChanged,
                    "Your lead can switch once another equipped companion is ready.")
            } },
            new TutorialStepDefinition { Id = "remove-active", Beats = new[]
            {
                Say(TutorialContext.Home, "Wake a sleeping companion when you need it. A fainted companion must recover to full HP.",
                    "Release is in a companion’s details. Confirming it takes the companion out of your collection.")
            } }
        };

        private static TutorialStepDefinition[] BuildContextualSteps() => new[]
        {
            new TutorialStepDefinition { Id = "home-skill-loadout", Applies = TutorialStepCondition.UnequippedSkillVisible, Beats = new[]
            {
                Say(TutorialContext.CodexDetail, "A skill is ready to learn. Inspect its element and effect, then choose a slot if you want to use a Skill Memory Tome.")
            } },
            new TutorialStepDefinition { Id = "home-stat-allocation", Applies = TutorialStepCondition.StatPointsAvailable, Beats = new[]
            {
                Say(TutorialContext.CodexDetail, "You have stat points to spend. Choose + beside the stat you want to raise, or save your points for later.")
            } },
            new TutorialStepDefinition { Id = "codex-full-party", Applies = TutorialStepCondition.FullPartyWithReserves, Beats = new[]
            {
                Say(TutorialContext.CodexOwned, "All four slots are filled. Equip a reserve, then choose who it replaces. Both companions stay yours.")
            } },
            new TutorialStepDefinition { Id = "codex-wake-companion", Applies = TutorialStepCondition.WakeActionVisible, Beats = new[]
            {
                Say(TutorialContext.CodexDetail, "Wake ends this rest. Your companion keeps its party slot or reserve place.")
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
