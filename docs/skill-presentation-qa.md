# Historical skill presentation QA evidence

The cast visuals documented below were removed on 2026-11-03. This record is historical and does not describe the current build; see [Battle skills](battle-skills.md) for the retained gameplay rules.

Captured: 2026-11-02 using Unity 6000.5.6f1 in this checkout.

All 120 skills remain **open for full production QA**. This table records automated evidence; it does not certify artistic quality, complete audiovisual synchronization, individual interactive battle playtests, original sound design, or Android performance.

The state check executes each skill with a constructed battle state in EditMode. The frame check samples each authored prefab in PlayMode, including contact timing and reset. Four still images per skill were captured from the saved battle scene; this is not a real-time video or a manual playtest. The particle sample is the peak live particle count in the desktop headless test, and CPU microseconds are the average for 100 warmed samples in that test, not frame time or Android device measurements.

Automated results: 536/536 selected EditMode tests, 22/22 selected PlayMode tests, and 480/480 saved-prefab still captures. XML and PNG evidence resides under `Logs/SkillPolish/` on this workstation.

All 120 source textures are reachable from the battle catalog. Mipmaps and Read/Write are disabled; Android format overrides are not set. Base-level source-size estimates if all are resident: 720 MiB RGBA32, 180 MiB ETC2 RGBA8, or 45 MiB ASTC 8x8. These are format scenarios rather than measured resident memory. No Android device was attached.

Representative Air, Light, and Water impact captures show that pale effects can lose contrast against bright arena backgrounds; those skills need further visual refinement and review.

Original skill-specific SFX remain outstanding. Both selected ElevenLabs accounts reported generation busy; no generated files were delivered. Per-skill listening, real-device memory/frame profiling, full battle scenarios, interrupted/multi-hit variants, and full cinematic quality review remain required.

