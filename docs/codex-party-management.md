# Codex, My Monsters and monster details

The Codex is one authored screen shared by Home and the Atlas (`MonsterCodexView` and its partial files). It presents saved
state only: ownership, party membership, the lead, recovery and discovery stay with `WorldSession` and `WorldProgress`.
Home and the Atlas each save their own copy of the view; one explicit tool authors both.

## Tabs

| Tab | Content | Notes |
| --- | --- | --- |
| Wild | The 122 Wild families | Undiscovered families are black silhouettes with `???`; a discovered or owned family shows its art, name and element |
| My Monsters | The Battle Party above the Reserves | Replaces the old "Captured / Equipped" tab |
| Divine | The 52 Divine families | Always inspectable; an unowned family is marked Seen or Unseen, an owned one carries the gold owned mark |

All three share the search field and the element filter; Wild and Divine add a discovery filter. Switching tab, searching or filtering fades the grid
up over the theme's `MotionDuration` and plays `sfx_ui_tab_switch`. The Wild backdrop is the watercolor; Divine uses the
Light terrace. Cards fill their art well at one size whatever the evolution stage (`maximumStage: 1`); the grid chooses 2 to 4
columns from `_libraryMinCardWidth`, `_libraryCardAspect` and `_libraryGap`.

A newly seen family flashes once with its element colour and `sfx_codex_discovery` the next time its tab opens. The record
of what has already been shown lives only in memory for the journey, so browsing never writes a sighting to the save.

## My Monsters

The collection supports 1,000 unique families without an element cap. The active
party remains four. Divine companions can be unequipped but cannot be released;
their detail view hides Release and the command also rejects it. Normal recovery
updates restore active Divine companions released by older versions only when
retained acquisition history proves ownership. Recovery and release changes use
the existing atomic session save. See [gameplay balance](gameplay-balance.md).

**Battle Party.** Four plated slots and `n / 4`. A slot shows the companion's art, element, name, level, a thin HP bar and a
crown. An empty slot is a quiet plate with a plus; tapping it moves focus to the first reserve's Equip.

- The crown is gold on the lead. On any other ready companion it is a dimmed tap target that makes that companion the lead
  (`TrySetActiveMonster`); it is inert while the companion rests or is in battle.
- **Unequip** returns the companion to the reserves. The last equipped companion cannot be unequipped (`Unequip` is disabled).
- Tapping the plate opens the shared monster details.

**Reserves.** Owned, unequipped companions as large art cards, filtered by the same search and element filter. Each card has
**Equip**, plus **Wake** when it is asleep. A resting companion carries a moon badge; one recovering from a faint carries a
heart badge, and Wake is not offered until it has recovered. Recovery never changes party membership or blocks Equip.

**Equip and Replace.** Equip adds the companion to the first free slot (`TryEquipMonster`). When the party is full, Equip
opens the replacement sheet instead: the incoming companion on the left, the four members as choices, the chosen one shown on
the right as leaving. **Replace** commits with `TryReplacePartyMonster`, one saved transaction that swaps the slot, keeps the
lead if it stays in the party, and otherwise moves the lead to the first ready member. Cancel changes nothing.

**Feedback.** After the save succeeds the companion's art travels from its old position to its new one (`_partyTravelSeconds`,
0.28 s, ease-out cubic, a faint element tint) with `sfx_monster_card_select`; a Replace moves both. The lead change moves the
crown between slots. A failed save shows the session's own message and starts no animation. Reduced motion skips the travel and
reduced flash removes the tint. The reserve list keeps its scroll position through every change, and Home's party strip is
refreshed from the same save.

**Terms.** Equip adds to the battle party, Unequip returns to the reserves, Release removes from the collection. Release is
never offered on a card.

## Monster details

The shared detail view (Home and Codex) has four tabs: Overview, Skills, Stats and Evolution. Overview shows the family story,
the stat grid, habitat and matchups. The Evolution tab previews each stage: the current form is labelled, forms not yet earned
are labelled Preview or show their unlock level, and previewing never changes the monster. Changing form fades the art over
`_formFadeSeconds`.

For an owned monster the subtitle reads `Lv. n · Lead`, `Equipped` or `Reserve`, and the HP line adds `Sleeping` or
`Recovering`. On Overview, one row under the tabs holds Equip, Unequip or Replace, Wake when it applies, Make Lead for another ready
equipped companion, and **Release**.

