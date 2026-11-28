using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class WorldSelectionView
    {
        private enum AtlasActivity { Overview, Encounters, Challenges, Rewards }

        [SerializeField] private Button _atlasActivityFilter;
        [SerializeField] private CanvasGroup _atlasPreviewFade;
        [SerializeField, Range(0f, .4f)] private float _atlasPreviewFadeSeconds = .16f;
        private AtlasActivity _atlasActivity;
        private Coroutine _atlasPreviewAnimation;

        private void BindAtlasPreview(bool bind)
        {
            if (_atlasActivityFilter != null)
            {
                if (bind) _atlasActivityFilter.onClick.AddListener(UseAtlasSecondaryAction);
                else _atlasActivityFilter.onClick.RemoveListener(UseAtlasSecondaryAction);
            }
            if (bind) return;
            _atlasPreviewAnimation = null;
            if (_atlasPreviewFade != null) _atlasPreviewFade.alpha = 1f;
        }

        private bool CanShowCampaignReturn(MapDefinition map) => map?.IsEndless == true && _session?.IsPostgameAdventureActive == true &&
            _current != null && _current.Id == map.Id;

        private bool StartsEndlessAdventure(MapDefinition map) => map?.IsEndless == true &&
            _session != null && !_session.IsPostgameAdventureActive && _session.IsPostgameAdventureAvailable;

        private void SetAtlasPreviewVisibility(bool visible)
        {
            if (_enterButton != null) _enterButton.gameObject.SetActive(visible);
            if (_atlasActivityFilter != null)
                _atlasActivityFilter.gameObject.SetActive(visible && _session?.IsPostgameAdventureActive == true);
            if (UsesPresentedAtlas && _lastLayoutSize != Vector2.zero) PlacePresentedAtlasActions(_lastLayoutSize);
            UpdateAtlasPreviewInteraction();
        }

        private void UpdateAtlasPreviewInteraction()
        {
            if (_atlasActivityFilter == null) return;
            bool campaignReturn = CanShowCampaignReturn(_inspected);
            _atlasActivityFilter.interactable = _available && (!campaignReturn || _owner?.CanReturnToCampaignFromAtlas() == true);
            var label = _atlasActivityFilter.GetComponentInChildren<Text>(true);
            if (label != null) label.text = campaignReturn ? "Return to Campaign" :
                _atlasActivity == AtlasActivity.Overview ? "Activities" : _atlasActivity.ToString();
        }

        private void UseAtlasSecondaryAction()
        {
            if (!_available || !CanUseAtlasPointer || _inspected == null || _session?.IsPostgameAdventureActive != true) return;
            if (CanShowCampaignReturn(_inspected))
            {
                _owner?.ReturnToCampaignFromAtlas();
                return;
            }
            _atlasActivity = (AtlasActivity)(((int)_atlasActivity + 1) % 4);
            Inspect(_inspected);
        }

        private void RefreshAtlasPreview(MapDefinition map, bool unlocked, bool ready)
        {
            var catalog = RealmAdventureCatalog.Load();
            bool endless = _session?.IsPostgameAdventureActive == true;
            bool current = _current != null && _current.Id == map.Id;
            bool completed = unlocked && !map.IsEndless && _session?.IsWorldCompleted(map) == true;
            string state = !unlocked ? "Locked" : !ready ? "Course unavailable" : current ? "Current" :
                completed && !endless ? "Completed" : "Available";
            int chapter = Array.IndexOf(catalog?.Worlds ?? Array.Empty<MapDefinition>(), map) + 1;
            string element = map.ConvergingElements?.Length > 1
                ? string.Join(" + ", Array.ConvertAll(map.ConvergingElements, Elements.DisplayName))
                : Elements.DisplayName(map.Element);
            string realm = endless ? $"Endless {1L + (_session.Progress.Endless?.Depth ?? 0)}" :
                map.IsEndless ? "Origin" : chapter > 0 ? $"Ch. {chapter} · {element}" : element;
            string levels = AtlasLevelText(map, endless);
            SetAtlasPreviewText(_status, string.IsNullOrEmpty(levels) ? $"{realm} · {state}" : $"{realm} · {levels} · {state}");

            string objective = !unlocked ? LockedReason(map) : !ready ? null : endless
                ? _session.GetEndlessObjective(map)
                : _session?.GetGameplayObjective(map);
            if (string.IsNullOrWhiteSpace(objective) && unlocked && !endless && !completed)
                objective = map.Subtitle;
            SetAtlasPreviewText(_description, objective);

            var families = AtlasFamilies(map.EncounterPool, MonsterKind.Wild);
            for (int i = 0; i < _portraits.Length; i++)
            {
                var monster = i < families.Length ? families[i] : null;
                bool seen = AtlasHasSeen(monster);
                if (_portraits[i] != null)
                {
                    _portraits[i].transform.parent.gameObject.SetActive(monster?.Front != null);
                    _portraits[i].sprite = monster?.Front;
                    _portraits[i].enabled = monster?.Front != null;
                    _portraits[i].color = seen ? Color.white : Color.black;
                }
                if (i < _names.Length)
                    SetAtlasPreviewText(_names[i], seen ? monster.DisplayName : null);
            }

            string details = endless && !CanShowCampaignReturn(map) && _atlasActivity != AtlasActivity.Overview && unlocked && ready
                ? AtlasActivityText(map)
                : AtlasDiscoveryText(map, endless, families);
            SetAtlasPreviewText(_discovery, details);
            SetAtlasPreviewVisibility(_chromeGuide == null || _chromeGuide.gameObject.activeSelf);
        }

        private string AtlasLevelText(MapDefinition map, bool endless)
        {
            if (endless)
            {
                var band = GameBalance.Current.PostgameLevelsForTier((int)Math.Min(int.MaxValue, 1L + (_session.Progress.Endless?.Depth ?? 0)));
                return AtlasLevelRange(band.MinimumLevel, band.MaximumLevel);
            }

            var levels = (map.Nodes ?? Array.Empty<MapNodeDefinition>())
                .Where(node => node != null && !node.IsRetired && !node.EndlessGameplay &&
                    (node.StandaloneGameplay || node.StandaloneWildEncounter || node.Id == map.GuardianChallengeNodeId) &&
                    (node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss))
                .SelectMany(node => node.TrainerTeam?.Length > 0
                    ? node.TrainerTeam.Where(member => member != null).Select(member => member.Level)
                    : new[] { node.Level }).Where(level => level > 0).ToArray();
            return levels.Length == 0 ? string.Empty : AtlasLevelRange(levels.Min(), levels.Max());
        }

        private static string AtlasLevelRange(int low, int high) => low == high ? $"Lv. {low}" : $"Lv. {low}–{high}";

        private static MonsterDefinition[] AtlasFamilies(IEnumerable<MonsterDefinition> roster, MonsterKind kind) =>
            (roster ?? Array.Empty<MonsterDefinition>()).Where(monster => monster != null && !monster.IsRetired && monster.Kind == kind)
                .GroupBy(monster => monster.Id, StringComparer.Ordinal).Select(group => group.First()).ToArray();

        private bool AtlasHasSeen(MonsterDefinition monster) =>
            monster != null && (_revealMonsters || _session?.Progress.HasSeenMonster(monster.Id) == true);

        private string AtlasDiscoveryText(MapDefinition map, bool endless, MonsterDefinition[] families)
        {
            var divineSites = (map.Nodes ?? Array.Empty<MapNodeDefinition>()).Where(node => node != null &&
                !node.IsRetired && node.Trigger == NodeTrigger.Wild && node.RequiresCapture && (endless || map.IsEndless || !node.EndlessGameplay));
            var divineRoster = endless && !map.IsEndless ? map.PostgameDivineRoster :
                divineSites.SelectMany(node => (node.WildPool ?? Array.Empty<MonsterDefinition>()).Append(node.FixedMonster));
            var divine = AtlasFamilies(divineRoster, MonsterKind.Divine);

            string wild = families.Length == 0 ? null : $"Families {families.Count(AtlasHasSeen)}/{families.Length}";
            string rare = divine.Length == 0 ? null : $"Divine {divine.Count(AtlasHasSeen)}/{divine.Length}";
            return wild == null ? rare : rare == null ? wild : $"{wild} · {rare}";
        }

        private string AtlasActivityText(MapDefinition map)
        {
            var active = (map.Nodes ?? Array.Empty<MapNodeDefinition>()).Where(node =>
                node != null && _session.IsEndlessGameplayLocation(map, node) && _session.HasNodeEvent(map, node)).ToArray();
            if (_atlasActivity == AtlasActivity.Encounters)
            {
                int wild = active.Count(node => node.Trigger == NodeTrigger.Wild && !node.RequiresCapture);
                int divine = active.Count(node => node.Trigger == NodeTrigger.Wild && node.RequiresCapture);
                return divine > 0 ? $"Wild sites {wild} · Divine sites {divine}" : $"Wild sites {wild}";
            }
            if (_atlasActivity == AtlasActivity.Rewards)
            {
                int chests = active.Count(node => node.Trigger == NodeTrigger.Treasure);
                string treasure = chests == 0 ? "No unopened treasure" : chests == 1 ? "1 unopened chest" : $"{chests} unopened chests";
                var (coins, crystals) = _session.GetRegionalPostgameObjectiveRewards(map);
                if (coins > 0) treasure += $" · {coins} coins";
                if (crystals > 0) treasure += $" · {crystals} crystal" + (crystals == 1 ? "" : "s");
                return treasure;
            }

            int trainers = active.Count(node => node.Trigger == NodeTrigger.Trainer);
            bool boss = active.Any(node => node.Trigger == NodeTrigger.Boss);
            return boss ? $"Trainers {trainers} · Boss ready" : $"Trainers {trainers}";
        }

        private static void SetAtlasPreviewText(Text label, string text)
        {
            if (label == null) return;
            label.text = text ?? string.Empty;
            label.gameObject.SetActive(!string.IsNullOrWhiteSpace(text));
        }

        private void AnimateAtlasPreview()
        {
            if (_atlasPreviewFade == null || !Application.isPlaying || !isActiveAndEnabled ||
                AevarethUiPreferences.ReducedMotion || _atlasPreviewFadeSeconds <= 0f) return;
            if (_atlasPreviewAnimation != null) StopCoroutine(_atlasPreviewAnimation);
            _atlasPreviewAnimation = StartCoroutine(ShowAtlasPreview());
        }

        private IEnumerator ShowAtlasPreview()
        {
            float until = Time.unscaledTime + _atlasPreviewFadeSeconds;
            while (Time.unscaledTime < until)
            {
                float progress = 1f - (until - Time.unscaledTime) / _atlasPreviewFadeSeconds;
                _atlasPreviewFade.alpha = Mathf.SmoothStep(.84f, 1f, progress);
                yield return null;
            }
            _atlasPreviewFade.alpha = 1f;
            _atlasPreviewAnimation = null;
        }
    }
}
