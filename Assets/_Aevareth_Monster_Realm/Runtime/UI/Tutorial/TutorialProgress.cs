using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Tracks completed Home tutorial steps. A first-time run commits every step through AppRoot (the journey profile
    /// document, so it travels with autosave and .aevsave exports); a replay is session-only and touches nothing.
    /// </summary>
    public sealed class TutorialProgress
    {
        private readonly AppRoot _root;
        private readonly TutorialLesson _lesson;
        public bool Persistent { get; }
        public int StepCount { get; }
        public int CompletedSteps { get; private set; }
        public bool IsFinished => CompletedSteps >= StepCount;

        private TutorialProgress(AppRoot root, bool persistent, int stepCount, int completed, TutorialLesson lesson)
        {
            _root = root; _lesson = lesson; Persistent = persistent; StepCount = Mathf.Max(0, stepCount);
            CompletedSteps = Mathf.Clamp(completed, 0, StepCount);
        }

        /// <summary>Resumes the saved journey tutorial, or null when the journey does not owe it.</summary>
        public static TutorialProgress ForJourney(AppRoot root, int stepCount)
        {
            if (root == null || !root.SavedProfile.ShouldOfferHomeTutorial) return null;
            return new TutorialProgress(root, true, stepCount, root.SavedProfile.HomeTutorialStep, TutorialLesson.Home);
        }

        /// <summary>Resumes a saved contextual lesson, or null until its gameplay milestone is true.</summary>
        public static TutorialProgress ForJourney(AppRoot root, TutorialLesson lesson, int stepCount)
        {
            if (root == null || !root.SavedProfile.ShouldOfferLesson(lesson)) return null;
            return new TutorialProgress(root, true, stepCount, root.SavedProfile.LessonStep(lesson), lesson);
        }

        public static TutorialProgress ForReplay(int stepCount) => new TutorialProgress(null, false, stepCount, 0, TutorialLesson.Home);

        /// <summary>Counts one finished step and, for the real tutorial, autosaves it.</summary>
        public void CompleteStep()
        {
            if (IsFinished) return;
            CompletedSteps++;
            Persist();
        }

        public void Complete()
        {
            CompletedSteps = StepCount;
            if (!Persistent || _root == null) return;
            Persist();
            if (_root.SavedProfile.LessonStatus(_lesson) == HomeTutorialStatus.Pending && !_root.CompleteLesson(_lesson, StepCount))
                Debug.LogWarning("Tutorial completion could not be saved; it will be offered again.");
        }

        public void Skip()
        {
            if (!Persistent || _root == null) return;
            if (_root.SavedProfile.LessonStatus(_lesson) == HomeTutorialStatus.Pending && !_root.SkipLesson(_lesson))
                Debug.LogWarning("Skipping the tutorial could not be saved; it will be offered again.");
        }

        // A failed autosave never blocks the lesson; later steps catch the saved profile up.
        private void Persist()
        {
            if (!Persistent || _root == null) return;
            while (_root.SavedProfile.LessonStatus(_lesson) == HomeTutorialStatus.Pending && _root.SavedProfile.LessonStep(_lesson) < CompletedSteps)
                if (!_root.AdvanceLesson(_lesson, _root.SavedProfile.LessonStep(_lesson)))
                {
                    Debug.LogWarning("Tutorial progress could not be saved.");
                    return;
                }
        }
    }

    /// <summary>One-shot hand-off between Settings &gt; Help and the Home tutorial controller.</summary>
    public static class HomeTutorialLauncher
    {
        private static System.Func<bool> _replayHandler;
        /// <summary>Set when Replay was requested away from Home; the Home controller consumes it after the scene loads.</summary>
        public static bool ReplayPending { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { _replayHandler = null; ReplayPending = false; }

        public static void Attach(System.Func<bool> handler) => _replayHandler = handler;
        public static void Detach(System.Func<bool> handler) { if (_replayHandler == handler) _replayHandler = null; }
        /// <summary>True when a Home controller is present and accepted the request.</summary>
        public static bool RequestReplay() => _replayHandler != null && _replayHandler();
    }
}
