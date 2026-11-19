using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Dialogue adapter; WorldSession remains the only activity/reward authority.</summary>
    public sealed class AdventureActivityView : MonoBehaviour
    {
        [SerializeField] private StoryDialogueView _dialogue;
        private WorldSession _session;
        private RealmAdventureCatalog _catalog;
        private AdventureActivity _activity;
        private string _starter, _transaction;
        private MonsterDefinition[] _monsters;
        private Action _changed, _closed;
        private bool _open;
        private int _lastActionFrame = -1;
        public bool IsOpen => _open && _dialogue != null && _dialogue.IsOpen;
        public string ActivityId => _activity?.Id;

        public void Open(WorldSession session, RealmAdventureCatalog catalog, AdventureActivity activity, string starter,
            MonsterDefinition[] monsters, Action changed, Action closed, Action rest)
        {
            if (IsOpen) return;
            _session = session; _catalog = catalog; _activity = activity; _starter = starter; _monsters = monsters;
            _changed = changed; _closed = closed; _transaction = Guid.NewGuid().ToString("N"); _lastActionFrame = -1; _open = true;
            string greeting = LocalAdventure.ReturningGreeting(activity, session.Progress);
            Present(greeting == null ? "activity/" + activity.Id + "/prompt" : null,
                greeting == null ? activity.Prompt : greeting + "\n" + activity.Prompt, FinishPrompt);
            if (_catalog.FindQuest(activity.QuestId)?.OfferActivityId == activity.Id)
                _dialogue.ShowSkipAction("Accept job", () => ResolveChoice(0));
        }

        private void Present(string key, string text, Func<bool> completed)
        {
            string player = AppRoot.Instance != null ? AppRoot.Instance.Profile.CharacterName : "Traveler";
            _dialogue.Open(_dialogue.Resolve(key, _activity.Speaker, null, text), completed, player, cancelled: Close);
        }

        private bool FinishPrompt()
        {
            if (_catalog.FindQuest(_activity.QuestId)?.OfferActivityId == _activity.Id) { Close(); return true; }
            if (_activity.Kind != AdventureKind.Camp && _session.IsAdventureComplete(_activity.Id)) { Close(); return true; }
            string reason = _session.AdventureActivityError(_activity);
            if (!string.IsNullOrEmpty(reason)) { Present(null, reason, () => { Close(); return true; }); return true; }
            if (_activity.Kind == AdventureKind.Puzzle && _activity.Id.StartsWith(_activity.MapId + "-inquiry-", StringComparison.Ordinal))
            {
                _dialogue.ShowInvestigationActions(_activity.Choices[0].Caption, _activity.Choices[1].Caption, Choose);
                return false;
            }
            for (int i = 0; i < (_activity.Choices?.Length ?? 0); i++)
            {
                var choice = _activity.Choices[i];
                if (choice != null && choice.Correct && PostgameRules.HasFlags(_session.Progress, choice.RequiredFlags))
                    return ResolveChoice(i);
            }
            Present(null, "No eligible response is available yet. Your progress is preserved.", () => { Close(); return true; }); return true;
        }

        public void Choose(int index) { if (IsOpen) ResolveChoice(index); }

        private bool ResolveChoice(int index)
        {
            if (_lastActionFrame == Time.frameCount || index < 0 || index >= (_activity.Choices?.Length ?? 0)) return false;
            _lastActionFrame = Time.frameCount;
            var choice = _activity.Choices[index];
            int revision = _session.RecoveryRevision;
            if (!_session.TryResolveAdventureActivity(_catalog, _activity.Id, choice.Id, _starter, _monsters, _transaction))
            {
                _dialogue.ShowError(_session.LastError); AevarethUiRuntime.PlayCue("ui_error");
                _transaction = Guid.NewGuid().ToString("N"); return false;
            }
            if (_session.RecoveryRevision != revision)
                AevarethUiRuntime.PlayCue(_activity.Kind == AdventureKind.Puzzle ? "sfx_world_puzzle_success" :
                    _activity.Kind == AdventureKind.Camp ? "sfx_rest_camp" : _activity.Kind == AdventureKind.Discovery ? "sfx_codex_discovery" :
                    _activity.Kind == AdventureKind.Supply ? "sfx_world_treasure_open" : _activity.Kind == AdventureKind.Quest ? "sfx_quest_claim" :
                    _activity.Kind == AdventureKind.Epilogue ? "sfx_epilogue_resolution" : "sfx_story_choice_commit");
            _changed?.Invoke();
            string response = _session.LastAdventureResponse(_activity.Id);
            if (string.IsNullOrEmpty(response)) { Close(); return true; }
            Present("activity/" + _activity.Id + "/response/" + choice.Id, response, () => { Close(); return true; });
            return true;
        }

        public void Close()
        {
            if (!_open) return;
            _open = false; _dialogue?.Close(); var closed = _closed; _closed = null; closed?.Invoke();
        }
        private void Update() { if (_open && (_dialogue == null || !_dialogue.IsOpen)) Close(); }
        private void OnDisable() => Close();
    }
}
