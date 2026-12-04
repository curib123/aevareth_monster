# Water shield orbit

Mirrorpool Shield introduces the Water Shield Orbit on its canonical battle prefab. The cast gathers water before the continuous current forms around the protected monster. [Mirrorpool Shield prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-mirrorpool-shield.prefab)

## Render depth and motion

- The rear and front ribbons draw complementary halves of one projected ellipse. Each has an authored override-sorting Canvas on the UI layer used by the battle camera. The status view follows the monster's SpriteRenderer layers and places the rear Canvas one sorting order below the monster and the front Canvas one above it.
- Both halves sample the same elapsed time and orbit geometry. Uneven water crests and foam wakes pass between the halves at the ellipse's sides. The current's center follows the painted sprite's visible torso, with its width fitted to the silhouette and constrained by the arena edges.
- The aura starts its opening sweep at the confirmed shield activation. An absorbed hit pulses the current, and the exit fades both halves together when the shield expires or breaks. It uses Mirrorpool's existing hit and exit clips on the same AudioSource. Reduced motion keeps a fixed pose, and reduced flash softens the highlights.

## Authoring and tuning

The explicit editor command is **Tools → Aevareth → Skills → Author Water Shield Orbit**. Run its batch method `Aevareth.Editor.WaterShieldOrbitAuthoring.Author` in a closed Unity Editor with an `AEVARETH_TEST_SESSION` token. The tool saves both ribbon canvases under the status template in the existing prefab.

The aura Inspector controls the center height, width and height ratios, edge padding, and cue volume. Each ribbon Inspector controls the flow speed, ribbon width, and water colors. Keep the paired geometry settings and flow speed identical so the current joins cleanly at each side.

For a future elemental shield, use the same handoff from the cast to the persistent status view and the same sorting around the protected monster. Author the element's own material, silhouette, and response while using the shared combat status to drive activation, absorption, and exit.

## Unity verification

The `WaterShieldOrbit` PlayMode tests exercise Mirrorpool on both sides of the authored battle scene. They cover confirmed activation, absorption and reflection, position following, break cleanup, and reduced motion. With `AEVARETH_WATER_SHIELD_CAPTURE_DIR` set to an output directory outside `Assets`, the tests also verify that removing either ribbon changes the battle camera image and that the water moves only when motion is enabled. The captured player sequence runs at 25 frames per second.
