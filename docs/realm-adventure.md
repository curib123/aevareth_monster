# Realm adventures and the Concord postgame

The ten-world campaign extends the retained **Lanterns Beneath the Tide** story with three authored acts in every realm. Investigations connect witnesses, independent records, mechanisms, contradictions and lasting resolutions. Accepted approaches change the assistance available later; incorrect puzzle answers provide recoverable hints without spending items or completing the puzzle. Each act also contains two finite keeper trials, with free rest before them.

Land retains the saved `Grass` element value. All existing world IDs, original guardian IDs, seven scene indices, fifty species, produced forms and canonical monster artwork remain authoritative. New legendary investigations use existing species and their produced art.

## Architecture decision

Three approaches were compared: patching individual screens and encounters would
leave the repeated campaign structure and split persistence paths; replacing the
framework would introduce unnecessary migration and scene risk; extending the
existing authority preserves established identities while allowing authored
content, shared presentation and configurable rules. The implementation uses the
third approach. WorldSession remains the transaction boundary; data catalogs,
balance settings and reusable native UI own their separate responsibilities.

## Implemented breadth

The catalog contains 10 chapters,95 quest records and 785 activities. These comprise 30 main acts,45 optional regional investigations,10 legendary investigations and 10 aggregate regional main quests. There are 225 puzzles,174 free camps and 51 postgame challenge definitions. The 785 activities are not 785 full quests.

The campaign provides 570 playable interactions after excluding camps, postgame, the epilogue and the unavailable alternative witness route. Each world has six added main-act Trainer trials. The 123 campaign combat locations include the 63 retained encounters;51 postgame locations bring the total to 174. Every combat location has an adjacent free camp.

| Realm / stable ID | Campaign interactions | Common required steps | Regional side quests | All puzzles, including its legendary invitation | All activities, including camps/postgame |
|---|---:|---:|---:|---:|---:|
| Land — Verdant Reach / `verdant-reach` |36|29|2|14|60|
| Water — Tideglass Coast / `tideglass-coast` |42|32|3|15|64|
| Fire — Emberfall Peaks / `emberfall-peaks` |45|35|3|18|66|
| Air — Zephyr Heights / `zephyr-heights` |51|38|4|19|72|
| Electric — Stormforge Reach / `stormforge-reach` |54|41|4|22|75|
| Ice — Frostveil Expanse / `frostveil-expanse` |60|44|5|23|81|
| Light — Dawnspire Sanctuary / `dawnspire-sanctuary` |63|47|5|26|84|
| Dark — Umbral Hollow / `umbral-hollow` |69|50|6|27|90|
| Poison — Venomfen Marsh / `venomfen-marsh` |72|53|6|30|93|
| Psychic — Astral Reverie / `astral-reverie` |78|56|7|31|100|

The 1337 map nodes preserve all 541 original nodes and their 556 undirected original edges. One hundred original trail stops host new main interactions or camps; their IDs and original positions remain stable. Added districts and connectors increase exploration breadth. Counts include repeated camp presentation and contextual callbacks:215 of 225 puzzle prompts are distinct, with ten legendary invitations deliberately revisiting their realm's final promise.

## Ten distinct journeys

**Verdant Reach:** *The Rangers' Broken Circle* repairs conflicting lookout signals and the two keepers' acknowledgment rule. *The Willow Refuge Hearing* distinguishes blocked drinking water from garden overflow, then restores shared inspection. *The Hollow Heart's Witness* recovers the Root Warden's history and prepares a living channel before its gift leaves the refuge. The overarching choice prioritizes Fern Refuge or Willow Bridge, and its witness supplies different help at the shared sluice.

Optional investigations: **The Map Beneath the Moss** and **A Line Through the Grove**.

**Tideglass Coast:** *The Harbor's Two Ledgers* traces emergency supplies trapped by an overwritten cargo category. *The Reef's Breathing Stair* restores safe air-vent/drain order with independent shore observation. *The Wreck's Unheard Crew* reconstructs why a high trading lamp failed to answer a low rescue call. Diver and pilot routes offer different evidence for releasing the pearl chamber's pressure; tide locks respond to deliberate choices rather than real-world tides.

Optional investigations: **The Diver's Unclaimed Bell**, **The Lens That Faces Home** and **The Quiet Current**.

**Emberfall Peaks:** *The Mine That Must Breathe* restores intake/exhaust before heat and preserves an independent exit. *The Ashflower Cradle* separates a porous heated cup from its cool carrying frame. *The Caldera's Public Flue* restores shared draft instead of treating one strong private fire as proof that every refuge is warm. Choosing miners or nursery first changes the assistance used to carry the living coal.

Optional investigations: **Footprints in the Warm Ash**, **The Furnace with Two Doors** and **The Clay That Carries Fire**.

