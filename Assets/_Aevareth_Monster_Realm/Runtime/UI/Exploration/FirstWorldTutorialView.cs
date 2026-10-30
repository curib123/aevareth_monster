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
            "Tap a highlighted node to walk along its connected path. Conversations, encounters and chests open after you arrive. Your progress saves after each completed interaction.",
            "Open the quest panel to read your Journal. Choose Side quests, then Visit for camps, habitats and optional discoveries. Tap the highlighted nodes to follow the route, or choose another available branch.",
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
