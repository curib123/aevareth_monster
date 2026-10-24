using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Read-only skill presentation; finite uses and learning remain owned by the caller.</summary>
    public sealed class SkillCardPanel : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Text _title, _role, _effect, _uses, _state;
        [SerializeField] private CelestialPanelGraphic _shell, _socket;
        [SerializeField] private GameObject _focus;
        [SerializeField] private RectTransform _iconArea;
        private BattleSkill _skill;
        public Image Icon => _icon;
        public BattleSkill Skill => _skill;

        public void Show(BattleSkill skill, Sprite icon, int uses, string state, bool locked, bool compact = false)
        {
            _skill = skill;
            _icon.sprite = skill != null ? icon : null;
            _icon.enabled = _icon.sprite != null;
            _title.text = skill != null ? skill.DisplayName : "Empty slot";
            _role.text = skill != null ? Elements.DisplayName(skill.Element) + " · " + skill.Role : string.Empty;
            _effect.text = skill != null ? skill.Description : string.Empty;
            string status = skill != null ? state ?? (locked ? "Unlearned" : "Learned") : string.Empty;
            int separator = locked && !compact ? status.IndexOf(" · ", System.StringComparison.Ordinal) : -1;
            _state.text = separator >= 0 ? status.Substring(0, separator) + "\n" + status.Substring(separator + 3) : status;
            _uses.text = skill == null ? string.Empty : uses < 0 ? skill.MaxUses + " uses · reference" :
                Mathf.Clamp(uses, 0, skill.MaxUses) + " / " + skill.MaxUses + " uses";
            MapElement element = skill != null ? skill.Element : MapElement.Grass;
            _shell.Element = _socket.Element = element;
            _icon.color = locked ? new Color(.72f, .78f, .88f, .68f) : Color.white;
            _state.color = locked ? new Color(.64f, .73f, .85f) : new Color(.44f, .95f, .76f);
            if (_shell.Gilded)
            {
                _title.color = _role.color = _effect.color = _uses.color = new Color(.063f,.173f,.188f);
                _state.color = locked ? new Color(.40f,.43f,.41f) : new Color(.10f,.39f,.24f);
            }
            _effect.gameObject.SetActive(!compact && skill != null);
            Layout(compact);
        }

        private void Layout(bool compact)
        {
            Region(_iconArea, .02f, compact ? .10f : .12f, compact ? .22f : .21f, compact ? .90f : .91f);
            Region(_title.rectTransform, .24f, compact ? .59f : .75f, .96f, .97f);
            Region(_role.rectTransform, .24f, compact ? .33f : .55f, .67f, compact ? .60f : .75f);
            Region(_effect.rectTransform, .24f, .34f, .96f, .55f);
            Region(_state.rectTransform, .24f, .025f, .96f, .33f);
            Region(_uses.rectTransform, .68f, compact ? .33f : .55f, .96f, compact ? .60f : .75f);
            _title.fontSize = _title.resizeTextMaxSize = compact ? 27 : 32;
            _role.fontSize = _role.resizeTextMaxSize = compact ? 20 : 24;
            _uses.fontSize = _uses.resizeTextMaxSize = compact ? 20 : 24;
            _state.fontSize = _state.resizeTextMaxSize = compact ? 18 : 22;
            _state.alignment = compact ? TextAnchor.MiddleLeft : TextAnchor.UpperLeft;
        }
        private static void Region(RectTransform rect, float left, float bottom, float right, float top)
        { rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top); rect.offsetMin = rect.offsetMax = Vector2.zero; }
        public void OnSelect(BaseEventData eventData) { if (_focus != null) _focus.SetActive(true); }
        public void OnDeselect(BaseEventData eventData) { if (_focus != null) _focus.SetActive(false); }
        private void OnDisable() { if (_focus != null) _focus.SetActive(false); }
    }
}
