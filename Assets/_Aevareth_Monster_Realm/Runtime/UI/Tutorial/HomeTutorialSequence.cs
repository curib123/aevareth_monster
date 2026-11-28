using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Where a tutorial beat belongs. Dialogue for another place is skipped; arrows wait until the player is here.</summary>
    public enum TutorialContext
    {
        Any = 0, Home = 1, Codex = 2, CodexDetail = 3, Inventory = 4, Shop = 5, Other = 6,
        InventoryDetail = 7, ShopDetail = 8, Rewards = 9, Draw = 10, DrawDetails = 11, CodexOwned = 12
    }

    /// <summary>A real outcome the tutorial verifies after the player taps the highlighted control.</summary>
    public enum TutorialExpectation
    {
        None = 0, MonsterSleepChanged = 1, MonsterAwake = 2, NavigationStarted = 3,
        CompanionEquipped = 4, ActiveCompanionChanged = 5
    }

    public enum TutorialBeatKind { Say = 0, Point = 1 }

    /// <summary>One conversation or one guided tap. Steps are ordered lists of beats.</summary>
    [Serializable]
    public sealed class TutorialBeat
    {
        public TutorialBeatKind Kind;
        [Tooltip("Where this beat belongs. A Say beat for another place is skipped; a Point beat waits here.")]
        public TutorialContext Context = TutorialContext.Home;
        [Tooltip("Say: one dialogue page per entry. {player} and {starter} are replaced.")]
        [TextArea(2, 6)] public string[] Lines = Array.Empty<string>();
        [Tooltip("Point: registered target ids in priority order. The first available, interactable target is highlighted.")]
        public string[] TargetIds = Array.Empty<string>();
        [Tooltip("Point: the place the player must be in after tapping the target.")]
        public TutorialContext ExpectContext = TutorialContext.Any;
        [Tooltip("Point: an additional real outcome required after the tap.")]
        public TutorialExpectation Expect = TutorialExpectation.None;
        [Tooltip("Point: skipped when no target is available instead of waiting for one.")]
        public bool Optional;
        [Tooltip("Point: place the arrow to the left of the control when the safe area has room.")]
        public bool PreferArrowFromLeft;
        [Tooltip("Point: said, then the beat is skipped, when the required target stays unavailable.")]
        [TextArea(2, 4)] public string FallbackLine;
    }

    public enum TutorialStepCondition
    {
        Always = 0, OnlyWhileMonsterSleeping = 1, UnequippedSkillVisible = 2, StatPointsAvailable = 3,
        FullPartyWithReserves = 4, WakeActionVisible = 5
    }

    [Serializable]
    public sealed class TutorialStepDefinition
    {
        public string Id;
        [Tooltip("A conditional step that does not apply is counted as complete without showing anything.")]
        public TutorialStepCondition Applies = TutorialStepCondition.Always;
        public TutorialBeat[] Beats = Array.Empty<TutorialBeat>();
    }

    /// <summary>Authored dialogue, target identifiers and completion conditions for the Home tutorial.</summary>
    [CreateAssetMenu(menuName = "Aevareth/Home Tutorial Sequence")]
    public sealed class HomeTutorialSequence : ScriptableObject
    {
        public string Speaker = "Lira";
        public Sprite GuidePortrait;
        public string SkipLabel = "Skip tutorial";
        public string SkipTitle = "Skip the tutorial?";
        [TextArea(2, 4)] public string SkipBody = "You can replay it any time from Settings > Help.";
        public string SkipYes = "Yes";
        public string SkipNo = "No";
        [Min(1f)] public float FallbackSeconds = 4f;
        public TutorialStepDefinition[] Steps = Array.Empty<TutorialStepDefinition>();
        [Tooltip("One-time tips shown when an authored condition becomes true on its live screen. Keep the IDs stable.")]
        public TutorialStepDefinition[] ContextualSteps = Array.Empty<TutorialStepDefinition>();
    }
}
