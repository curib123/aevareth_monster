> **Retired (2026-11-23).** No main story is authored now; see [main-story.md](main-story.md).
>
> **Superseded for the main story (2026-11-13).** The ten worlds now tell [Aevareth: The Falling Star](main-story.md): seven steps
> each, with every event in the walking course. The 29 to 56 stops described below remain in the catalog as retired, optional content so
> that every earlier id, flag and saved choice stays valid. The arrow and portrait-framing sections still apply.

# Simple anime story, guidance arrow and portrait framing

This records the 2026-11-12 pass that simplified the main story of all ten worlds, gave every world the same direction
arrow, and framed dialogue portraits from their visible art. It reuses only existing characters, monsters, sprites, icons,
audio and prefabs. No art, audio, model or character was created, generated or imported.

## What the player meets

Each world is told in about 29 to 56 short stops (the existing main activities), two trainer battles per act, camps and a few
original locations. Every stop is one tap-to-advance conversation of one to three short turns, and every stop names one objective of 3
to 10 words ("Fix the lookout lanterns"). The HUD shows only that objective; the Journal is optional.

| World | Story | Keeper | Acts (existing act ids) |
| --- | --- | --- | --- |
| Verdant Reach | The Fading Forest | Lira | lookout lanterns, muddy willow pond, Hollow Heart |
| Tideglass Coast | The Lost Beacon | Mira | stuck rescue crates, gasping reef stair, wreck lamp |
| Emberfall Peaks | The Dying Flame | Kael | stuffy mine refuge, coal cradle, shared chimney |
| Zephyr Heights | The Broken Sky Bridges | Sora | bridge anchor, weather bells, garden ramp |
| Stormforge Reach | The Silent Storm | Iona | dim commons lamps, stalled tram, little machine |
| Frostveil Expanse | The Frozen Promise | Eira | shelter signs, fjord sled, blue chamber lantern |
| Dawnspire Sanctuary | The Fading Sanctuary | Avel | old gate promise, garden water, council notice |
| Umbral Hollow | The Forgotten Voices | Nyra | watch book, choir echo, hidden refuge door |
| Venomfen Marsh | The Poisoned Spring | Tavi | clinic water, old drain, stilt village |
| Astral Reverie | The Broken Concord | Selene | ten vows, quiet room, open seat |

World ids, activity ids, flags, rewards, quest order, chapter order, guardians and save formats are unchanged. Each world still has
the same stops in the same order; only the words, speakers and objectives changed. Every act follows the same friendly shape: meet
someone in trouble, find a clue, choose whom to help, fix it, battle, hear a wrong accusation, help, make it last, battle,
celebrate. Champions, hidden guardians and the Battle Tower keep their earlier wording. The optional side quests are retired (see below).

## Editing the story

Scripts live in `Assets/_Aevareth_Monster_Realm/Editor/Content/SimpleStory/<world>.story.txt`. One line per stop:

`key | speaker | objective | prompt turns | response turns` with turns separated by ` // ` and an optional `X> ` prefix to change speaker.

Keys: `main-1` to `main-5`, `ra`/`rb` (route witnesses), `a1.witness` through `a3.conclusion`, `node.<id>` or
`node.<id>#<phase>` for original locations, and `trial.a1.a` for battle introductions. Extra act steps (`extension-n`) come from a
shared pool of nine friendly lines filled with each act's `helper aN` and `thing aN`. Speakers must be declared as existing
characters. To apply: close the Editor and run `Tools/Aevareth/Story/Apply Simple Anime Story` in a clean batch Editor with an
explicit `AEVARETH_TEST_SESSION`. The tool refuses to run if identifiers, flags, rewards or order would change (it compares a
structural signature of each world story before and after).

Rules enforced by `SimpleAnimeStoryTests`: only existing characters speak, objectives are 3 to 10 words, one to three turns, at most
26 words per turn and 55 per conversation, no hard words (mechanism, evidence, ledger, hearing ...), camps are one short line, and
the saved catalog lines equal the saved activity text.

## Arrow

`PlatformerQuestGuide` now exists in all ten courses (nine had none). It reuses the existing medallion and arrow sprites with a
cream and bronze palette. `PlatformerRoutePlanner` reads each course's own solid platforms and ladders and searches a short route,
so the arrow points left, right, up or down at the next useful spot and follows reversals, falls and respawns because it plans again
from where the avatar stands. Arrival rests the arrow and breathes the medallion. The target is always the active objective's next
location from `ExplorationGuidance.NextStep`; walking right or left never changes it. No automatic walking exists.

## Portraits

`DialoguePortraitLayout` (one serialized asset, bound to the saved dialogue prefab) records where each portrait's visible art sits.
`StoryDialogueView` scales it uniformly from that, centres it, keeps side margins in the safe area and rests it on the panel.
Re-run `Tools/Aevareth/Story/Measure Dialogue Portraits And Release Borrowed Art` when portraits are added. Rowan and Neri showed the
playable Wanderer and Wayfarer illustrations; they now use the portraitless presentation.

## Side quests

The 45 optional side-quest investigations (three steps each) are out of play. `RealmQuest.Retired` is set by
`Tools/Aevareth/Story/Retire Side Quests` after a check that no identifier, flag or reward changes. Retired activities never open, are
never guided to and are not listed in the Journal. Their road nodes stay unlocked and walkable with no event, because the quest
chains sit on the main road between other locations. All ids, flags, nodes and saved progress are unchanged, and the ten
hidden-guardian investigations stay in play because they lead to monster captures.

## Limits

- The portrait art itself is cropped: world portraits are edge-to-edge cards. Layout cannot restore art that is not in the file.
- Nothing was listened to or played on a device; see the verification notes in the commit history for what was run.
