# Guided portrait exploration

Current nine-phase delivery and verification: [UI refinement record](ui-refinement.md).

**Current implementation, 2026-10-28.** The field has a quest panel at the top and
one Continue, Talk or Open action at the bottom. Continue travels through the
existing checked movement command and dispatches the canon arrival event.
Guidance follows the first unfinished `MainActivityIds` entry in
the session's bound catalog. It resolves required keeper trials, the saved witness
choice, missing evidence and original road gates before recommending a later
event. `WorldSession` also rejects resolving a later main activity out of order.
Reading directions never grants completion, rewards or a different saved choice.

The same guide covers all ten realms, repeat visits to their passages, the Lanterns
return journey and the final Concord homecoming. Continue returns Home when the
existing story milestones call for it. World/node IDs, enum values, save schemas,
authored positions and paths, battle rules and all monster production content remain
unchanged. The expanded acts and optional investigations retain their original
identities and earned evidence; this does not shorten their saved completion lists.

The quest panel opens the Journal. Its Side quests tab provides guided Visits to
optional NPCs, camps, trainers, chests and replayable habitats, including habitats
on the original story route. Selecting a visit changes only a transient UI target;
movement, interactions and saves still use `WorldSession`. Unfinished camps or NPC
interactions along the path still wait for Talk. A depleted habitat first requires
leaving its landing; normal arrival clears depletion before the return encounter.
The Journal also retains Home and World Map navigation. Opening World Map cancels
the pending optional visit and restores canon guidance on return. The superseded Nearby
popup, its input ownership and branch display state have been removed.

Non-canon conversations wait for Talk; chests wait for Open. A wild presentation
lasts 2.5 seconds before entering battle, with no Battle or Maybe Later controls.
Fainted admission offers a focused Return Home action. Canon activities use the
first eligible correct authored choice through a single Continue action. Existing
saved alternatives keep their required evidence and eligible resolution.
Plain empty landings save their completion without awarding node coins; activity
rewards and existing saved balances retain their separate authority.

Map area increases by world index while retaining each painting's aspect ratio
and every authored node/path coordinate. The existing camera and chibi movement
use that field size. No new map manager or save schema is involved.

Every world uses the editable
`Resources/Aevareth/UI/ExplorationNodeStyle.asset` configuration. Its defaults are
160×160 landing roots, 176×176 touch targets, 28-point captions and 24-point state
labels. Story, dialogue, battle, treasure, camp, guardian and passage events have
distinct native icons. The transparent graphic on the Button owns the complete
touch target; sibling rings, portraits and captions cannot intercept input.
Only the NEXT halo pulses, and Reduced Motion keeps it static. Long colon-separated
titles retain their distinguishing action suffix; full authored text remains in
the catalog, story details and Journal.

`AdventureFieldCamera` keeps editable Inspector defaults of 1.32× guided zoom,
0.24-second easing and 100 terrain units of look-ahead. Distant destinations never
force zoom-out. Avatar bounds remain clear during easing; boundary framing prefers
painted terrain whenever the avatar still fits safely. Camera clearance derives
from the actual quest/action overlays. The location strip is hidden while idle
and expands from measured title/message height for readable feedback. Modal pause
retains framing and resumes without resetting the journey.

Non-puzzle conversations open with a short introduction and offer **Read full
story**. Puzzle questions and evidence remain complete. Accepted choices show their
response without repeating the introduction, while completion and rewards still
use the original atomic transaction. The saved four-page tutorial introduces the
Continue and Journal Visits before battle controls; the first encounter explains those
controls. Existing character, starter and completed onboarding checkpoints remain
authoritative.

Historical verification at source commit `855634a`: **1,529/1,529 EditMode** and **79/79 tooling**
checks pass. Two guide-driven ten-world traversals cover both witness choices;
battle victories are supplied in those routing fixtures, not balance-certified.
Fourteen actual Unity field renders cover every realm at 360×640, with additional
1080×1920 and 1080×2400 frames. Each checks framing and a minimum 44-point logical
touch width. Raw receipts and captures are under
`Logs/LinearExploration/2026-10-27/`. The preservation baseline contains 4,506 files,
including all 1,278 canonical monster files and 2,599 original metadata files.

That October 27 task ran directly in the requested folder on `main`, with no project copy,
worktree or source-scene builder. Batch tests temporarily use the disposable
`CodexValidation/AevarethExplorationValidated` identity and restore the original
settings after exit. Original scene/data/art/metadata hashes remain checked.
The complete installed Editor is `6000.5.6f1-x86_64`; the sibling installation lacks
its Package Manager executable. No new APK/release build, physical Android touch or
cutout test, device performance result or human campaign-duration claim is made.

The earlier presentation revision and preview links below are historical.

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
