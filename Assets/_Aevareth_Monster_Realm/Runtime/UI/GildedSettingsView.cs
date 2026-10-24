using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Atlas access to existing presentation preferences without changing a journey.</summary>
    public sealed class GildedSettingsView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private WorldMapScreen _owner;
        [SerializeField] private Toggle _mute, _motion, _flash;
        [SerializeField] private Slider _volume;
        [SerializeField] private Button _close;
        public bool IsOpen { get; private set; }
        public void Open()
        {
            _mute.SetIsOnWithoutNotify(AevarethUiPreferences.Muted); _motion.SetIsOnWithoutNotify(AevarethUiPreferences.ReducedMotion);
            _flash.SetIsOnWithoutNotify(AevarethUiPreferences.ReducedFlash); _volume.SetValueWithoutNotify(AevarethUiPreferences.UiVolume);
            IsOpen = true; gameObject.SetActive(true); transform.SetAsLastSibling();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_close.gameObject);
        }
        private void OnEnable()
        {
            _close?.onClick.AddListener(Close); _mute?.onValueChanged.AddListener(Mute);
            _motion?.onValueChanged.AddListener(Motion); _flash?.onValueChanged.AddListener(Flash); _volume?.onValueChanged.AddListener(Volume);
        }
        private void OnDisable()
        {
            _close?.onClick.RemoveListener(Close); _mute?.onValueChanged.RemoveListener(Mute);
            _motion?.onValueChanged.RemoveListener(Motion); _flash?.onValueChanged.RemoveListener(Flash); _volume?.onValueChanged.RemoveListener(Volume);
            if (IsOpen) { IsOpen = false; _owner?.GildedSettingsClosed(); }
        }
        private void LateUpdate()
        {
            if (!IsOpen || EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input?.cancel?.action != null && input.cancel.action.WasPerformedThisFrame()) Close();
            else if (EventSystem.current.currentSelectedGameObject == null || !EventSystem.current.currentSelectedGameObject.transform.IsChildOf(transform))
                EventSystem.current.SetSelectedGameObject(_close.gameObject);
        }
        private static void Mute(bool value) => AevarethUiPreferences.Muted = value;
        private static void Motion(bool value) => AevarethUiPreferences.ReducedMotion = value;
        private static void Flash(bool value) => AevarethUiPreferences.ReducedFlash = value;
        private static void Volume(float value) => AevarethUiPreferences.UiVolume = value;
        public void Close() => gameObject.SetActive(false);
        public void OnCancel(BaseEventData eventData) { Close(); eventData.Use(); }
    }
}
