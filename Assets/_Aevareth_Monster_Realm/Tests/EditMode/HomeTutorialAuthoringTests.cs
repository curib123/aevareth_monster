using System.Collections.Generic;
using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Saved Home scene, prefab and sequence bindings for the Home tutorial (source/asset inspection, not live play).</summary>
    public sealed class HomeTutorialAuthoringTests
    {
        private UnityEditor.SceneManagement.SceneSetup[] _previous;

        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();

        [TearDown] public void TearDown()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static HomeTutorialSequence Sequence() => AssetDatabase.LoadAssetAtPath<HomeTutorialSequence>(HomeTutorialAuthoring.SequencePath);

        [Test] public void SequenceRetainsSavedLessonOrderAndCoversTheCurrentHomeScreens()
        {
            var sequence = Sequence();
            Assert.That(sequence, Is.Not.Null);
            Assert.That(sequence.Steps.Select(step => step.Id), Is.EqualTo(new[] { "welcome", "rest", "wake", "codex", "inventory", "shop", "continue" }));
            Assert.That(sequence.GuidePortrait, Is.Not.Null, "The existing guide portrait is reused.");
            string all = string.Join("\n", sequence.Steps.SelectMany(step => step.Beats).SelectMany(beat => beat.Lines));
            foreach (string required in new[]
            {
                "Welcome home, Wayfarer! This is your sanctuary, where you can care for your companions and prepare for the adventures ahead.",
                "After a tough battle, tap Sleep to help an injured companion recover HP. A fainted companion falls asleep automatically.",
                "Sleeping recovers HP. Your companion wakes automatically at full HP and can join your next battle.",
                "Every monster has a story! Open your Codex to discover their abilities, evolution stages, and the companions you've encountered.",
                "Your Inventory holds the items you've collected. You can find Prism Orbs, useful supplies, and adventure rewards here.",
                "Need supplies for your journey? Visit the Shop to find helpful items and special monsters waiting to join your adventure.",
                "Daily claims advance your weekly chest.",
                "Paid draws show the ticket or Crystal cost",
                "Continue Adventure returns to your course."
            }) Assert.That(all, Does.Contain(required));
            Assert.That(sequence.Steps.Single(step => step.Id == "wake").Applies, Is.EqualTo(TutorialStepCondition.OnlyWhileMonsterSleeping));
            Assert.That(sequence.Steps.Last().Beats.Last().Expect, Is.EqualTo(TutorialExpectation.NavigationStarted));
            var fromLeft = sequence.Steps.SelectMany(step => step.Beats).Single(beat => beat.PreferArrowFromLeft);
            Assert.That(fromLeft.TargetIds, Is.EqualTo(new[] { "home.rewards" }));
            Assert.That(sequence.Steps.Length, Is.LessThanOrEqualTo(Aevareth.Core.JourneyProfile.MaxHomeTutorialStep));
        }

        [Test] public void EveryPointBeatNamesATargetThatIsAuthoredOrResolvedDynamically()
        {
            var sequence = Sequence();
            var dynamic = new HashSet<string> { "codex.entry", "inventory.prism", "shop.product" };
            var authored = new HashSet<string>();
            var scene = EditorSceneManager.OpenScene(HomeTutorialAuthoring.HomeScenePath);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var target in root.GetComponentsInChildren<TutorialTarget>(true)) authored.Add(target.Id);
            var shell = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            try { foreach (var target in shell.GetComponentsInChildren<TutorialTarget>(true)) authored.Add(target.Id); }
            finally { PrefabUtility.UnloadPrefabContents(shell); }
            foreach (var beat in sequence.Steps.SelectMany(step => step.Beats).Where(beat => beat.Kind == TutorialBeatKind.Point))
            {
                Assert.That(beat.TargetIds, Is.Not.Empty);
                Assert.That(beat.TargetIds.Any(id => authored.Contains(id) || dynamic.Contains(id)), Is.True, string.Join(",", beat.TargetIds));
            }
        }

        [Test] public void HomeSceneBindsTheControllerToTheExistingControlsAndOneArrow()
        {
            var scene = EditorSceneManager.OpenScene(HomeTutorialAuthoring.HomeScenePath);
            var roots = scene.GetRootGameObjects();
            var controllers = roots.SelectMany(root => root.GetComponentsInChildren<HomeTutorialController>(true)).ToArray();
            Assert.That(controllers, Has.Length.EqualTo(1), "Exactly one tutorial controller.");
            Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<TutorialArrowPresenter>(true)).Count(), Is.EqualTo(1), "One reusable arrow.");
            var fields = new SerializedObject(controllers[0]);
            foreach (string name in new[] { "_sequence", "_dialogue", "_arrow", "_home", "_commerce", "_codex", "_skipDialog" })
                Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, name + " must be bound in the saved scene.");
            Assert.That(fields.FindProperty("_sequence").objectReferenceValue, Is.SameAs(Sequence()));
            var adapter = new SerializedObject(controllers[0].GetComponent<TutorialDialogueAdapter>());
            Assert.That(adapter.FindProperty("_dialogue").objectReferenceValue, Is.InstanceOf<StoryDialogueView>(), "The existing story dialogue is reused.");
            Assert.That(PrefabUtility.IsPartOfPrefabInstance(((TutorialArrowPresenter)fields.FindProperty("_arrow").objectReferenceValue).gameObject), Is.True,
                "The arrow is the saved prefab, not a runtime copy.");

            string[] expected = { "home.sleep", "home.codex", "home.bag", "home.shop", "home.rewards", "rewards.close",
                "home.draw", "draw.details", "draw.detailsBack", "draw.close", "home.continue", "home.atlas", "codex.home", "codex.detailBack" };
            var authored = roots.SelectMany(root => root.GetComponentsInChildren<TutorialTarget>(true)).ToArray();
            foreach (string id in expected) Assert.That(authored.Any(target => target.Id == id), Is.True, id);
            foreach (var target in authored) Assert.That(target.GetComponent<Button>(), Is.Not.Null, target.name + " must be a real existing button.");
            Assert.That(authored.Single(target => target.Id == "home.continue").name, Is.EqualTo("ExploreButton"));
            Assert.That(authored.Single(target => target.Id == "home.codex").name, Is.EqualTo("MonsterCodexButton"));
        }

        [Test] public void MonsterManagementLessonIsAuthoredAndSharesTheExistingHomePresentation()
        {
            var sequence = AssetDatabase.LoadAssetAtPath<HomeTutorialSequence>(MonsterManagementTutorialAuthoring.SequencePath);
            Assert.That(sequence, Is.Not.Null);
            Assert.That(sequence.Steps.Select(step => step.Id), Is.EqualTo(new[]
                { "open-codex", "choose-owned", "equip", "remove", "reequip", "switch-active", "remove-active" }));
            string all = string.Join("\n", sequence.Steps.SelectMany(step => step.Beats).SelectMany(beat => beat.Lines));
            Assert.That(all, Does.Contain("Equip action"));
            Assert.That(all, Does.Contain("Use Unequip"));
            Assert.That(all, Does.Contain("My Monsters"));
            Assert.That(all, Does.Contain("Make Lead"));
            Assert.That(all, Does.Contain("Release is in a companion"));
            Assert.That(all, Does.Not.Contain("Captured / Equipped"));
            var dynamicIds = sequence.Steps.SelectMany(step => step.Beats).SelectMany(beat => beat.TargetIds ?? new string[0]);
            Assert.That(dynamicIds, Does.Contain("codex.partyAction"));
            Assert.That(dynamicIds, Does.Contain("home.reserve"));
            Assert.That(sequence.ContextualSteps.Select(step => step.Applies), Is.EqualTo(new[]
                { TutorialStepCondition.UnequippedSkillVisible, TutorialStepCondition.StatPointsAvailable,
                    TutorialStepCondition.FullPartyWithReserves, TutorialStepCondition.WakeActionVisible }));
            Assert.That(sequence.Steps.SelectMany(step => step.Beats).Select(beat => beat.Expect), Does.Contain(TutorialExpectation.CompanionEquipped));
            Assert.That(sequence.Steps.SelectMany(step => step.Beats).Select(beat => beat.Expect), Does.Contain(TutorialExpectation.ActiveCompanionChanged));

            var scene = EditorSceneManager.OpenScene(MonsterManagementTutorialAuthoring.HomeScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                var canvas = roots.Single(root => root.name == "Home Canvas");
                var management = canvas.GetComponentsInChildren<MonsterManagementTutorialController>(true).Single();
                var fields = new SerializedObject(management);
                foreach (string name in new[] { "_sequence", "_dialogue", "_arrow", "_home", "_commerce", "_codex", "_skipDialog" })
                    Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, name + " must be bound in the saved scene.");
                Assert.That(fields.FindProperty("_sequence").objectReferenceValue, Is.SameAs(sequence));
                var homeController = canvas.GetComponentsInChildren<HomeTutorialController>(true).Single();
                var homeFields = new SerializedObject(homeController);
                Assert.That(fields.FindProperty("_dialogue").objectReferenceValue, Is.SameAs(homeFields.FindProperty("_dialogue").objectReferenceValue));
                Assert.That(fields.FindProperty("_arrow").objectReferenceValue, Is.SameAs(homeFields.FindProperty("_arrow").objectReferenceValue));
                var authored = canvas.GetComponentsInChildren<TutorialTarget>(true).Select(target => target.Id).ToArray();
                Assert.That(authored, Is.SupersetOf(new[] { "codex.ownedTab", "codex.allTab" }));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test] public void ArrowPrefabNeverBlocksInputAndSortsBelowTheDialogue()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HomeTutorialAuthoring.ArrowPrefabPath);
            Assert.That(prefab, Is.Not.Null);
            var canvas = prefab.GetComponent<Canvas>();
            Assert.That(canvas.overrideSorting, Is.True);
            Assert.That(canvas.sortingOrder, Is.GreaterThan(0).And.LessThan(31500), "Above Home panels, below the story dialogue.");
            Assert.That(prefab.GetComponent<GraphicRaycaster>(), Is.Null);
            var group = prefab.GetComponent<CanvasGroup>();
            Assert.That(group.blocksRaycasts, Is.False);
            Assert.That(group.interactable, Is.False);
            foreach (var graphic in prefab.GetComponentsInChildren<Graphic>(true)) Assert.That(graphic.raycastTarget, Is.False, graphic.name);
            var fields = new SerializedObject(prefab.GetComponent<TutorialArrowPresenter>());
            foreach (string name in new[] { "_root", "_anchor", "_arrow", "_glow", "_group" })
                Assert.That(fields.FindProperty(name).objectReferenceValue, Is.Not.Null, name);
            foreach (string path in new[] { HomeTutorialAuthoring.ArrowSpritePath, HomeTutorialAuthoring.GlowSpritePath })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite));
                Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(new System.IO.FileInfo(path).Length, Is.LessThan(40 * 1024), "Tutorial art stays small for the APK.");
            }
        }

        [Test] public void DialoguePrefabOwnsTheSkipActionAndSettingsHelpOwnsReplay()
        {
            var dialogue = PrefabUtility.LoadPrefabContents(HomeTutorialAuthoring.DialoguePrefabPath);
            try
            {
                var fields = new SerializedObject(dialogue.GetComponentInChildren<StoryDialogueView>(true));
                Assert.That(fields.FindProperty("_skipButton").objectReferenceValue, Is.InstanceOf<Button>());
                Assert.That(fields.FindProperty("_skipLabel").objectReferenceValue, Is.InstanceOf<Text>());
                Assert.That(((Button)fields.FindProperty("_skipButton").objectReferenceValue).gameObject.activeSelf, Is.False, "Hidden unless a tutorial asks for it.");
            }
            finally { PrefabUtility.UnloadPrefabContents(dialogue); }

            var shell = PrefabUtility.LoadPrefabContents("Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab");
            try
            {
                var settings = shell.GetComponentInChildren<SharedSettingsView>(true);
                var fields = new SerializedObject(settings);
                var replay = (Button)fields.FindProperty("_replayTutorialButton").objectReferenceValue;
                Assert.That(replay, Is.Not.Null);
                var help = (GameObject)fields.FindProperty("_helpPage").objectReferenceValue;
                Assert.That(replay.transform.IsChildOf(help.transform), Is.True, "Replay lives under Settings > Help.");
                Assert.That(replay.GetComponentInChildren<Text>(true).text, Is.EqualTo("Replay Home Tutorial"));
                Assert.That(replay.onClick.GetPersistentEventCount(), Is.Zero, "The runtime owner binds replay.");
                Assert.That(shell.GetComponentsInChildren<TutorialTarget>(true).Select(target => target.Id).Distinct(),
                    Is.SupersetOf(new[] { "commerce.dockHome", "commerce.close", "commerce.closeDetail" }));
            }
            finally { PrefabUtility.UnloadPrefabContents(shell); }
        }

        [Test] public void TutorialCuesAreRegisteredInTheExistingSfxCatalog()
        {
            var catalog = JsonUtility.FromJson<NonSkillSfxCatalog>(Resources.Load<TextAsset>(NonSkillSfxPlayer.CatalogResource).text);
            foreach (string id in new[] { "sfx_tutorial_arrow", "sfx_tutorial_target", "sfx_tutorial_step", "sfx_tutorial_complete" })
            {
                var cue = catalog.cues.SingleOrDefault(item => item.id == id);
                Assert.That(cue, Is.Not.Null, id);
                Assert.That(Resources.Load<AudioClip>(cue.resource), Is.Not.Null, id + " clip");
                Assert.That(Resources.Load<AudioClip>(cue.resource).length, Is.LessThan(1.6f));
            }
        }
    }
}
