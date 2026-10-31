using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>One saved tutorial checkpoint per fully acknowledged conversation.</summary>
    public sealed class FirstWorldTutorialView : MonoBehaviour
    {
        [SerializeField] private StoryDialogueView _dialogue;
        private Action<int> _advance;
        private int _page;
        public int Page => _page;
        public bool IsDialogueVisible => _dialogue != null && _dialogue.IsOpen;
        public static readonly string[] Pages = {
            "{player}, welcome to Verdant Reach. Your bond with {starter} is the first light of a new journey.",
            "Use the left and right controls to walk, and Jump to cross gaps. Conversations, encounters and chests open when you reach them. Your progress saves after each completed interaction.",
            "Open Journal to review your quests, camps and clues. Choose Visit for directions to an available destination, then walk there. New realms appear on the Atlas when unlocked; some are still being prepared.",
            "Your companions recover automatically at Home. The Journal keeps saved clues, and the Codex records discoveries. Your next encounter will explain battle controls when you need them." };

        public void Present(int page, string player, string starter, Sprite guide, Action<int> advance)
        {
            _page = page; _advance = advance; gameObject.SetActive(true);
            _dialogue.Open(_dialogue.Resolve("tutorial/" + page, "Lira", guide, Pages[Mathf.Clamp(page, 0, Pages.Length - 1)]),
                () => { _advance?.Invoke(_page); return false; }, player, starter);
        }
        public void ShowSaveError(string message) => _dialogue.ShowError(message);
    }
}
