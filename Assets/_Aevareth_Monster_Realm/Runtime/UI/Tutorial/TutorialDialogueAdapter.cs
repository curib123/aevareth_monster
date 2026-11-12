using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Presents tutorial lines through the existing sequential character dialogue (portrait, typewriter, tap to continue)
    /// with one subtle Skip action. It owns no dialogue state beyond the single open conversation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialDialogueAdapter : MonoBehaviour
    {
        [SerializeField] private StoryDialogueView _dialogue;
        private string _speaker = "Lira", _skipLabel = "Skip tutorial";
        private Sprite _portrait;

        public bool IsOpen => _dialogue != null && _dialogue.IsOpen;
        /// <summary>The shared dialogue is idle, so the tutorial may use it.</summary>
        public bool IsAvailable => _dialogue != null && !_dialogue.CoversInput;

        public void Configure(HomeTutorialSequence sequence)
        {
            if (sequence != null) Configure(sequence.Speaker, sequence.GuidePortrait, sequence.SkipLabel);
        }

        /// <summary>The speaker, portrait and skip wording shared by one lesson owner.</summary>
        public void Configure(string speaker, Sprite portrait, string skipLabel)
        {
            _speaker = string.IsNullOrWhiteSpace(speaker) ? "Lira" : speaker;
            _portrait = portrait;
            _skipLabel = string.IsNullOrWhiteSpace(skipLabel) ? "Skip tutorial" : skipLabel;
        }

        public bool Show(string[] pages, string player, string starter, Action finished, Action skipRequested)
        {
            if (_dialogue == null || pages == null || pages.Length == 0) return false;
            var lines = new DialogueLine[pages.Length];
            for (int i = 0; i < pages.Length; i++)
                lines[i] = new DialogueLine { Speaker = _speaker, Portrait = _portrait, Text = pages[i] };
            // Android Back / Escape asks to skip instead of silently dismissing a lesson.
            _dialogue.Open(lines, () => { finished?.Invoke(); return true; }, player, starter, skipRequested);
            if (skipRequested != null) _dialogue.ShowSkipAction(_skipLabel, skipRequested);
            return true;
        }

        public void Hide()
        {
            if (_dialogue != null && _dialogue.IsOpen) _dialogue.Close();
        }
    }
}
