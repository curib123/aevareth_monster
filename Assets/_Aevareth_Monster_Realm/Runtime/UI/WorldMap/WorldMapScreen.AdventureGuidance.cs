using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class WorldMapScreen
    {
        private const string AtlasGuide = "first-atlas";
        private const string DivineGuide = "first-divine";
        private const string EndlessWelcome = "endless-welcome";
        private const string EndlessAtlas = "endless-atlas";
        private const string EndlessWild = "endless-wild";
        private const string EndlessTrainer = "endless-trainer";
        private const string EndlessChampion = "endless-champion";
        private const string VerdantBoss = "verdant-first-boss";
        private readonly HashSet<string> _acknowledgedGuidance = new HashSet<string>(StringComparer.Ordinal);

        private bool WantsAdventureGuide(string id) => !_acknowledgedGuidance.Contains(id) &&
            !_session.HasAdventurePresentation(id);

        private void AcknowledgeAdventureGuide(string id)
        {
            if (!_acknowledgedGuidance.Add(id)) return;
            if (!_session.TryAcknowledgeAdventurePresentation(id))
                ShowFeedback("This guide could not be marked as seen. " + _session.LastError);
        }

        private void TryPresentAdventureGuide()
        {
            if (_storyDialogue == null || _session == null || _currentMap == null || IsModalOpen || IsTravelling ||
                _isLoading || GildedLoadingScreen.IsVisible || _session.Encounter != null || _session.HasPendingBattle ||
                _session.HasPendingProgression) return;

            if (_session.IsPostgameAdventureActive)
            {
                if (!_session.HasEarnedEndlessWelcome) return;
                if (IsPlatformerOpen && _currentMap.IsEndless && WantsAdventureGuide(EndlessWelcome))
                    PresentAdventureGuide(EndlessWelcome);
                else if (IsWorldSelectionOpen && _session.HasAdventurePresentation(EndlessWelcome) &&
                    WantsAdventureGuide(EndlessAtlas))
                    PresentAdventureGuide(EndlessAtlas);
                return;
            }

            // The saved unlock reveal is evidence that the actual boss and required objectives were cleared.
            if (IsWorldSelectionOpen && _maps.Length > 1 && AppRoot.Instance?.SavedProfile.ItemTutorialsOffered == true &&
                _session.HasAcknowledgedWorldUnlock(_maps[1]) && !_session.HasVisitedWorld(_maps[1]) &&
                WantsAdventureGuide(AtlasGuide))
                PresentAdventureGuide(AtlasGuide);
        }

        private void PresentAdventureGuide(string id)
        {
            bool Finish()
            {
                AcknowledgeAdventureGuide(id);
                return true;
            }
            void Dismiss()
            {
                Finish();
                if (_storyDialogue.IsOpen) _storyDialogue.Close();
            }

            _storyDialogue.Open(_storyDialogue.Resolve("godmon/guide/" + id, "Lira", null, string.Empty), Finish,
                cancelled: Dismiss);
            _storyDialogue.ShowSkipAction("Skip guide", Dismiss);
        }

        private string AdventureGuideFor(EncounterContext encounter, bool campaignBoss, bool postgame,
            bool divineCaptureOpportunity)
        {
            if (divineCaptureOpportunity && WantsAdventureGuide(DivineGuide)) return DivineGuide;
            if (campaignBoss && encounter.Map.Id == "verdant-reach" &&
                AppRoot.Instance?.SavedProfile.ItemTutorialsOffered == true &&
                !_session.Progress.HasGameplayEncounterVictory(encounter.Map.Id, encounter.Node.Id) &&
                _session.RequiredGameplayObjectivesMet(encounter.Map, _session.Progress) && WantsAdventureGuide(VerdantBoss))
                return VerdantBoss;
            if (!postgame || !_session.HasEarnedEndlessWelcome) return null;
            var guide = encounter.Node.Trigger switch
            {
                NodeTrigger.Wild => encounter.Enemy.Kind == MonsterKind.Wild ? EndlessWild : null,
                NodeTrigger.Trainer => EndlessTrainer,
                NodeTrigger.Boss when encounter.Map.IsEndless => EndlessChampion,
                _ => null
            };
            return guide != null && WantsAdventureGuide(guide) ? guide : null;
        }

        private void OpenEncounterConversation(EncounterContext encounter, List<DialogueLine> conversation,
            string player, string guide = null)
        {
            void OpenBattlePrompt() => _storyDialogue.Open(conversation.ToArray(), () => FinishEncounterDialogue(encounter),
                player, cancelled: () => CancelEncounterDialogue(encounter));
            if (guide == null) { OpenBattlePrompt(); return; }

            var lines = new List<DialogueLine>(conversation);
            lines.AddRange(_storyDialogue.Resolve("godmon/guide/" + guide, "Lira", null, string.Empty));
            _storyDialogue.Open(lines.ToArray(), () =>
            {
                AcknowledgeAdventureGuide(guide);
                return FinishEncounterDialogue(encounter);
            }, player, cancelled: () => CancelEncounterDialogue(encounter));
            _storyDialogue.ShowSkipAction("Skip guide", () =>
            {
                AcknowledgeAdventureGuide(guide);
                OpenBattlePrompt();
            });
        }
    }
}
