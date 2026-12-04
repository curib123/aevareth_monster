# First Wood skill expansion

The first Wood expansion adds a limited-use finisher and a reflecting guard. Acorn Knock and Bough Lever still supply Wood's Rooted sequence. Sapwood Mend remains its defensive recovery. Woven Bark remains the stronger shield for sustained absorption.

| Skill | Rules | Trade-off |
| --- | --- | --- |
| Timberfall | One anchored falling strike at 127% offence. Seven uses. It gains 25% power at or below 28% target HP. The nominal unlock is level 40. | A shield absorbs it. A healthier opponent removes the finisher bonus. Bough Lever has more uses for sustained play. |
| Bark Palisade | A shield worth 16% maximum HP for two absorbed hits. Three uses. It returns 32% of each absorbed hit to the attacker. The nominal unlock is level 35. | Woven Bark absorbs 22% maximum HP across four hits and has four uses. Shield breaking or bypass can limit reflection. |

## Authored presentation

- **Timberfall.** Amber sap gathers around separate strips of bark. The strips lock into one log over the opposing body. Its vertical travel accelerates inside the release-to-contact window. The fall ends at the resolved hit with a runtime bark and fern particle burst. The waiting monster only reacts at contact. Reduced motion holds the cast art near the receiving monster and retains the resolved burst. The charge creak, downward release, woody impact, softened block, and settling cues follow the saved track timings.
- **Bark Palisade.** Fern fibres raise individual bark staves beside the caster. The staves hinge into two open wings, with space around the monster's body. The guard holds with a controlled amber edge, responds to absorption, and folds as it expires. The audio uses a dry fibre charge, two wooden activation contacts, a short reflected snap and a separate expiry cue.

Both use original transparent sixteen-frame atlas sources and separate runes. The saved prefabs use the shared cast clock and mixer. Existing monster sprites, battle framing, card assets and UI remain in their established locations.

Both moves are in the 137-skill roster. All seven published Wood families learn Bark Palisade at level 50 and Timberfall at level 55, the first free authored milestones at or above their targets. The serialized comparison preserved all earlier family unlocks and all 135 baseline combat rule records.

Source preparation passed the generator and gameplay prototype checks. The isolated Unity preparation pass validated both prefabs, including their contact and support bindings. The audio renderer passed both saved scores, with 12 cues and peaks at or below −3.2 dBFS. The release passed 10/10 source groups and 297/297 focused Unity EditMode cases. The tests include the finisher threshold, actual shield absorption, reflected damage, resource spending, late unlocks and saved presentation bindings. Camera evidence is tracked separately from the prefab and audio checks.

Four live graphics-enabled PlayMode cases passed in the Wood arena, one cast of each move from each side. Phase captures confirm arrival before contact and restored poses after recovery. The near-side mixer traces recorded peaks of 0.264 and 0.197 on a full-scale amplitude of 1. Automated evidence from this checkout is under `Logs/SkillSystemRedesign/wood`, including the reviewed camera sheet at `camera-evidence/review.jpg`. Wider arena, accessibility and device verification remain open.