**Release** is a quiet text action. It opens a confirmation with the companion's art and name and one line of consequence
(`Leaves your collection.` or `Leaves your collection and battle party.`). It is hidden for the starter, for the last equipped
companion and for a companion with unfinished progression, and `TryRemoveMonster` still enforces each of those. Discovery
records, progression, farm cleanup and the lead fallback are the existing session rules.

## Configuration

Everything is saved on the two scene copies of `MonsterCodexView`, so it is tuned in the Inspector:

| Group | Fields |
| --- | --- |
| Library | `_libraryMinCardWidth`, `_libraryCardAspect`, `_libraryGap`, `_wildBackdrop`, `_divineBackdrop`, `_gridFade`, `_discoveryCue`, `_discoveryFlourish`, `_discoverySeconds` |
| Party | `_partyOverviewHeight`, `_partySlots`, `_partyChangeCue`, `_partyTravelSeconds`, `_leadMarkerColor`, `_idleMarkerColor`, `_restingArtColor`, `_sleepIcon`, `_recoveringIcon` |
| Details | `_formFadeSeconds`, `_detailArtFade`, `_monsterTabHeight` |

Art placement uses `MonsterStageSizing` and the saved visible bounds, so changing a sprite's framing there moves every card,
slot and modal together.

`Tools/Aevareth/Monsters/Author Codex and Party Presentation` authors both scenes. The library and the monster showcase steps
skip a scene that already has them. The Battle Party strip and the replacement sheet are owned by the tool and rebuilt on
every run, so changing their layout is an edit to `MonsterPartyCodexAuthoring.Loadout.cs` and one run. The crown comes from
`tools/ui-art/build_party_lead_crown.py`; the sleep and heal badges reuse `nav_art_sleep.png` and `nav_heal.png`.

## Tutorials

Lira's Codex lesson and the monster management lesson name My Monsters, the four slots, Equip, Unequip, Replace, the crown,
Wake and Release. Two contextual tips appear once each, when they apply and never while a replacement is being chosen: a full
party with reserves (`codex-full-party`) and a visible Wake action (`codex-wake-companion`). The lesson order, step ids, saved
progress, skip, resume and replay are unchanged; no step requires releasing a monster.

## Ownership limits against the roster

The roster holds 174 active families, 122 Wild and 52 Divine (44 retired definitions keep their saved ids). The limits in
`WorldSession` are a party of 4, a collection of 50 and 5 companions per element. A player can discover every family but can
own at most 50 of 174 at once, and no more than 5 of the 14 elements that have more than 5 families (Hybrid has 32). The total
of 50 is the limit that binds first, since 19 elements at 5 each would allow 95. These limits are unchanged.

## Verification

Unity 6000.5.6f1, clean batch Editor, scoped `AEVARETH_TEST_SESSION` storage.

| Check | Result |
| --- | --- |
| Compile, scene authoring, preview renders | No compile errors; both scenes regenerated from their pre-redesign copies |
| EditMode, Codex, party, tutorial, sizing and UI classes (388 tests) | 362 passed, 26 failed. The same 26 fail on clean `main`; two search-by-id tests that fail there pass here |
| EditMode, full suite on this branch before the last fixes (4,128 tests) | 393 failed. Scanned for Codex, party, Home and Atlas surfaces; three regressions found and fixed (Stage 3 hero clamp, two sizing tests; the old hidden-back Codex test). The rest are battle, skill, exploration and audio suites in untouched areas and were not re-baselined in full |
| PlayMode, 38 Codex, party, tutorial, rest and sleep flows | 34 passed; the 4 failures were test-side (new party strip, search by name, a long frame after PNG writes, a stale wait) and pass after the fixes |
| PlayMode, full suite | Not obtained: the batch run produced no output for 49 minutes and was stopped |
| Camera previews | Fourteen states at 540x960, 540x1200, 768x1024 and 1280x720 |
| Motion capture | Equip, unequip, make lead, replace and evolution preview at 540x960 and 660x880 show intermediate frames |

Failures that predate this work: the archive-layout text measurement, the saved-view reference check (it stops at a Grass
element key), the 107-versus-120 skill panel count (Codex skill filter and skill card tests), and the back-facing framing
bounds in `MonsterRestHomeTests`.

Not verified: a physical Android device, audio by ear, reduced-motion and reduced-flash behaviour on screen (code paths only),
frame time on a device, and the Atlas copy of the Codex in PlayMode (its saved bindings are covered by the EditMode checks).
Local evidence is under `Logs/CodexRedesign/`.
