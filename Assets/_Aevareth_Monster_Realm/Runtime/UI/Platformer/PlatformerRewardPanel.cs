using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Binds saved treasure rewards to the authored course overlay.</summary>
    public sealed class PlatformerRewardPanel : MonoBehaviour
    {
        [SerializeField] private Text _title, _rewards;
        [SerializeField] private Button _continue;
        [SerializeField] private Animator _cardAnimator;
        public bool IsOpen => gameObject.activeInHierarchy;

        private void OnEnable() { if (_continue != null) _continue.onClick.AddListener(Close); }
        private void OnDisable() { if (_continue != null) _continue.onClick.RemoveListener(Close); }

        public void Show(string title, string rewards)
        {
            if (_title != null) _title.text = title;
            if (_rewards != null) _rewards.text = rewards;
            gameObject.SetActive(true);
            if (_cardAnimator != null) _cardAnimator.Play("RewardAppear", 0, 0f);
        }

        public void Close() => gameObject.SetActive(false);
    }
}
