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
        private HomeTutorialSequence _sequence;

        public bool IsOpen => _dialogue != null && _dialogue.IsOpen;
        /// <summary>The shared dialogue is idle, so the tutorial may use it.</summary>
        public bool IsAvailable => _dialogue != null && !_dialogue.CoversInput;

        public void Configure(HomeTutorialSequence sequence) => _sequence = sequence;

        public bool Show(string[] pages, string player, string starter, Action finished, Action skipRequested)
        {
            if (_dialogue == null || pages == null || pages.Length == 0) return false;
            string speaker = _sequence != null ? _sequence.Speaker : "Lira";
            Sprite portrait = _sequence != null ? _sequence.GuidePortrait : null;
            var lines = new DialogueLine[pages.Length];
            for (int i = 0; i < pages.Length; i++)
                lines[i] = new DialogueLine { Speaker = speaker, Portrait = portrait, Text = pages[i] };
            // Android Back / Escape asks to skip instead of silently dismissing a lesson.
            _dialogue.Open(lines, () => { finished?.Invoke(); return true; }, player, starter, skipRequested);
            if (skipRequested != null) _dialogue.ShowSkipAction(_sequence != null ? _sequence.SkipLabel : "Skip tutorial", skipRequested);
            return true;
        }

        public void Hide()
        {
            if (_dialogue != null && _dialogue.IsOpen) _dialogue.Close();
        }
    }
}
