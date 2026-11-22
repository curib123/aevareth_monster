# Element presentation production inputs

This folder retains the phase-2 artwork, original built-in generator returns,
prompts, hashes, acceptance/rejection decisions, audio receipts and the explicit
Editor's saved-owner patch plan. Nothing here is a monster-family admission.

- `art-plan.json`, `briefs/`: per-asset constraints and reference paths. Actual
  amended prompts are retained alongside the original briefs.
- `generation-receipts.json`: built-in `image_gen.imagegen` return locations.
  The provider did not expose a model or tool version; neither is guessed.
- `raw/`, `raw-provenance.json`: all 19 returned PNGs, including the rejected
  flower badge and three rejected heavy frames. Every result was opened.
- `art-provenance.json`: 18 exact delivery images, dimensions, source/output
  hashes, preparation and final UI-size visual review. Three Home terraces use
  the existing composition algorithm, not another generated layout.
- `review-*.png`: final assets at small UI sizes; these are art reviews, not
  Unity camera captures.
- `audio-provenance.json`: six original, synthesized release/evolution cues.
  Signal checks passed; subjective listening remains with the Unity handoff.
- `original-effectiveness.json`: the original 100 directed matchup cells.
- `element-authoring-plan.json`: exact old/new saved fields and three camp rows
  copied from the saved template, consumed by
  `Aevareth.Editor.LandDragonicMythicElementAuthoring.ApplyBatch`.

Run `python tools/artwork/land-dragonic-mythic/check_phase2.py` from the project
root for read-only source checks and a plan simulation. It does not write Assets
and does not replace Unity validation.

`prepare_art.py` normalizes only these reviewed raw inputs and creates metadata
from the corresponding existing siblings. The existing Home preparation script
accepts `--keys terra dragonic mythic`; do not run an all-element rewrite.
`build_binding_plan.py` is a one-time preparation command against the original
saved owners. Do not regenerate its random camp object IDs or replay it after
authoring. Keep the reviewed plan as the preservation baseline.

The Editor operation refuses unexpected owner fields, GUIDs or artifact hashes
before writing. Deliberate later art/owner revisions require a reviewed update
to the affected plan entries, rather than bypassing that preflight. Source,
EditMode, PlayMode, graphics previews, listening and device evidence are separate.