**Zephyr Heights:** *The Pilgrims' Anchor Court* restores independent terrace lines and mutual rescue rights. *The Bellwright's False Calm* tests a locked festival vane and a mismatched gear ratio. *The Monastery's Lower Door* restores a complete ramp, clear resting shelf and independently reachable latch. Lower rope anchors or upper bell repairs supply different help to the wind organ; its anchor/bridge/bell order is learned from pilgrim records.

Optional investigations: **Letters Across the Cloud Sea**, **The Unstruck Bell**, **A Path for Grounded Wings** and **Sails Without a Race**.

**Stormforge Reach:** *The Commons' Missing Return* separates supply readings from safe return paths and checks meter zero. *The Workers' Stalled Tram* distinguishes evacuation need, ceremonial priority and actual occupancy. *The Witness in the Workshop* preserves chosen automaton memory and the independent source of its warning. Commons or tram repairs provide different assistance at the central relay.

Optional investigations: **The Missing Light**, **A Name Beyond the Serial**, **The Grounded Observatory** and **The Door Below the Tram**.

**Frostveil Expanse:** *The Shelter with No Space* distinguishes occupied beds from reserved dry rooms and checks ventilation. *The Fjord's Quiet Weight* accounts for removed supports, distributed loads and a biased weighing beam. *The Glacier's Returning Light* tests two-way routes, visitor sight lines and fixed-symbol directions. Surface surveyors or a cavern family provide the map or covered lantern used to reveal the missing shelter memory.

Optional investigations: **The Last Expedition Note**, **The Shared Winter Table**, **The Aurora in the Margins**, **Tracks Across Thin Ice** and **The Song Under the Lake**.

**Dawnspire Sanctuary:** *The Founders' Unbarred Gate* investigates a temporary closure copied into a permanent rule, accessible notices and intelligible hearings. *The Aqueduct's Hidden Branch* tests public water distribution, compatible units and comparable garden conditions. *The Hearing Beneath the Mural* preserves an altered image, an omitted reply and a discoverable correction. Travelers' testimony or the orchard's public-channel survey supports the joint hearing.

Optional investigations: **The Petition at the Gate**, **Gold Paint Over an Empty Seat**, **Water for the Outer Beds**, **A Letter to the Hollow** and **The Keeper Who Listened**.

**Umbral Hollow:** *The Civilian Register* restores names with provenance, distinguishes people who share a name and preserves the history of corrections. *The Choir's Unfinished Measure* separates a new voice from an echo and hearing from agreement. *The Door Behind the Crown* tests a real inside exit, clearance, approach signs and resident reach. The choir's refrain or the civilian name-roll restores the names hidden by the rank register.

Optional investigations: **The Watchkeeper Without a Name**, **The Creature at the Threshold**, **A Rest Between the Notes**, **The Door Behind the Reliquary**, **The Lantern That Keeps a Place** and **The Register's Missing Ink**.

**Venomfen Marsh:** *The Clinic's Broken Chain* tests source/transfer/receiving samples, equal dilution, clean containers and individual reactions. *The Research Channel's Return* distinguishes connection tests from medicinal proof and follows separate water routes. *The Village That Bends* tests flexible support, model scale, inspection access and named responders. Clinic records or the research-channel survey resolve the contamination dispute; failed remedy arrangements consume no unique ingredient.

Optional investigations: **The Accused Apothecary**, **The Caravan's Bitter Cargo**, **The Root and the Glowcap**, **The Closed Research Ledger**, **The Hunter's Empty Net** and **The Village Above the Water**.

**Astral Reverie:** *The Observatory's Perfect Account* tests independent sources and consequences observed under different conditions. *The Companion's Unchosen Room* preserves invitation, refusal and revision, and exposes two doors to the same imposed role as a false choice. *The Assembly's Open Seat* tests understandable invitations, unheard places and continuing objections. Public vows or companions' memories challenge a dream that would replace every imperfect voice with one ruler. The last promise precedes the guardian, Astral return passage and new Home epilogue.

Optional investigations: **The Vows and Their Witnesses**, **The Companion Outside the Dream**, **Two True Accounts**, **Rooms That Remember Forward**, **The Letter Selene Never Sent**, **The Star Missing from the Chart** and **The Eleventh Seat**.

## Pacing targets and what the audit measures

The hours below are **unverified human design budgets**, not demonstrated completion times or timer requirements. At 45–60 minutes per day they aim to support several sessions per map. No daily reset, wait, capture quota, rare drop, purchase or repeated-win requirement enforces them.