| Element | Skill ID | Kind | State check | Frame check | Still phases | Peak particles | Sample ?s |
| --- | --- | --- | --- | --- | --- | ---: | ---: |
| Land | `grass-leaf-dart` | Ranged | Pass | Pass | 4 | 76 | 342.67 |
| Land | `grass-vine-lash` | Direct | Pass | Pass | 4 | 92 | 419.51 |
| Land | `grass-grove-focus` | Buff | Pass | Pass | 4 | 92 | 446.64 |
| Land | `grass-root-aegis` | Shield | Pass | Pass | 4 | 100 | 474.60 |
| Land | `grass-thornbind` | Debuff | Pass | Pass | 4 | 76 | 290.58 |
| Land | `grass-verdant-surge` | Ranged | Pass | Pass | 4 | 120 | 327.46 |
| Land | `grass-seed-lance` | Ranged | Pass | Pass | 4 | 76 | 267.03 |
| Land | `grass-bramble-feast` | Direct | Pass | Pass | 4 | 92 | 353.75 |
| Land | `grass-earthguard` | Buff | Pass | Pass | 4 | 92 | 351.47 |
| Land | `grass-cleansing-grove` | Shield | Pass | Pass | 4 | 100 | 394.64 |
| Land | `grass-eroding-roots` | Debuff | Pass | Pass | 4 | 76 | 364.08 |
| Land | `grass-worldroot-rupture` | Ranged | Pass | Pass | 4 | 120 | 519.89 |
| Water | `water-bubble-shot` | Ranged | Pass | Pass | 4 | 76 | 239.88 |
| Water | `water-aqua-slash` | Direct | Pass | Pass | 4 | 92 | 307.75 |
| Water | `water-tide-focus` | Buff | Pass | Pass | 4 | 92 | 302.04 |
| Water | `water-aqua-wall` | Shield | Pass | Pass | 4 | 100 | 359.29 |
| Water | `water-undertow` | Debuff | Pass | Pass | 4 | 76 | 313.48 |
| Water | `water-tidal-wave` | Ranged | Pass | Pass | 4 | 120 | 396.63 |
| Water | `water-pressure-needle` | Ranged | Pass | Pass | 4 | 76 | 405.49 |
| Water | `water-leeching-current` | Direct | Pass | Pass | 4 | 92 | 365.59 |
| Water | `water-deepwater-guard` | Buff | Pass | Pass | 4 | 92 | 392.22 |
| Water | `water-purifying-tide` | Shield | Pass | Pass | 4 | 100 | 354.05 |
| Water | `water-eroding-rain` | Debuff | Pass | Pass | 4 | 76 | 364.70 |
| Water | `water-abyssal-rupture` | Ranged | Pass | Pass | 4 | 120 | 432.33 |
| Fire | `fire-ember-shot` | Ranged | Pass | Pass | 4 | 76 | 280.98 |
| Fire | `fire-blazing-claw` | Direct | Pass | Pass | 4 | 92 | 349.83 |
| Fire | `fire-kindle` | Buff | Pass | Pass | 4 | 92 | 334.41 |
| Fire | `fire-flame-ward` | Shield | Pass | Pass | 4 | 100 | 466.79 |
| Fire | `fire-scorch` | Debuff | Pass | Pass | 4 | 76 | 277.71 |
| Fire | `fire-inferno-wave` | Ranged | Pass | Pass | 4 | 120 | 302.99 |
| Fire | `fire-cinder-lance` | Ranged | Pass | Pass | 4 | 76 | 329.91 |
| Fire | `fire-phoenix-fang` | Direct | Pass | Pass | 4 | 92 | 369.37 |
| Fire | `fire-furnace-focus` | Buff | Pass | Pass | 4 | 92 | 425.18 |
| Fire | `fire-ash-renewal` | Shield | Pass | Pass | 4 | 100 | 344.97 |
| Fire | `fire-molten-armor` | Debuff | Pass | Pass | 4 | 76 | 273.59 |
| Fire | `fire-caldera-rupture` | Ranged | Pass | Pass | 4 | 120 | 346.98 |
| Air | `air-gale-dart` | Ranged | Pass | Pass | 4 | 76 | 317.10 |
| Air | `air-sky-talon` | Direct | Pass | Pass | 4 | 92 | 443.56 |
| Air | `air-tailwind` | Buff | Pass | Pass | 4 | 92 | 336.77 |
| Air | `air-wind-veil` | Shield | Pass | Pass | 4 | 100 | 573.59 |
| Air | `air-vacuum-bind` | Debuff | Pass | Pass | 4 | 76 | 246.28 |
| Air | `air-tempest-spiral` | Ranged | Pass | Pass | 4 | 120 | 368.69 |
| Air | `air-vacuum-needle` | Ranged | Pass | Pass | 4 | 76 | 270.31 |
| Air | `air-siphon-talon` | Direct | Pass | Pass | 4 | 92 | 322.13 |
| Air | `air-cloudguard` | Buff | Pass | Pass | 4 | 92 | 335.89 |
| Air | `air-clear-skies` | Shield | Pass | Pass | 4 | 100 | 344.86 |
| Air | `air-shearing-gust` | Debuff | Pass | Pass | 4 | 76 | 355.95 |
| Air | `air-heavens-divide` | Ranged | Pass | Pass | 4 | 120 | 392.03 |
| Electric | `electric-spark-bolt` | Ranged | Pass | Pass | 4 | 76 | 281.99 |
| Electric | `electric-thunder-claw` | Direct | Pass | Pass | 4 | 92 | 336.03 |
| Electric | `electric-overcharge` | Buff | Pass | Pass | 4 | 92 | 334.00 |
| Electric | `electric-static-barrier` | Shield | Pass | Pass | 4 | 100 | 369.84 |
| Electric | `electric-voltage-drain` | Debuff | Pass | Pass | 4 | 76 | 262.51 |
| Electric | `electric-storm-lance` | Ranged | Pass | Pass | 4 | 120 | 367.20 |
| Electric | `electric-arc-needle` | Ranged | Pass | Pass | 4 | 76 | 280.37 |
| Electric | `electric-battery-bite` | Direct | Pass | Pass | 4 | 92 | 380.67 |
| Electric | `electric-circuit-guard` | Buff | Pass | Pass | 4 | 92 | 326.56 |
| Electric | `electric-grounding-ward` | Shield | Pass | Pass | 4 | 100 | 426.98 |
| Electric | `electric-ion-corrosion` | Debuff | Pass | Pass | 4 | 76 | 327.40 |
| Electric | `electric-thunderbreak` | Ranged | Pass | Pass | 4 | 120 | 379.50 |
| Ice | `ice-frost-shard` | Ranged | Pass | Pass | 4 | 76 | 242.92 |
| Ice | `ice-glacier-fang` | Direct | Pass | Pass | 4 | 92 | 326.93 |
| Ice | `ice-rime-guard` | Buff | Pass | Pass | 4 | 92 | 356.53 |
| Ice | `ice-ice-shield` | Shield | Pass | Pass | 4 | 100 | 357.76 |
| Ice | `ice-cold-snap` | Debuff | Pass | Pass | 4 | 76 | 270.83 |
| Ice | `ice-frost-destruction` | Ranged | Pass | Pass | 4 | 120 | 340.32 |
| Ice | `ice-permafrost-lance` | Ranged | Pass | Pass | 4 | 76 | 284.93 |
| Ice | `ice-rime-leech` | Direct | Pass | Pass | 4 | 92 | 327.07 |
| Ice | `ice-crystal-focus` | Buff | Pass | Pass | 4 | 92 | 310.56 |
| Ice | `ice-thawing-ward` | Shield | Pass | Pass | 4 | 100 | 339.58 |
| Ice | `ice-brittle-armor` | Debuff | Pass | Pass | 4 | 76 | 359.84 |
| Ice | `ice-glacial-rupture` | Ranged | Pass | Pass | 4 | 120 | 410.02 |
| Light | `light-radiant-ray` | Ranged | Pass | Pass | 4 | 76 | 244.12 |
| Light | `light-dawn-strike` | Direct | Pass | Pass | 4 | 92 | 298.59 |
| Light | `light-beacon-focus` | Buff | Pass | Pass | 4 | 92 | 308.28 |
| Light | `light-halo-shield` | Shield | Pass | Pass | 4 | 100 | 354.89 |
| Light | `light-dazzle` | Debuff | Pass | Pass | 4 | 76 | 253.42 |
| Light | `light-solar-chorus` | Ranged | Pass | Pass | 4 | 120 | 368.24 |
| Light | `light-prismatic-needle` | Ranged | Pass | Pass | 4 | 76 | 307.93 |
| Light | `light-dawn-renewal` | Direct | Pass | Pass | 4 | 92 | 308.03 |
| Light | `light-sunward-guard` | Buff | Pass | Pass | 4 | 92 | 342.95 |
| Light | `light-purifying-halo` | Shield | Pass | Pass | 4 | 100 | 351.61 |
| Light | `light-revealing-ray` | Debuff | Pass | Pass | 4 | 76 | 302.71 |
| Light | `light-daybreak-judgment` | Ranged | Pass | Pass | 4 | 120 | 414.37 |
| Dark | `dark-dark-sphere` | Ranged | Pass | Pass | 4 | 76 | 233.51 |
| Dark | `dark-night-slash` | Direct | Pass | Pass | 4 | 92 | 283.20 |
| Dark | `dark-umbral-focus` | Buff | Pass | Pass | 4 | 92 | 332.27 |
| Dark | `dark-night-mantle` | Shield | Pass | Pass | 4 | 100 | 401.46 |
| Dark | `dark-dread-mark` | Debuff | Pass | Pass | 4 | 76 | 283.64 |
| Dark | `dark-eclipse-collapse` | Ranged | Pass | Pass | 4 | 120 | 364.15 |
| Dark | `dark-shadow-needle` | Ranged | Pass | Pass | 4 | 76 | 267.64 |
| Dark | `dark-night-feast` | Direct | Pass | Pass | 4 | 92 | 359.56 |
| Dark | `dark-veiled-guard` | Buff | Pass | Pass | 4 | 92 | 386.42 |
| Dark | `dark-void-cleansing` | Shield | Pass | Pass | 4 | 100 | 396.10 |
| Dark | `dark-hollow-armor` | Debuff | Pass | Pass | 4 | 76 | 296.22 |
| Dark | `dark-oblivion-rupture` | Ranged | Pass | Pass | 4 | 120 | 388.56 |
| Poison | `poison-venom-dart` | Ranged | Pass | Pass | 4 | 76 | 294.43 |
| Poison | `poison-toxic-fang` | Direct | Pass | Pass | 4 | 92 | 308.71 |
| Poison | `poison-fungal-guard` | Buff | Pass | Pass | 4 | 92 | 362.18 |
| Poison | `poison-spore-shield` | Shield | Pass | Pass | 4 | 100 | 500.14 |
| Poison | `poison-virulent-bloom` | Debuff | Pass | Pass | 4 | 76 | 296.92 |
| Poison | `poison-miasma-burst` | Ranged | Pass | Pass | 4 | 120 | 382.55 |
| Poison | `poison-caustic-needle` | Ranged | Pass | Pass | 4 | 76 | 524.58 |
| Poison | `poison-parasitic-fang` | Direct | Pass | Pass | 4 | 92 | 390.14 |
| Poison | `poison-venom-focus` | Buff | Pass | Pass | 4 | 92 | 345.17 |
| Poison | `poison-antidote-ward` | Shield | Pass | Pass | 4 | 100 | 402.54 |
| Poison | `poison-corrosive-bloom` | Debuff | Pass | Pass | 4 | 76 | 264.55 |
| Poison | `poison-plague-rupture` | Ranged | Pass | Pass | 4 | 120 | 442.89 |
| Psychic | `psychic-mind-bolt` | Ranged | Pass | Pass | 4 | 76 | 243.04 |
| Psychic | `psychic-astral-palm` | Direct | Pass | Pass | 4 | 92 | 376.29 |
| Psychic | `psychic-clairvoyance` | Buff | Pass | Pass | 4 | 92 | 372.39 |
| Psychic | `psychic-psycho-shield` | Shield | Pass | Pass | 4 | 100 | 413.99 |
| Psychic | `psychic-mind-fracture` | Debuff | Pass | Pass | 4 | 76 | 344.89 |
| Psychic | `psychic-astral-singularity` | Ranged | Pass | Pass | 4 | 120 | 400.32 |
| Psychic | `psychic-thought-needle` | Ranged | Pass | Pass | 4 | 76 | 342.94 |
| Psychic | `psychic-essence-palm` | Direct | Pass | Pass | 4 | 92 | 416.35 |
| Psychic | `psychic-mindguard` | Buff | Pass | Pass | 4 | 92 | 337.73 |
| Psychic | `psychic-lucid-ward` | Shield | Pass | Pass | 4 | 100 | 404.87 |
| Psychic | `psychic-fractured-armor` | Debuff | Pass | Pass | 4 | 76 | 279.87 |
| Psychic | `psychic-reality-break` | Ranged | Pass | Pass | 4 | 120 | 370.74 |
