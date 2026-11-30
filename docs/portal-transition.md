# Portal passage transition

Taking a passage between two worlds used to swap the old course for the new one in a single frame. It now plays a screen transition:
a ring of light blooms from the portal, spreads into a luminous vortex in the destination world's element colour, and covers the
screen; the courses swap behind it; the vortex then unwinds from where the player lands and reveals the new world. The existing
`sfx_world_portal` cue plays when the transition starts.

## Flow (`WorldMapScreen.Platformer.cs`)

1. `TryUsePlatformerPassage` validates the passage as before, then `BeginPortalTransition` starts the vortex over the portal artwork
   (`PlatformerStoryPoint.FocusPosition` through the course camera).
2. `TravelThroughPassage` keeps loading the destination course while the vortex closes, then waits for
   `PortalTransitionPresenter.IsCovered`. Only then does it commit the journey (`TryUsePortal`) and swap courses, so the swap and the
   save are never seen and nothing is saved while the vortex is still closing.
3. `EndPortalTransition(true)` starts the unwinding from the player's screen position in the new course. Every early exit
   (the player left, a modal opened, the landing could not be restored, the save failed) calls `EndPortalTransition(false)`, which
   recedes the vortex where the portal was instead of stranding a covered screen. `CancelWorldSelectionTravel` and `OnDestroy` remove
   it immediately, and the presenter opens by itself after 20 seconds if nobody reveals it.
4. The closing cover blocks touches; the unwinding overlay does not, so the player can act as soon as the world shows.

## Presentation

- `PortalVortexGraphic` is one `MaskableGraphic` mesh (vertex colours only, no texture, one draw call): a glowing core, a vivid
  body that deepens towards the corners, a thin white-gold rim with a soft bloom, five spiral arms, an echo ring and 36 drifting
  sparkles. The palette comes from the element colour in HSV (deep, vivid, pale tint). Closing fills the circle; opening fills
  everything outside it. Both read the veil colour from the same field, so the last frame of the bloom and the first frame of the
  unwinding are the same picture, and a hole that has just begun to open is still filled.
- `PortalTransitionPresenter` owns timing (close 0.55 s, open 0.75 s, a quick recede on cancel), spin and the centre glide. All of it is
  tuned in the Inspector of `Resources/Aevareth/UI/PortalTransition.prefab`, an Overlay canvas at sorting order 31500: above the
  arrival card (31000), the tutorial arrow and the skip dialog, below the loading screen (32000).
- Reduced motion replaces the swirl with a 0.2 s cross-fade to the veil colour; reduced flash keeps the sparkles steady.
- The prefab is created by `Tools/Aevareth/Platformer/Author Portal Transition` (`PortalTransitionAuthoring.Author`; batch:
  `-executeMethod Aevareth.Editor.PortalTransitionAuthoring.Author`). It never overwrites an existing prefab.

## Verification

- `PortalTransitionTests` (EditMode): the closing mesh starts empty and ends fully opaque from any portal position, the opening mesh
  starts fully opaque and ends empty, midway each phase covers only its own side of the circle, non-finite input is cleaned, the mesh
  stays small, and the saved prefab is an Overlay above the arrival card with its bindings and a raycaster.
- `PortalTransitionPlayTests` (PlayMode): cover, wait, reveal and self-removal; cancel; the 20 s safety net; replacing a running
  transition; reduced motion; touches pass once the overlay opens.
- `AdventureFlowTests.PassageBloomsAPortalOverTheOldCourseSwapsBehindItAndUnwindsOnTheNewOne` drives a real passage: the vortex appears
  at once, the course changes only after `IsCovered`, the save file is unchanged until then, and the overlay removes itself.
- Opt-in camera previews (`PortalTransitionCaptureTests`, `AEVARETH_PORTAL_CAPTURE_DIR`, run with graphics) render eleven frames per
  element over a colourful backdrop. Water, Fire and Grass were reviewed in a batch Editor at 360 by 640.

Not verified: a physical Android device (frame pacing of the per-frame mesh rebuild on a phone), and the first-visit arrival card
overlapping the end of the unwinding in a real play-through.