| Realm | Target hours | Calculated main-route travel minimum, seconds | Prompt reading at assumed 200 words/minute, minutes |
|---|---:|---:|---:|
| Land |4–5|40.8|7.6|
| Water |4.5–6|42.6|8.6|
| Fire |5–7|51.0|9.4|
| Air |5.5–7.5|58.5|10.8|
| Electric |6–8|52.0|11.1|
| Ice |6.5–8.5|54.8|12.3|
| Light |7–9|53.2|12.7|
| Dark |7.5–10|66.4|14.3|
| Poison |8–11|63.3|14.9|
| Psychic |9–12|66.8|16.4|

These figures come from the 26 October graph/pace authoring audit. Travel is a topological lower bound using the native 400 units/second speed and 0.55–6 second segment clamps. It ignores gate state and selected-witness/trial detours, and omits puzzle reasoning, battle presentation, menus, optional exploration and cross-world story returns. Reading covers 23,628 campaign prompt words, excluding choice text, responses, retained dialogue and postgame. The combined minima are approximately 9.2 minutes of calculated travel and 118.1 minutes of assumed prompt reading; **they do not establish the 63–84 hour target budget**.

Duration validation needs 45–60 minute first-play sessions with saved stopping points. Record evidence-reading and decisions, puzzle attempts/hints, encounter turns and presentation, purposeful traversal and optional exploration separately. Report critical-route, explorer and completionist results with sample sizes. Exclude idle/background time, recovery waits and farming. Missed targets call for deeper authored problems and consequences, not slower walking or inflated enemy HP.

## Ending the campaign and opening postgame

Worlds retain their original guardian-gated order. Fresh journeys must complete each realm's common investigations before its guardian. The first two worlds also retain Lira and Mira's pearl/root-spark return journey. Fresh Fire entry requires restoring Mira's beacon, sharing Lira's homecoming and returning Home.

The new Home epilogue requires all ten original `<world-id>/guardian` completions and all nine final-story flags:

```text
lanterns-heart-failing
lanterns-sea-beacon
lanterns-echo-pearl
lanterns-hidden-root-open
lanterns-root-spark
lanterns-beacon-restored
lanterns-homecoming
sanctuary-epilogue
concord-homecoming
```

The old sanctuary epilogue is the early Lanterns homecoming; it is not the new all-ten conclusion. Accepting the new epilogue records `adventure-concord-epilogue`. Postgame requires both the completed main story and that acceptance.

| Mode | Actual requirements and progress |
|---|---|
| Ten champion rematches | New Home epilogue. Separate encounter IDs preserve original guardian blessings and first rewards. |
| Ten legendary investigations | Epilogue, then the realm's trace and evidence-led invitation, successful capture, and a recorded resolution. A victorious defeat without capture does not finish the capture objective. |
| Ten elite trials | Epilogue and that realm's champion rematch. These encounters remain optional. |
| Concord Tower | Twenty persistent sequential floors; floor 1 requires epilogue, later floors require the preceding clear. Every floor has free rest. Leaving preserves earned floor milestones. |
| Concord superboss — The Unanswered Star | Epilogue, Tower 20, all ten champion rematches and all ten legendary captures. |
| Owned Codex milestones | Explicit one-time claims at 10/25/50 owned species. These claims depend on ownership; they are not gated by the epilogue or by merely viewing the Codex. |

Legendary targets are Tuskroot, Tideclaw, Pyrekit, Zephmoth, Voltalet, Snowlet, Prismwyr, Vesperbat, Venslug and Somni in world order. “Legendary” identifies a particular investigation encounter, not a new species or invented sprite. Capturing an already owned target still completes its investigation without replacing that companion's saved training. All Prisms remain legal for eligible wild targets; the selected chance and configured resistance determine difficulty.

Challenge milestones and first-clear rewards use stable receipts. Optional replays may use the configured repeat-battle rewards; they do not repeat the first-clear claim. Codex claims award 100/250/500 coins and 5/10/20 Prisms respectively, once per ownership threshold. Camps and Home rest refill HP and actual configured skill uses freely; camp supplies respect the shared configured Prism floor rather than providing unlimited stock.

## Persistence and legacy journeys

Quest state lives in the existing WorldProgress save alongside battle, collection, inventory and commerce state. There is no parallel quest save file. World schema 13 continues reading versions 1–12; unsupported future versions remain protected, and unknown species/item/story records remain preserved.

| State | Saved identity |
|---|---|
| Activity complete | `adventure-complete-<activity-id>` |
| Accepted choice | `adventure-choice-<activity-id>-<choice-id>` |
| Main-act victories | Activity-completion flags for `<act-id>-trial-a` and `<act-id>-trial-b`, granted by their actual battle nodes. |
| Fresh expansion journey | `adventure-expanded-journey` |
| Initialization receipt | `adventure-system-initialized` |
| Established save cohort | `realm-expansion-legacy-cohort` |
| New epilogue | `adventure-concord-epilogue` |
| Challenge first-clear claim | Commerce claim `adventure-challenge-<challenge-id>` |
| Owned Codex claim | Commerce claim `codex-owned-10`, `codex-owned-25` or `codex-owned-50` |

