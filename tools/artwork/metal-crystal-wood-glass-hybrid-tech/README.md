# Metal, Crystal, Wood, Glass, Hybrid and Tech production inputs

Second additive element batch after `land-dragonic-mythic/`, using the same procedure. No monster family is admitted
here; encounter pools and native arsenals stay empty until monsters are designed.

| Element | Enum | Asset key | Identity | UI color |
| --- | --- | --- | --- | --- |
| Metal | 13 | `metal` | brushed steel, bronze rivets, hexagonal ingot | `(.66,.71,.78)` |
| Crystal | 14 | `crystal` | sapphire and clear quartz, three faceted points | `(.40,.50,.98)` |
| Wood | 15 | `wood` | cedar timber, growth rings (never Grass leaves) | `(.64,.36,.24)` |
| Glass | 16 | `glass` | sea-glass teardrop in a leaded pane | `(.22,.76,.70)` |
| Hybrid | 17 | `hybrid` | fusion of two elements: interlocking warm/cool halves | `(.90,.28,.42)` |
| Tech | 18 | `tech` | gunmetal chip with violet circuit traces | `(.78,.30,1.0)` |

- `batch.json`: keys, names, first enum value, colors and the Camp Prism row templates consumed by the shared
  `land-dragonic-mythic/build_binding_plan.py <this folder>` and `prepare_art.py <this folder>`.
- `raw/`: every accepted Codex CLI built-in image generation return with its exact prompt (`*.prompt.txt`).
  Skill frames are not generated: `raw/<key>-frame.png` recolors the trim of `skill_frame_terra.png` to the element
  color (hue shift of saturated trim pixels only), because generated frames lost the authored socket alpha.
- `art-provenance.json`, `audio-provenance.json`: delivered assets, hashes and preparation.
- `worlds/<id>/`: measured `layout.json` and exact prompts for the six empty Atlas worlds.

Cues come from `python tools/audio/prism-summon-sleep.py --elements Metal Crystal Wood Glass Hybrid Tech` (synthesized,
not subjectively auditioned). Home terraces come from `tools/ui-art/build_home_element_terraces.py --keys ...`.
