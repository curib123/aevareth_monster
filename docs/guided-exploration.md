# Guided portrait exploration

> **Current design, 2026-10-27.** Exploration now uses a closer guided camera centered
> on the adventurer, with a small forward look-ahead rather than automatically zooming
> out to fit every neighboring node. The **GO NEXT** / **CONTINUE** button directly
> triggers the same existing checked node-travel or event action as tapping a marker.
> Only the current and adjacent stops appear in the immediate exploration view, and
> captions emphasize the current and next destination. Touch targets, marker rings
> and portraits use consistent sizes. Distant or side paths stay present in the
> underlying saved graph: quests, story flags, encounters, achievements, map IDs,
> node IDs, authored routes and player progress are not rewritten.
>
> The adjustments are committed in source and backed by updated EditMode/PlayMode
> assertions, but Unity test runs and physical Android tap/safe-area review are
> **not yet verified for this revision**. Earlier verification records below apply
> to the preceding camera behavior, not this update.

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