Established saves retain visited worlds and completed guardians. Newly added main acts do not retrospectively reseal those guardians, but added activities still check their own clues and choices. Quest completion requires common stages and the selected approach's resolution, never both mutually exclusive witness paths. Once accepted, a choice cannot be exchanged for another outcome or another reward.

A completed one-shot treasure can be revisited if its own nonempty GrantedStoryFlag is missing. This repairs old echo-pearl/root-spark milestones through normal interaction. Existing completion credit prevents another coin/item reward, and the repair closes once the flag exists. NPC story phases keep their existing prerequisite/phase logic; no generic phase inference is performed. The replayable Astral return can likewise supply its missing homecoming flag. Missing Home milestones require the appropriate actual Home return/rest.

## Authoring and configuration

Read [AGENTS.md](../AGENTS.md) and the [Unity project context](../Assets/_Aevareth_Monster_Realm/Docs/UnityProjectContext.md) before authoring. Preserve original IDs, enum values, GUIDs, world positions, routes and all monster production content.

The catalog loads from `Aevareth/Adventure/RealmAdventureCatalog`; the asset is `Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Adventure/RealmAdventureCatalog.asset`. Runtime data and authority are under `Runtime/Adventure/`:

- `RealmAdventureContent.cs` owns the regional promise, optional cases, legendary chains, camps and postgame defaults. `RealmAdventureContent.Acts.cs` owns the thirty main acts and additional independent inspections.
- `AdventureActivity.cs` defines activities, choices, quests, chapters and challenge DTOs. `RealmAdventureCatalog.cs` resolves their stable IDs and map/node bindings.
- `WorldSession.Adventure.cs` validates and commits accepted actions, recovery, first-clear claims and Codex rewards. `PostgameRules.cs` defines the exact ending condition. UI observes this authority rather than writing save flags directly.
- `MapNodeDefinition` binds AdventureId and AdventureRequiredFlags to locations. Strategy/DifficultyTier configure opponents; higher CaptureResistance makes capture harder, with 1 as baseline. Legendary marks the separate wild investigation target. `GameBalance`, loaded from `Aevareth/Adventure/GameBalance`, owns the numerical curves; content text is not the balance authority.

Edit the authored source records and rebuild; inspector-only catalog/map changes can be overwritten by explicit authoring. Keep activity/choice/trial IDs stable. Put clues at earlier reachable activities, supply recoverable incorrect responses, and make a correct choice's prerequisites match its chosen approach. Required quest arrays contain common stages; enforce alternative evidence through the relevant choice requirements. A new trial must grant the exact flag its following stage requires, own a real configured monster, and have an adjacent free camp.

`Editor/RealmContentBuilder.Build()` authors data only. It requires the exact disposable `C:/Users/studi/aevareth-sigil-validation` project and `CodexValidation/AevarethExplorationValidated` identity; it does not run on import or open scenes. Persistent assets are guarded even through direct Configure calls. Run `RealmAdventureSceneBuilder.BuildAndRender()` separately when the native activity/journal presentation needs authoring. Never use the main active/unsaved scene or player saves for validation.

Set `AEVARETH_REALM_OUTPUT` outside Assets for `realm-content-catalog.json` and `realm-content-graph-pace-audit.json`. The latter reports content counts, prompt words, explicit timing assumptions and graph minima. `RealmContentBaseline.cs` identifies the canonical 541 nodes/556 edges independently of repeat-build input, preventing an expanded map from being relabeled as original content in the audit. Repeated configuration must leave node/route counts unchanged.

Relevant checks include RealmAdventureContentTests, RealmAdventureSessionTests, RealmLegacyStoryMilestoneTests, RealmContentAuditBaselineTests and both variants of RealmCampaignAuthorityReachabilityTests. The authority journey exercises actual travel and activity APIs but supplies battle victory outcomes; it is not a claim that every encounter, optional branch or human-duration target was playtested. Final native/build evidence belongs in the delivery verification record.

## Shared presentation and art provenance

SkillArtworkView and SkillCardPanel compose the existing skill assets into a circular frame with a centered native rune. Battle, equipped details and Codex use the same card/artwork path and actual configured use limits. PrismIconGraphic draws ten reusable faceted Prisms with the existing elemental glyph language; these are native Unity UI geometry, not downloaded third-party art. Existing backgrounds, monster production artwork and Gilded surfaces retain their original provenance and GUIDs. The starter carousel uses existing three-starter data and an explicit permanent confirmation. No additional monster species, paid assets or package dependencies were introduced.
