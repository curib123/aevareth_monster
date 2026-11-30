# Beginner tutorial coverage

The beginner path is split into short, milestone-owned lessons so a player is not
interrupted by a tutorial before the relevant system exists.

| Milestone | Lesson | Presentation | Repeat policy |
| --- | --- | --- | --- |
| Onboarding complete | Home sanctuary, rest, Codex, inventory, shop and adventure navigation | Authored Home sequence | Saved `HomeTutorial` status; Settings > Help may replay it session-only |
| First battle | Skills, effectiveness, stats, victory rewards and battle flow | Authored Battle sequence | Saved `BattleTutorial` status and step |
| First legal capture | Prism use and capture flow | Capture branch of the Battle sequence | Saved `CaptureTutorial` status; the first owed capture is guaranteed legal |
| First relevant item | Heal, recovery, attack or other contextual item behavior | Battle item cue | One saved bit per item behavior |
| Second owned monster | Equip, remove, re-equip, switch active lead and remove from the active team | Shared Home/Codex controls and the authored management sequence | Saved `MonsterManagementTutorial`; starts only when ownership exceeds one |
| First committed level-up | EXP, stat growth, manual stat points and newly learned skills | Post-battle progression sequence plus the level-up explanation | Saved `LevelUpTutorial`; waits for a real committed level-up and runs once |

The two progression lessons are intentionally conditional: an established or
prebuilt-complete profile is not forced into newly added tutorials, and an owed
lesson resumes from its saved step after a scene change. Runtime presenters only
bind and animate the authored scene/prefab controls; they do not construct a new
screen tree during play.

## Audit result

The core beginner systems are covered by the existing Home and Battle lessons,
the contextual item lessons, and the two milestone lessons above. No new
mechanics or save-format changes are needed beyond the versioned lesson status
and step fields. Evolution remains explained by the existing progression
presentation rather than introducing a separate interruptive tutorial.

## One-time guides (2026-11-30)

Every guide is shown once. A lesson that has started (a step is saved) but not finished is retired as skipped instead of
resuming: at app launch for all lessons (`AppRoot.Awake`), and at the start of each battle for the battle and capture lessons
(`BattleTutorialController.Run`), so a retreat or defeat ends the guide. Lessons that never started stay owed, item cues were
already one saved bit each, and Settings > Help > Replay Home Tutorial stays as a deliberate, session-only player action.
`BattleLessonPersistenceTests` covers the rule.
