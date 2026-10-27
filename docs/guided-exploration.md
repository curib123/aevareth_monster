# Guided portrait exploration

> **Linear adventure revision, 2026-10-27.** The normal exploration field now
> presents **only the current landing and one recommended next landing** by default,
> rather than showing all adjacent branch choices. After a current event is completed,
> the **NEARBY / GUIDED** toggle reveals or hides connected adjacent stops, keeping
> healing camps, optional quests and safe backtracking manually reachable. GO NEXT/CONTINUE uses the same
> authoritative checked travel or node-event command as directly tapping the
> golden next landing. A legacy serialized scene's small zoom is raised at
> runtime to at least **1.32x**, with a shorter look-ahead; the camera follows
> the avatar without shrinking to fit distant nodes. Field landing roots and
> click areas have common sizes (160 x 160 and 176 x 176 terrain units), with
> consistent ring/shadow scaling. The concise objective names the next stop;
> the first-time tutorial describes this one-stop-at-a-time flow.
>
> Story guidance uses the chapter's authored **MainActivityIds** ordering to
> prioritize available main-story events even when their nodes are not tagged
> as story nodes. Existing legacy story events are next in priority, followed
> by optional content when no main event is currently reachable. Repeatable
> camps cannot trap GO NEXT in an endless rest loop. The
> Journal opens with **main quests for the currently selected realm** and offers
> the same realm's optional investigations behind a separate Side quests tab.
> Other worlds' quests are viewed when that world is selected.
>
> **Preservation:** all underlying authored map/node IDs, connections,
> story flags, investigations, encounters, guardians, rewards, save data,
> original world art and full quest text remain unchanged. These presentation
> changes do **not** claim to shorten the 30 authored realm acts or remove
> puzzles from the campaign. The simpler default view is not a replacement
> for a full quest-content rewrite.
>
> **Verification status:** changes are committed to main, but new Unity
> EditMode/PlayMode runs, physical Android touch tests, camera visual captures
> and scene-based performance validation have **not** been executed for this
> revision. Previous receipts below describe earlier versions only.

## Historical original guided-camera design

Exploration uses a fixed portrait composition fitted to the display safe area. Tap a gold **NEXT** landing to walk along the existing painted route. The camera fits the adventurer, guide and every legal adjacent branch, including the return path. During travel it follows the adventurer and destination smoothly, adjusting zoom when required and staying still when both fit comfortably.

Exploration rejects touch swipes, mouse dragging and wheel scrolling. The separate WORLD chooser keeps its two-axis atlas swiping. NEXT STOP reveals the guide; current-event actions, journal, companions and WORLD remain available.

| Landing | Meaning |
| --- | --- |
| Gold halo and NEXT label | Recommended event or next connected step; subtle pulse, static with reduced motion |
| Cyan | Current player location |
| Green | Completed location |
| Muted gray | Locked or currently disconnected; cannot accept a visit |

Only the current stop and legal, reciprocally connected neighbors accept taps. Other locations remain in the same permanent terrain, preserving connections and discovery. Existing walking, NPC dialogs, encounters, progression and saved positions remain authoritative. Collection, journal and unlock overlays freeze the camera; closing them resumes any interrupted framing from the same position and zoom.

Near-edge arrivals and guardians use limited vertical camera margins to clear the HUD/footer. Visible captions stay inside the portrait viewport. The world chooser, skill system, all ten world IDs, save schema and all canonical monster production assets are preserved.

Validation evidence: `Logs/ExplorationGuidance/2026-10-22/`. The folder retains the task start date across local midnight. Full EditMode after review corrections: **845/845 passed**, no failures or skips. **103/103 standalone Windows gameplay tests passed**, followed by **16/16 final native navigation checks** after the caption adjustment. All runs exited 0 with no failures/skips. The non-development seven-scene Windows build succeeded with zero errors.

Builders and runtime tests use the isolated `CodexValidation/AevarethExplorationValidated` project identity. The active main scene and actual player saves are preserved. The downloadable preview uses the retained `CodexPreview/AevarethTenRealms` identity. Physical touch devices and performance benchmarks remain untested.

[Download the complete Windows preview](../Builds/Windows/Aevareth-Guided-Exploration-2026-10-23.zip) or [run the executable](../Builds/Windows/2026-10-23-guided-exploration-v1/Aevareth.exe). See [preview verification](windows-preview.md) for the package hash and retained older builds. Native captures: [next stop](../Logs/ExplorationGuidance/2026-10-22/NativeCaptures/guided-next-native.png) and [optional branches](../Logs/ExplorationGuidance/2026-10-22/NativeCaptures/guided-optional-branch-native.png).
