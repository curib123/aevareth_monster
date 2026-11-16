# Wild habitat expansion

## Intent

Make each elemental exploration course feel inhabited by adding more visible,
replayable capture opportunities while keeping the existing capture, battle,
progression and persistence authorities unchanged.

## Scope

- Keep the existing `roaming-wild-1` through `roaming-wild-4` nodes unchanged.
- Add `roaming-wild-5` through `roaming-wild-8` to each of the ten worlds, then
  add one more authored habitat every two successor worlds (`roaming-wild-9`
  through `roaming-wild-12`) so the widest courses carry the most optional
  wildlife.
- Use the existing five native Common `MonsterDefinition` assets for each world,
  rotating the additional habitats so the fifth native family is represented.
- Author each new node as a saved `PlatformerStoryPoint`, checkpoint, visible
  monster actor and authored discovery branch in the existing course hierarchy.
- Keep new habitats replayable and use the existing world capture resistance,
  reward and encounter flow.

## Non-goals and constraints

- Do not add new monster artwork, monster IDs, random runtime spawners, or a new
  capture system.
- Do not change existing story wild encounters, Legendary refuges, trainers,
  saved identifiers, save formats or existing course geometry.
- Make changes through the explicit batch Editor authoring path with a fresh
  `AEVARETH_TEST_SESSION`; preserve unsaved scenes and real saves.

## Approach

The additive editor authoring path is preferred over runtime/random spawning:
saved nodes already own capture persistence, visibility, checkpoints and actor
artwork. The authoring pass will add only missing habitat IDs, bind their
existing native monster sprites, place them in clear authored exploration gaps,
and remain idempotent on rerun.

## Verification

EditMode coverage requires eight roaming habitats in the first two worlds and
eight to twelve in later worlds, five distinct native Common families across
each habitat set, one saved point per node and valid monster bindings. Focused
native EditMode and PlayMode checks will verify the saved course bindings and
an existing wild capture journey remains functional.
