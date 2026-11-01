using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [Header("Battle result modal")]
        [SerializeField] private GameObject _resultCard, _resultProgressionBackdrop;
        [SerializeField] private Image _resultTitleArtwork;
        [SerializeField] private Sprite _victoryTitleSprite, _defeatTitleSprite;
        [SerializeField] private Text _resultFallbackTitle;
        [SerializeField] private RectTransform _resultArtViewport;
        [SerializeField] private Image _resultMonsterArt;
        [SerializeField] private CommerceUiTheme _resultArtTheme;
        [SerializeField, Range(.1f, 1f)] private float _resultMonsterFit = .9f;
        [SerializeField] private Text _resultMonsterName, _resultPoints;
        [SerializeField] private Text[] _resultStatValues = Array.Empty<Text>();
        [SerializeField] private Button[] _resultStatButtons = Array.Empty<Button>();

        private void BindResultStats(bool bind)
        {
            UnityAction[] actions = { AllocateOffence, AllocateDefence, AllocateHp, AllocateCritical };
            for (int i = 0; i < actions.Length && i < _resultStatButtons.Length; i++)
            {
                var button = _resultStatButtons[i];
                if (button == null) continue;
                button.onClick.RemoveListener(actions[i]);
                if (bind) button.onClick.AddListener(actions[i]);
            }
        }

        private void AllocateOffence() => AllocateResultStat(MonsterStat.Offence);
        private void AllocateDefence() => AllocateResultStat(MonsterStat.Defence);
        private void AllocateHp() => AllocateResultStat(MonsterStat.Hp);
        private void AllocateCritical() => AllocateResultStat(MonsterStat.Critical);

        private void AllocateResultStat(MonsterStat stat)
        {
            if (!_resolved || _saveFailed || _loading || _world == null || _playerMonster == null ||
                _battle == null || !_battle.IsOver || AppRoot.Instance == null) return;
            if (!_world.TryAllocateStat(_playerMonster.Id, stat, AppRoot.Instance.Profile.StarterId, _monsters))
            {
                SetResultNotice(_world.LastError);
                return;
            }
            SetResultNotice(string.Empty);
            RefreshResultStats();
        }

        private void RefreshResultModal()
        {
            if (_resultCard == null) return;
            _resultCard.SetActive(true);
            bool victory = _battle != null && _battle.Victory;
            bool defeat = _battle != null && !_battle.Victory && _battle.PlayerHp <= 0;
            if (_resultTitleArtwork != null)
            {
                _resultTitleArtwork.sprite = victory ? _victoryTitleSprite : defeat ? _defeatTitleSprite : null;
                _resultTitleArtwork.enabled = _resultTitleArtwork.sprite != null;
            }
            if (_resultFallbackTitle != null)
            {
                _resultFallbackTitle.gameObject.SetActive(!victory && !defeat);
                _resultFallbackTitle.text = _battle == null ? "THE ROAD AWAITS" : "A SAFE RETREAT";
            }
            if (_playerMonster != null && _world != null)
            {
                int level = _world.Progress.GetMonsterLevel(_playerMonster.Id);
                SetText(_resultMonsterName, _playerMonster.DisplayName + "  LV. " + level);
                if (_resultMonsterArt != null)
                {
                    _resultMonsterArt.sprite = defeat ? _playerMonster.GetBackForLevel(level) : _playerMonster.GetFrontForLevel(level);
                    _resultMonsterArt.enabled = _resultMonsterArt.sprite != null;
                    FitResultMonsterArt();
                }
                RefreshResultStats();
            }
            else
            {
                SetText(_resultMonsterName, string.Empty);
                SetText(_resultPoints, "0");
                if (_resultMonsterArt != null) _resultMonsterArt.enabled = false;
                foreach (var button in _resultStatButtons) if (button != null) button.interactable = false;
            }
            SetResultNotice(_saveFailed ? "Progress could not be saved. Use the button below to retry." :
                _battle != null && _battle.Captured ? _encounter.Enemy.DisplayName + " joined your collection." :
                _battle == null ? _resultDescription != null ? _resultDescription.text : string.Empty : string.Empty);
        }

        private void SetResultNotice(string message)
        {
            if (_resultDescription == null) return;
            _resultDescription.text = message;
            _resultDescription.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private void RefreshResultStats()
        {
            if (_world == null || _playerMonster == null) return;
            MonsterStats stats = _world.Progress.GetMonsterStats(_playerMonster);
            int points = _world.Progress.GetFreeStatPoints(_playerMonster);
            string[] values = { stats.Offence.ToString(), stats.Defence.ToString(), stats.MaxHp.ToString(),
                (stats.CriticalChance * 100f).ToString("0.#") + "%" };
            SetText(_resultPoints, points.ToString());
            for (int i = 0; i < values.Length; i++)
            {
                if (i < _resultStatValues.Length) SetText(_resultStatValues[i], values[i]);
                if (i < _resultStatButtons.Length && _resultStatButtons[i] != null)
                    _resultStatButtons[i].interactable = _resolved && !_saveFailed && !_loading && points > 0 &&
                        (i != (int)MonsterStat.Critical || stats.CriticalChance < .5f);
            }
        }

        private void FitResultMonsterArt()
        {
            if (_resultMonsterArt == null || _resultMonsterArt.sprite == null || _resultArtViewport == null) return;
            Sprite sprite = _resultMonsterArt.sprite;
            Rect visible = _resultArtTheme != null ? _resultArtTheme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1);
            if (visible.width <= 0f || visible.height <= 0f) visible = new Rect(0, 0, 1, 1);
            Vector2 area = _resultArtViewport.rect.size;
            if (area.x <= 0f || area.y <= 0f) return;
            Vector2 pixels = sprite.rect.size;
            float scale = Mathf.Min(area.x * _resultMonsterFit / (pixels.x * visible.width),
                area.y * _resultMonsterFit / (pixels.y * visible.height));
            RectTransform rect = _resultMonsterArt.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(visible.center.x, visible.yMin);
            rect.anchoredPosition = new Vector2(area.x * .5f, area.y * .04f);
            rect.sizeDelta = pixels * scale;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_resultPanel != null && _resultPanel.activeInHierarchy) FitResultMonsterArt();
        }

