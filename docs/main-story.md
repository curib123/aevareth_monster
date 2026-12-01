# GodMon — The Awakening of the Divine

The gods created Aevareth and its elemental realms. Divine monsters embody their power, while Wild monsters make their homes throughout the realms. When the passages awaken, the player and their first companion set out to explore, battle, and discover what is drawing the elements together.

| Chapters | Story told through play |
| --- | --- |
| 1–5 | Learn to battle and meet Wild companions in the first elemental realms. |
| 6–10 | Train companions and encounter unfamiliar elements and forms. |
| 11–16 | Follow local traces of the Divine without revealing hidden encounters. |
| 17–22 | See elemental powers combine in ancient habitats and their guardians. |
| 23 | The Psionic Crystal Nexus channels power from across Aevareth. |
| 24 | Eclipse Eternum's final convergence opens Origin Realm. |
| 25 | Origin connects the realms for Endless Adventure. |

Edit `godmon/chapter/<world-id>` conversations in the existing `StoryDialogueCatalog.asset`. Each chapter carries one local line in its existing first boss invitation. Keep the line grounded in something players see or fight in that course. The Trail Guide in Verdant Reach and the existing battle, discovery, and Atlas screens provide context through player interactions.

The same catalog owns the short `godmon/guide/<lesson-id>` conversations. The first-boss lesson uses the current main objective check, and the Atlas lesson follows the saved first unlock reveal. Divine guidance appears when an actual Divine capture opportunity is offered. First entry into the interconnected adventure enables the Origin welcome and the specific Atlas, habitat, trainer, and Champion guides. Existing dialogue buttons acknowledge or skip those lessons without awarding items or opening progression gates.

`RealmAdventureCatalog.Worlds` supplies chapter order. Saved map IDs and boss bindings link story beats to the [campaign progression and travel rules](world-progression.md). The earlier Concord and Falling Star activities remain archived for compatibility.

Every saved course HUD binds its current objective beneath the world name, including the boss task after the required hunt.
`Tools/Aevareth/Platformer/Restore Course Objectives` restores missing text bindings through a closed batch Editor with
`AEVARETH_TEST_SESSION`, reusing Verdant's authored layout without changing gameplay or saves.
