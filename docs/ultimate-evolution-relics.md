# Ultimate evolution relics

Stage 1 is the basic form, levels 10 and 20 unlock Stages 2 and 3, and level 40 unlocks Stage 4 (Final). Level 80 retains its historical training-point bonus but no longer evolves a monster. New wild spawns roll stages 1–4; authored guardian opponents retain their special form. An owned Stage 4 companion with Stage 5 art can consume one matching relic from Inventory. The existing commerce receipt saves item consumption and the Stage 5 form anchor together, rejects wrong relics, repeat consumption, unowned targets and unfinished growth reveals. Old earned fifth forms and old explicit battle checkpoints are grandfathered.

The existing item catalog offers 24 world-specific relics for an initial configurable 500 coins each. Single-element families use their own element relic; Hybrid families must explicitly author MonsterDefinition.UltimateRelicId from the six fusion-world IDs. There are no invented Hybrid encounter pools. Origin Realm has no separate relic. The 24 authored icons initially reference existing prism art; replace those references with the supplied PNG assets through the local Git LFS checkout before merging. This branch does not contain the new Dark family PNGs or custom relic artwork. Use the accompanying local replacement pack for those.

| World | Item ID | Display name |
|---|---|---|
| verdant-reach | `evolution-relic-verdant-reach` | Verdant Heartseed |
| terra-crown-badlands | `evolution-relic-terra-crown-badlands` | Terra Geode |
| tideglass-coast | `evolution-relic-tideglass-coast` | Tidal Pearl |
| emberfall-peaks | `evolution-relic-emberfall-peaks` | Emberheart |
| zephyr-heights | `evolution-relic-zephyr-heights` | Zephyr Plume |
| cedarheart-grove | `evolution-relic-cedarheart-grove` | Cedarheart Amber |
| frostveil-expanse | `evolution-relic-frostveil-expanse` | Frostveil Crystal |
| stormforge-reach | `evolution-relic-stormforge-reach` | Stormforge Core |
| venomfen-marsh | `evolution-relic-venomfen-marsh` | Venomfen Essence |
| steelcrest-citadel | `evolution-relic-steelcrest-citadel` | Steelcrest Seal |
| clearpane-terraces | `evolution-relic-clearpane-terraces` | Clearpane Tear |
| sapphire-spires | `evolution-relic-sapphire-spires` | Sapphire Cluster |
| neonvault-sanctum | `evolution-relic-neonvault-sanctum` | Neonvault Circuit |
| dawnspire-sanctuary | `evolution-relic-dawnspire-sanctuary` | Dawnspire Sunseal |
| umbral-hollow | `evolution-relic-umbral-hollow` | Umbral Moonstone |
| astral-reverie | `evolution-relic-astral-reverie` | Astral Orb |
| dragonspire-aerie | `evolution-relic-dragonspire-aerie` | Dragonspire Scale |
| mythveil-gardens | `evolution-relic-mythveil-gardens` | Mythveil Lotus |
| emberfrost-rift | `evolution-relic-emberfrost-rift` | Emberfrost Twin Core |
| prismtide-lagoon | `evolution-relic-prismtide-lagoon` | Prismtide Pearl |
| stormroot-wilds | `evolution-relic-stormroot-wilds` | Stormroot Heart |
| twinfold-confluence | `evolution-relic-twinfold-confluence` | Twinfold Nexus |
| psionic-crystal-nexus | `evolution-relic-psionic-crystal-nexus` | Psionic Crystal Nexus |
| eclipse-eternum | `evolution-relic-eclipse-eternum` | Eclipse Eternum Seal |

Validation: source replacements checked for exact matches, native Unity EditMode/PlayMode and Android validation not run in the connector. Before merging, reconcile tests and fixtures that expected automatic fifth forms, review Codex/Inventory and save migration, run the complete progression, item, battle resume and commerce suites, and validate the imported artwork. No save files or production branch modified.