#if UNITY_EDITOR
        public void PreviewResultModal(MonsterDefinition monster, int level, bool victory)
        {
            if (Application.isPlaying || monster == null || _resultPanel == null) return;
            _resultPanel.SetActive(true);
            if (_resultCard != null) _resultCard.SetActive(true);
            if (_resultProgressionBackdrop != null) _resultProgressionBackdrop.SetActive(false);
            if (_progressionController != null) _progressionController.Hide();
            if (_resultTitleArtwork != null) { _resultTitleArtwork.sprite = victory ? _victoryTitleSprite : _defeatTitleSprite; _resultTitleArtwork.enabled = true; }
            if (_resultFallbackTitle != null) _resultFallbackTitle.gameObject.SetActive(false);
            SetText(_resultMonsterName, monster.DisplayName + "  LV. " + level);
            if (_resultMonsterArt != null) { _resultMonsterArt.sprite = victory ? monster.GetFrontForLevel(level) : monster.GetBackForLevel(level); _resultMonsterArt.enabled = true; }
            var stats = MonsterStats.For(monster, level);
            string[] values = { stats.Offence.ToString(), stats.Defence.ToString(), stats.MaxHp.ToString(), (stats.CriticalChance * 100f).ToString("0.#") + "%" };
            for (int i = 0; i < values.Length && i < _resultStatValues.Length; i++) SetText(_resultStatValues[i], values[i]);
            int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront?.Length ?? 0));
            SetText(_resultPoints, points.ToString());
            for (int i = 0; i < _resultStatButtons.Length; i++) if (_resultStatButtons[i] != null) _resultStatButtons[i].interactable = points > 0;
            if (_returnButton != null) { _returnButton.interactable = true; SetText(_returnButton.GetComponentInChildren<Text>(true), victory ? "CONTINUE" : "BACK TO HOME"); }
            SetResultNotice(string.Empty);
            Canvas.ForceUpdateCanvases();
            FitResultMonsterArt();
        }
#endif
    }
}
