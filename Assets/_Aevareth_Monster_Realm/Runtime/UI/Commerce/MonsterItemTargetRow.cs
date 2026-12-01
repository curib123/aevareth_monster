using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// One companion in the Inventory's item-use list. The saved template owns every socket; this only binds the companion's
    /// current form (artwork, name, level, stage) and what the item would do to it, and marks the chosen row.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MonsterItemTargetRow : MonoBehaviour
    {
        [SerializeField] private Image _portrait, _element, _selection, _fill, _gain;
        [SerializeField] private Text _name, _level, _stage, _preview;
        [SerializeField, Tooltip("The experience track; hidden for items that grant none.")] private GameObject _track;
        [SerializeField] private CanvasGroup _group;
        [SerializeField, Range(0f, 1f), Tooltip("Dims a companion the item cannot be used on.")] private float _unavailableAlpha = .5f;
        private MonsterArtworkSlot _slot;

        public MonsterDefinition Monster { get; private set; }

        /// <param name="progress">Share of the current level already earned, or negative to hide the experience track.</param>
        /// <param name="gain">Share of the level the item adds; the track fills completely when it levels the companion.</param>
        public void Show(MonsterDefinition monster, int level, int stage, Sprite element, string preview, bool usable, float progress, float gain)
        {
            Monster = monster;
            _portrait.sprite = monster.GetFrontForStage(stage);
            _portrait.enabled = _portrait.sprite != null;
            Refit();
            _element.sprite = element;
            _element.gameObject.SetActive(element != null);
            _name.text = monster.GetFormName(stage);
            _level.text = "Lv. " + level;
            _stage.text = "Stage " + stage;
            _preview.text = preview;
            _track.SetActive(progress >= 0f);
            if (progress >= 0f)
            {
                Span(_fill, 0f, progress);
                Span(_gain, progress, Mathf.Min(1f, progress + gain));
            }
            _group.alpha = usable ? 1f : _unavailableAlpha;
            SetSelected(false);
        }

        public void SetSelected(bool selected) => _selection.gameObject.SetActive(selected);

        private static void Span(Image bar, float from, float to)
        {
            var rect = bar.rectTransform;
            rect.anchorMin = new Vector2(from, 0f);
            rect.anchorMax = new Vector2(to, 1f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Fits the portrait to its socket. Call once the row has its final size, and again when the sheet is resized.</summary>
        public void Refit()
        {
            if (Monster == null || _portrait.sprite == null) return;
            // Like the Codex loadout, every companion fills its socket so the list reads at a glance; the stage is in the form shown and its caption.
            MonsterSilhouetteLayout.FitInRect(_portrait, _portrait.sprite, new Rect(0, 0, 1, 1),
                _slot.Resolve(_portrait.rectTransform), MonsterSizeContext.Card, maximumStage: 1);
        }

#if UNITY_EDITOR
        /// <summary>Adds the companion row's sockets to a Target Template. A template that already has them is left alone.</summary>
        public static MonsterItemTargetRow Author(Button template, CommerceUiTheme theme)
        {
            var existing = template.GetComponent<MonsterItemTargetRow>();
            if (existing != null) return existing;
            var row = template.transform;
            foreach (var label in row.GetComponentsInChildren<Text>(true))
                if (label.name == "Label") DestroyImmediate(label.gameObject);

            var selection = Bar("Target Selection", row, new Color(CommerceUi.Gold.r, CommerceUi.Gold.g, CommerceUi.Gold.b, .16f));
            selection.transform.SetAsFirstSibling();
            selection.gameObject.SetActive(false);
            var portrait = CommerceUi.Art("Target Artwork", row, null, .02f, .06f, .235f, .94f);
            var element = CommerceUi.Art("Target Monster Element", row, null, .025f, .06f, .0865f, .367f);
            var name = CommerceUi.Text("Target Name", row, string.Empty, theme, .26f, .58f, .79f, .96f, 38, true);
            var level = CommerceUi.Text("Target Level", row, string.Empty, theme, .79f, .58f, .975f, .96f, 34, true);
            var preview = CommerceUi.Text("Target Preview", row, string.Empty, theme, .26f, .26f, .79f, .58f, 30);
            var stage = CommerceUi.Text("Target Stage", row, string.Empty, theme, .79f, .26f, .975f, .58f, 28);
            name.alignment = preview.alignment = TextAnchor.MiddleLeft;
            level.alignment = stage.alignment = TextAnchor.MiddleRight;
            var track = Bar("Target Progress", row, CommerceUi.Track);
            CommerceUi.Region(track.rectTransform, .26f, .09f, .975f, .21f);
            var fill = Bar("Fill", track.transform, CommerceUi.Progress);
            var gain = Bar("Gain", track.transform, CommerceUi.Gold);

            var view = template.gameObject.AddComponent<MonsterItemTargetRow>();
            view._portrait = portrait; view._element = element; view._selection = selection; view._fill = fill; view._gain = gain;
            view._name = name; view._level = level; view._stage = stage; view._preview = preview;
            view._track = track.gameObject; view._group = template.GetComponent<CanvasGroup>();
            return view;
        }

        private static Image Bar(string name, Transform parent, Color color)
        {
            var bar = CommerceUi.Rect(name, parent).gameObject.AddComponent<Image>();
            bar.color = color;
            bar.raycastTarget = false;
            return bar;
        }
#endif
    }
}
