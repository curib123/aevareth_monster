using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shared presentation only. Selection, discovery and recovery belong to the calling screen/session.</summary>
    [DisallowMultipleComponent]
    public sealed class MonsterCardPanel : MonoBehaviour, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private Image _portrait, _aura, _rune, _emblem, _hpFill, _shimmer, _selected;
        [SerializeField] private Text _name, _element, _level, _hp, _status, _eta, _zzz;
        [SerializeField] private GameObject _health;
        [SerializeField] private Outline _focus;
        [SerializeField] private Image _levelPlate;
        [SerializeField] private Sprite[] _elementIcons = Array.Empty<Sprite>();
        [SerializeField] private Color[] _elementColors = Array.Empty<Color>();
        [SerializeField] private string[] _formKeys = Array.Empty<string>();
        [SerializeField] private Rect[] _visibleRects = Array.Empty<Rect>();
        private Sprite _lastSprite;
        private Vector2 _lastSize;
        private bool _silhouette;
        private float _fillTarget;
        private Vector2 _zzzOrigin;
        private MonsterDefinition _shownMonster;
        private int _mode = -1;
        private string _artKey;
        public Image Portrait => _portrait;
        public Text NameLabel => _name;
        public Text LevelLabel => _level;
        public Text ElementLabel => _element;
        public Text StatusLabel => _status;
        public Text HpLabel => _hp;
        public Text EtaLabel => _eta;
        public bool IsSleeping { get; private set; }
        public bool IsSelected => _selected.gameObject.activeSelf;
        public bool ShowsHealth => _health.activeSelf;
        public bool ShowsSleepEffect => _zzz.enabled;
        public MapElement Element { get; private set; }

        public void ShowOwned(WorldSession session, MonsterDefinition monster, bool selected)
        {
            bool first = _shownMonster != monster || _mode != 0;
            int level = session.Progress.GetMonsterLevel(monster.Id);
            int hp = session.Progress.GetMonsterHp(monster), max = session.Progress.GetMonsterStats(monster).MaxHp;
            bool battle = session.IsMonsterInBattle(monster.Id);
            Present(monster, level, false, selected);
            _health.SetActive(true); _hp.text = "HP " + hp + " / " + max;
            _fillTarget = max > 0 ? Mathf.Clamp01((float)hp / max) : 0;
            if (first) _hpFill.fillAmount = _fillTarget;
            _mode = 0;
            IsSleeping = hp < max && !battle;
            _status.text = battle ? "In battle" : IsSleeping ? "Sleeping" : "Ready";
            _status.color = IsSleeping ? new Color(1f, .85f, .45f) : new Color(.55f, .96f, .78f);
            double seconds = Math.Ceiling(session.RecoverySecondsRemaining(monster));
            _eta.text = battle ? "Recovery paused" : IsSleeping ? (hp == 0 ? "Fainted · " : "") +
                (seconds >= 1 ? TimeSpan.FromSeconds(seconds).ToString(@"m\:ss") + " until full" : "Waking up…") : "";
            _eta.gameObject.SetActive(!string.IsNullOrEmpty(_eta.text));
            _zzz.enabled = IsSleeping; _shimmer.enabled = IsSleeping && hp > 0;
            _shimmer.rectTransform.anchorMax = new Vector2(_fillTarget, 1);
        }

        public void ShowStarter(MonsterDefinition monster, bool selected)
        {
            Present(monster, 1, false, selected);
            _health.SetActive(true); _hp.text = "HP " + monster.MaxHp + " / " + monster.MaxHp; _fillTarget = 1;
            _hpFill.fillAmount = 1; _mode = 1;
            _status.text = selected ? "Selected" : "Choose companion";
            _status.color = selected ? new Color(1f, .86f, .53f) : new Color(.8f, .87f, .93f);
        }

        public void ShowCodex(MonsterCodexEntry entry)
        {
            Present(entry.Monster, entry.Owned ? entry.CompanionLevel : 1, !entry.Discovered, false);
            _name.text = entry.Discovered ? entry.DisplayName : "???";
            _level.gameObject.SetActive(entry.Owned);
            if(_levelPlate!=null)_levelPlate.enabled=entry.Owned;
            _health.SetActive(false);
            _mode = 2;
            _status.text = entry.Owned ? "Owned" : entry.Discovered ? "Discovered" : "Undiscovered";
            _status.color = entry.Owned ? new Color(.55f, .96f, .78f) : new Color(.8f, .85f, .91f);
        }

        private void Present(MonsterDefinition monster, int level, bool silhouette, bool selected)
        {
            IsSleeping = false; _zzz.enabled = false; _shimmer.enabled = false;
            _shownMonster = monster;
            _eta.text = ""; _eta.gameObject.SetActive(false); _hp.text = "";
            _selected.gameObject.SetActive(selected); _silhouette = silhouette;
            Element = monster.Element;
            int index = (int)Element;
            Color color = index >= 0 && index < _elementColors.Length ? _elementColors[index] : Color.gray;
            _aura.color = silhouette ? Color.Lerp(color, new Color(.11f, .13f, .23f), .7f) : Color.Lerp(color, Color.white, .12f);
            Sprite icon = index >= 0 && index < _elementIcons.Length ? _elementIcons[index] : null;
            _emblem.sprite = _rune.sprite = icon; _emblem.enabled = _rune.enabled = icon != null;
            _rune.color = new Color(1, 1, 1, silhouette ? .06f : .12f);
            _element.text = Elements.DisplayName(Element);
            _level.text = "Lv. " + level; _level.gameObject.SetActive(true);
            if(_levelPlate!=null)_levelPlate.enabled=true;
            _name.text = monster.DisplayName;
            Sprite sprite = monster.GetFrontForLevel(level);
            string key = monster.Id + ":" + monster.GetEvolutionStage(level);
            bool formChanged = key != _artKey; _artKey = key;
            if (formChanged || _portrait.sprite != sprite || _lastSize != ((RectTransform)transform).rect.size || _lastSprite == null)
            { _portrait.sprite = sprite; FitPortrait(); }
            _portrait.color = silhouette ? Color.black : Color.white;
            _portrait.rectTransform.localRotation = Quaternion.identity;
            _portrait.rectTransform.localScale = Vector3.one;
        }

        public void FitPortrait()
        {
            if (_portrait == null) return;
            var size = ((RectTransform)transform).rect.size;
            Rect bounds = new Rect(0, 0, 1, 1);
            for (int i = 0; i < Mathf.Min(_formKeys.Length, _visibleRects.Length); i++)
                if (_formKeys[i] == _artKey) { bounds = _visibleRects[i]; break; }
            var maximum=new Vector2(size.x*.68f,size.y*.51f);
            float artHeight=maximum.y;
            if(_portrait.sprite!=null)
            {
                Vector2 pixels=_portrait.sprite.rect.size;
                float fitScale=Mathf.Min(maximum.x/(pixels.x*bounds.width),maximum.y/(pixels.y*bounds.height));
                artHeight=pixels.y*bounds.height*fitScale;
            }
            MonsterSilhouetteLayout.Fit(_portrait, _portrait.sprite, bounds, new Vector2(size.x * .5f, size.y * .60f-artHeight*.5f),maximum);
            _portrait.color = _silhouette ? Color.black : Color.white;
            _lastSprite = _portrait.sprite; _lastSize = size;
            float scale = Mathf.Max(.1f, size.x / 540f);
            Size(_name, 43, scale); Size(_element, 24, scale); Size(_level, 27, scale);
            Size(_hp, 27, scale); Size(_status, 28, scale); Size(_eta, 22, scale); Size(_zzz, 40, scale);
        }
        private static void Size(Text label, int size, float scale)
        { label.fontSize = Mathf.Max(12, Mathf.RoundToInt(size * scale)); label.resizeTextMaxSize = label.fontSize; label.resizeTextMinSize = Mathf.Max(10, Mathf.RoundToInt(label.fontSize * .75f)); }
        private void OnEnable() { if (_zzz != null) _zzzOrigin = _zzz.rectTransform.anchoredPosition; FitPortrait(); }
        private void OnRectTransformDimensionsChange() => FitPortrait();
        private void LateUpdate()
        {
            if (_portrait == null) return;
            bool reduced = AevarethUiPreferences.ReducedMotion;
            float time = Time.unscaledTime;
            float breath = reduced || _silhouette ? 0 : Mathf.Sin(time * (IsSleeping ? 1.8f : 1.4f)) * (IsSleeping ? .025f : .008f);
            _portrait.rectTransform.localScale = new Vector3(1 - breath * .35f, (IsSleeping ? .90f : 1) + breath, 1);
            _portrait.rectTransform.localRotation = Quaternion.Euler(0, 0, IsSleeping ? -9 : 0);
            _hpFill.fillAmount = reduced ? _fillTarget : Mathf.Lerp(_hpFill.fillAmount, _fillTarget, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 7));
            if (!IsSleeping) return;
            float drift = reduced ? .3f : Mathf.Repeat(time * .23f, 1);
            _zzz.rectTransform.anchoredPosition = _zzzOrigin + new Vector2(drift * 10, drift * 35);
            Color z = _zzz.color; z.a = reduced ? .7f : Mathf.Sin(drift * Mathf.PI) * .9f; _zzz.color = z;
            Color glow = _shimmer.color; glow.a = reduced ? .15f : .12f + (Mathf.Sin(time * 2.5f) + 1) * .07f; _shimmer.color = glow;
        }
        public void OnSelect(BaseEventData data) { if (_focus != null) _focus.enabled = true; }
        public void OnDeselect(BaseEventData data) { if (_focus != null) _focus.enabled = false; }
        private void OnDisable() { if (_focus != null) _focus.enabled = false; }
    }
}
