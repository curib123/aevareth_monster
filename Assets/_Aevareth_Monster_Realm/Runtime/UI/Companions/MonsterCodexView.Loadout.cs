using System;
using System.Collections;
using System.Linq;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        // Marker and Lead share the crown: it is the lead's mark and, when dimmed, the tap target that makes another companion lead.
        [Serializable] private sealed class PartySlot
        {
            public Button Inspect, Lead, Unequip, Candidate;
            public CelestialPanelGraphic Plate, CandidatePlate;
            public Image Art, Element, Marker, Recovery, CandidateArt;
            public RectTransform ArtBounds, Health;
            public Text Name, Level, CandidateName;
            public GameObject Empty;
            [NonSerialized] public MonsterCodexEntry Entry;
        }

        [Header("Battle party and reserves")]
        [SerializeField] private RectTransform _partyOverview;
        [SerializeField] private Text _partyCapacity;
        [SerializeField] private PartySlot[] _partySlots = Array.Empty<PartySlot>();
        [SerializeField, Min(120f)] private float _partyOverviewHeight = 380f;
        [Tooltip("Badges for companions that are resting. Recovery is independent of party membership.")]
        [SerializeField] private Sprite _sleepIcon, _recoveringIcon;
        [SerializeField] private Color _leadMarkerColor = Color.white, _idleMarkerColor = new Color(.62f, .58f, .5f, .5f);
        [SerializeField] private Color _restingArtColor = new Color(.78f, .8f, .86f, 1f);
        [SerializeField] private GameObject _exchangeRoot;
        [SerializeField] private Button _exchangeCancel, _exchangeConfirm;
        [SerializeField] private Image _incomingArt, _outgoingArt;
        [SerializeField] private Text _incomingName, _outgoingName, _exchangeNotice;
        [SerializeField] private Image[] _partyTravellers = Array.Empty<Image>();
        [SerializeField, Min(0f)] private float _partyTravelSeconds = .28f;
        [SerializeField] private string _partyChangeCue = "sfx_monster_card_select";
        private MonsterCodexEntry _incoming, _outgoing;
        private Button _exchangeOrigin;
        private Coroutine _partyTravel;
        private readonly Image[] _travelTargets = new Image[2];
        private int _partyActionFrame = -1;
        private bool PartyExchangeOpen => _exchangeRoot != null && _exchangeRoot.activeInHierarchy;
        internal bool IsChoosingPartyReplacement => PartyExchangeOpen;

        private void BindPartyOverview()
        {
            foreach (var slot in _partySlots)
            {
                Listen(slot.Inspect, () => InspectPartySlot(slot));
                Listen(slot.Lead, () => MakePartyLead(slot));
                Listen(slot.Unequip, () => UnequipPartySlot(slot));
                Listen(slot.Candidate, () => SelectPartyExchange(slot));
            }
            Listen(_exchangeCancel, CancelPartyExchange);
            Listen(_exchangeConfirm, ConfirmPartyExchange);
        }

        private float LayoutOwnedParty(float width, float top, float inner)
        {
            if (_partyOverview == null) return top;
            _partyOverview.gameObject.SetActive(_ownedLibrary);
            if (!_ownedLibrary) return top;
            float height = Mathf.Min(_partyOverviewHeight, _frame.rect.height * .29f);
            PortraitResponsiveLayout.Place(_partyOverview, width * .5f, top - height * .5f, inner, height);
            foreach (var slot in _partySlots) FitPartyArt(slot.Art, slot.ArtBounds);
            return top - height - 8f;
        }

        // Every party and exchange portrait fills its socket the way Codex cards do, whatever its evolution stage.
        private static void FitPartyArt(Image art, RectTransform bounds)
        {
            if (art.sprite != null)
                MonsterSilhouetteLayout.FitInRect(art, art.sprite, new Rect(0, 0, 1, 1), bounds.rect, MonsterSizeContext.Card, maximumStage: 1);
        }

        private void RefreshPartyOverview()
        {
            if (!_ownedLibrary || _monsterSession == null || _partyOverview == null) return;
            var members = _monsterSession.GetEquippedMonsters(_monsterStarter, _catalog);
            var active = _monsterSession.GetActiveMonster(_monsterStarter, _catalog);
            _partyCapacity.text = members.Count + " / " + WorldSession.PartyCapacity;
            for (int i = 0; i < _partySlots.Length; i++)
            {
                var slot = _partySlots[i];
                var monster = i < members.Count ? members[i] : null;
                slot.Entry = monster == null ? null : _index.Entries.FirstOrDefault(entry => entry.Id == monster.Id);
                bool occupied = slot.Entry != null;
                slot.Empty.SetActive(!occupied);
                slot.Plate.Neutral = !occupied;
                slot.Art.enabled = slot.Element.enabled = occupied;
                slot.Health.parent.gameObject.SetActive(occupied);
                slot.Lead.gameObject.SetActive(occupied);
                slot.Unequip.gameObject.SetActive(occupied);
                slot.Unequip.interactable = members.Count > 1;
                slot.Recovery.gameObject.SetActive(false);
                slot.Art.sprite = occupied ? monster.GetFrontForStage(slot.Entry.CompanionStage) : null;
                slot.Name.text = occupied ? slot.Entry.DisplayName : string.Empty;
                slot.Level.text = occupied ? "Lv. " + slot.Entry.CompanionLevel : string.Empty;
                if (!occupied) continue;
                bool lead = monster == active, resting = _monsterSession.IsMonsterSleeping(monster);
                slot.Plate.Element = monster.Element;
                slot.Marker.color = lead ? _leadMarkerColor : _idleMarkerColor;
                slot.Lead.interactable = !lead && !resting && !_monsterSession.IsMonsterInBattle(monster.Id);
                slot.Recovery.sprite = resting && _monsterSession.IsMonsterRecoveringFromFaint(monster) ? _recoveringIcon : _sleepIcon;
                slot.Recovery.gameObject.SetActive(resting && slot.Recovery.sprite != null);
                slot.Art.color = resting ? _restingArtColor : Color.white;
                int element = (int)monster.Element;
                slot.Element.sprite = element >= 0 && element < _monsterElementIcons.Length ? _monsterElementIcons[element] : null;
                slot.Element.enabled = slot.Element.sprite != null;
                slot.Health.anchorMax = new Vector2(_monsterSession.Progress.GetMonsterHp(monster) /
                    (float)Mathf.Max(1, _monsterSession.Progress.GetMonsterStats(monster).MaxHp), 1f);
                FitPartyArt(slot.Art, slot.ArtBounds);
            }
        }

        private PartySlot SlotFor(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(_partySlots, slot => slot.Entry?.Id == id);
        internal Button PartySlotAction(string id) => SlotFor(id)?.Unequip;
        internal Button PartySlotInspect(string id) => _ownedLibrary ? SlotFor(id)?.Inspect : null;
        private MonsterCodexCard ReserveCard(string id) => string.IsNullOrEmpty(id) ? null :
            Array.Find(_cards, card => card != null && card.gameObject.activeSelf && card.name == "CodexEntry_" + id);

        private void InspectPartySlot(PartySlot slot)
        {
            if (slot.Entry != null) { OpenEntry(slot.Entry); _returnCard = slot.Inspect; }
            else if (_results.Count > 0) { Select(_cards[0].PartyButton); RevealFocus(_monsterScroll,(RectTransform)_cards[0].transform); }
            else { SetLibraryPartyNotice("No matching reserves."); Select(_search); }
        }

        private void EquipReserve(MonsterCodexEntry entry, Button origin)
        {
            if (!IsOwnedLibraryOpen || PartyExchangeOpen || _partyActionFrame == Time.frameCount || SlotFor(entry.Id) != null) return;
            if (_monsterSession.GetEquippedMonsters(_monsterStarter, _catalog).Count >= WorldSession.PartyCapacity)
            { BeginPartyReplacement(entry, origin); return; }
            var from = CaptureArt(ReserveCard(entry.Id)?.Art);
            if (!PartySaved(_monsterSession.TryEquipMonster(entry.Id, _monsterStarter, _catalog), origin)) return;
            RefreshAfterPartyWrite();
            var slot = SlotFor(entry.Id);
            Select(slot?.Inspect);
            PlayPartyTravel(from, slot?.Art, entry.Monster.Element);
        }

        private void UnequipPartySlot(PartySlot slot)
        {
            if (!IsOwnedLibraryOpen || PartyExchangeOpen || slot.Entry == null || _partyActionFrame == Time.frameCount) return;
            var entry = slot.Entry;
            var from = CaptureArt(slot.Art);
            if (!PartySaved(_monsterSession.TryUnequipMonster(entry.Id, _monsterStarter, _catalog), slot.Unequip)) return;
            RefreshAfterPartyWrite();
            var reserve = ReserveCard(entry.Id);
            Select(slot.Inspect);
            PlayPartyTravel(from, reserve?.Art, entry.Monster.Element);
        }

        private void WakeReserve(MonsterCodexEntry entry, Button origin)
        {
            if (!IsOwnedLibraryOpen || PartyExchangeOpen || !_monsterSession.IsMonsterSleeping(entry.Monster)) return;
            if (!PartySaved(_monsterSession.TrySetMonsterSleeping(entry.Monster, false), origin)) return;
            RefreshAfterPartyWrite();
            Select(ReserveCard(entry.Id)?.PartyButton);
            AevarethUiRuntime.PlayCue(SleepPresentation.WakeCue);
        }

        private void MakePartyLead(PartySlot slot)
        {
            if (!IsOwnedLibraryOpen || PartyExchangeOpen || slot.Entry == null || !slot.Lead.IsInteractable()) return;
            var previous = SlotFor(_monsterSession.GetActiveMonster(_monsterStarter, _catalog)?.Id);
            var marker = CaptureArt(previous?.Marker);
            if (!PartySaved(_monsterSession.TrySetActiveMonster(slot.Entry.Id, _monsterStarter, _catalog), slot.Lead)) return;
            RefreshAfterPartyWrite();
            Select(slot.Inspect);
            PlayPartyTravel(marker, slot.Marker, slot.Entry.Monster.Element);
        }

        private bool PartySaved(bool saved, Button origin)
        {
            _partyActionFrame = Time.frameCount;
            SetLibraryPartyNotice(saved ? string.Empty : _monsterSession.LastError);
            if (!saved) Select(origin);
            else if (Application.isPlaying) GetComponentInParent<HomeScreen>()?.RefreshParty(false);
            return saved;
        }

        private void RefreshAfterPartyWrite()
        {
            Vector2 offset = _monsterScroll.content.anchoredPosition;
            _index = new MonsterCodexIndex(_catalog, _maps, _monsterSession.Progress, _monsterStarter);
            RefreshResults();
            Canvas.ForceUpdateCanvases();
            float max = Mathf.Max(0f, _monsterScroll.content.rect.height - _monsterScroll.viewport.rect.height);
            _monsterScroll.content.anchoredPosition = new Vector2(offset.x, Mathf.Clamp(offset.y, 0, max));
        }

        private void BeginPartyReplacement(MonsterCodexEntry incoming, Button origin)
        {
            if (_exchangeRoot == null || PartyExchangeOpen || !incoming.Owned) return;
            _incoming = incoming; _outgoing = null; _exchangeOrigin = origin;
            _incomingArt.sprite = incoming.Monster.GetFrontForStage(incoming.CompanionStage);
            _incomingName.text = incoming.DisplayName;
            _outgoingArt.enabled = false; _outgoingName.text = "Choose a companion";
            _exchangeNotice.text = string.Empty; _exchangeConfirm.interactable = false;
            var party = _monsterSession.GetEquippedMonsters(_monsterStarter, _catalog);
            for (int i = 0; i < _partySlots.Length; i++)
            {
                var slot = _partySlots[i];
                slot.Entry = i < party.Count ? _index.Entries.FirstOrDefault(entry => entry.Id == party[i].Id) : null;
                slot.Candidate.gameObject.SetActive(slot.Entry != null);
                if (slot.Entry == null) continue;
                slot.CandidateArt.sprite = slot.Entry.Monster.GetFrontForStage(slot.Entry.CompanionStage);
                slot.CandidateName.text = slot.Entry.DisplayName;
                slot.CandidatePlate.Element = slot.Entry.Monster.Element;
                slot.CandidatePlate.color = Color.white;
            }
            _exchangeRoot.SetActive(true);
            Canvas.ForceUpdateCanvases();
            FitOpenOverlays();
            ConfigureNavigation(); Select(_exchangeCancel);
        }

        // Overlay portraits are fitted when shown and again whenever the layout changes underneath them.
        private void FitOpenOverlays()
        {
            if (PartyExchangeOpen)
            {
                FitPartyArt(_incomingArt, (RectTransform)_incomingArt.transform.parent);
                if (_outgoingArt.enabled) FitPartyArt(_outgoingArt, (RectTransform)_outgoingArt.transform.parent);
                foreach (var slot in _partySlots)
                    if (slot.Candidate.gameObject.activeSelf) FitPartyArt(slot.CandidateArt, (RectTransform)slot.CandidateArt.transform.parent);
            }
            if (_pendingRemoval != null && _removeConfirmRoot != null && _removeConfirmRoot.activeSelf) FitReleaseArtwork();
        }

        private void SelectPartyExchange(PartySlot slot)
        {
            if (!PartyExchangeOpen || slot.Entry == null) return;
            _outgoing = slot.Entry;
            _outgoingArt.enabled = true; _outgoingArt.sprite = slot.CandidateArt.sprite;
            FitPartyArt(_outgoingArt, (RectTransform)_outgoingArt.transform.parent);
            _outgoingName.text = _outgoing.DisplayName;
            // The companion chosen to leave stays bright; the others recede.
            foreach (var other in _partySlots) other.CandidatePlate.color = other == slot ? Color.white : _restingArtColor;
            _exchangeConfirm.interactable = true;
            ConfigureNavigation(); Select(_exchangeConfirm);
        }

        private void ConfirmPartyExchange()
        {
            if (!PartyExchangeOpen || _outgoing == null || _incoming == null || _partyActionFrame == Time.frameCount) return;
            var incoming = _incoming; var outgoing = _outgoing;
            var entering = CaptureArt(IsDetailOpen ? _incomingArt : ReserveCard(incoming.Id)?.Art);
            var leaving = CaptureArt(IsDetailOpen ? _outgoingArt : SlotFor(outgoing.Id)?.Art);
            _partyActionFrame = Time.frameCount;
            if (!_monsterSession.TryReplacePartyMonster(outgoing.Id, incoming.Id, _monsterStarter, _catalog))
            { _exchangeNotice.text = _monsterSession.LastError; return; }
            if (Application.isPlaying) GetComponentInParent<HomeScreen>()?.RefreshParty(false);
            ClosePartyExchange();
            if (IsDetailOpen) { RefreshMonsterSnapshot(); Select(_partyToggle); PlayPartyTravel(entering, _monsterArt, incoming.Monster.Element); return; }
            RefreshAfterPartyWrite();
            var slot = SlotFor(incoming.Id);
            Select(slot?.Inspect);
            PlayPartyTravel(entering, slot?.Art, incoming.Monster.Element, leaving, ReserveCard(outgoing.Id)?.Art);
        }

        private void ClosePartyExchange()
        {
            if (_exchangeRoot != null) _exchangeRoot.SetActive(false);
            _incoming = null; _outgoing = null; _exchangeOrigin = null;
        }

        private void CancelPartyExchange()
        {
            var origin = _exchangeOrigin;
            ClosePartyExchange(); ConfigureNavigation(); Select(origin);
        }

        private struct ArtPosition { public Sprite Sprite; public Bounds Bounds; public Color Color; }
        private ArtPosition CaptureArt(Image image) => image == null ? default : new ArtPosition
        {
            Sprite = image.sprite, Bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_frame, image.rectTransform),
            Color = image.color
        };

        private void PlayPartyTravel(ArtPosition start, Image target, MapElement element, ArtPosition other = default, Image otherTarget = null)
        {
            EndPartyTravel();
            AevarethUiRuntime.PlayCue(_partyChangeCue);
            if (!Application.isPlaying || AevarethUiPreferences.ReducedMotion || _partyTravelSeconds <= 0f || _partyTravellers.Length != 2) return;
            _travelTargets[0] = target; _travelTargets[1] = otherTarget;
            _partyTravel = StartCoroutine(MovePartyArt(new[] { start, other }, element));
        }

        private IEnumerator MovePartyArt(ArtPosition[] starts, MapElement element)
        {
            for (int i = 0; i < starts.Length; i++)
            {
                var target = _travelTargets[i];
                if (starts[i].Sprite == null || target == null) continue;
                var ghost = _partyTravellers[i];
                ghost.sprite = starts[i].Sprite; ghost.enabled = true;
                target.canvasRenderer.SetAlpha(0f);
            }
            for (float age = 0f; age < _partyTravelSeconds; age += Time.unscaledDeltaTime)
            {
                float t = AevarethMotion.EaseOutCubic(age / _partyTravelSeconds);
                for (int i = 0; i < starts.Length; i++)
                {
                    var ghost = _partyTravellers[i]; var target = _travelTargets[i];
                    if (!ghost.enabled || target == null) continue;
                    Bounds end = RectTransformUtility.CalculateRelativeRectTransformBounds(_frame, target.rectTransform);
                    ghost.rectTransform.position = _frame.TransformPoint(Vector3.Lerp(starts[i].Bounds.center, end.center, t));
                    ghost.rectTransform.sizeDelta = Vector2.Lerp(starts[i].Bounds.size, end.size, t);
                    float accent = AevarethUiPreferences.ReducedFlash ? 0f : .22f * Mathf.Sin(t * Mathf.PI);
                    ghost.color = Color.Lerp(starts[i].Color, MapElementGraphic.ElementColor(element), accent);
                }
                yield return null;
            }
            _partyTravel = null; EndPartyTravel();
        }

        private void EndPartyTravel()
        {
            if (_partyTravel != null) StopCoroutine(_partyTravel);
            _partyTravel = null;
            foreach (var ghost in _partyTravellers) if (ghost != null) ghost.enabled = false;
            for (int i = 0; i < _travelTargets.Length; i++)
            {
                if (_travelTargets[i] != null) _travelTargets[i].canvasRenderer.SetAlpha(1f);
                _travelTargets[i] = null;
            }
        }
    }
}
