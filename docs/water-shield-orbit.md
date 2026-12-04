# Water shield orbit

Mirrorpool Shield introduces the Water Shield Orbit on its canonical battle prefab. The cast gathers water before the continuous current forms around the protected monster. [Mirrorpool Shield prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-mirrorpool-shield.prefab)

## Render depth and motion

- The rear and front ribbons draw complementary halves of one projected ellipse. Each has an authored override-sorting Canvas on the UI layer used by the battle camera. The status view follows the monster's SpriteRenderer layers and places the rear Canvas one sorting order below the monster and the front Canvas one above it.
- Both halves sample the same elapsed time and orbit geometry. Uneven water crests and foam wakes pass between the halves at the ellipse's sides. The current's center follows the painted sprite's visible torso, with its width fitted to the silhouette and constrained by the arena edges.
- The aura starts its opening sweep at the confirmed shield activation. An absorbed hit pulses the current, and the exit fades both halves together when the shield expires or breaks. It uses Mirrorpool's existing hit and exit clips on the same AudioSource. Reduced motion keeps a fixed pose, and reduced flash softens the highlights.

## Painted current

Both layers share a 512 × 128 painting with a deep blue underside, cyan caustics, and a pale foam lip. The ribbon meshes supply the silhouette and fade at the outer edges. The artwork travels around the body with the crests, using mirrored horizontal sampling to join the turn. The authoring tool sets the import to mipmapped ASTC 6×6 on Android. [Current texture](../Assets/_Aevareth_Monster_Realm/Art/VFX/MirrorpoolShield/mirrorpool-shield-current.png)

<details>
<summary>Built-in image generation prompt</summary>

> Use case: stylized-concept. Paint one game VFX texture for the surface of an animated fantasy Water Shield in a richly detailed painted monster RPG. This is an UNWRAPPED tile sampler that will be UV-warped around an oval by Unity, so the texture should be a flat rectangular edge-to-edge micro painting, extremely wide landscape composition, flowing strictly left to right. Horizontal wrap is important: both vertical ends should have the same running current height, brightness, direction and base colors so they can join as an endlessly looping river. Divide height into a dark indigo/deep ultramarine lower third, a saturated sapphire and teal body across the middle with long distinct sweeping translucent aqua contours, and an upper thin band of aquamarine white seafoam brushing and tapering in and out. A few soft broad organic caustic shapes with silky cyan highlights, details should remain readable in a 12 pixel tall rendered ribbon. Water surface shading in the style of a beautiful hand-painted 2D fantasy game VFX sprite. Organic water motion, elegant, long sweeping bold strokes, middle is saturated dark navy and cyan with white in a restrained thin glint. Paint fills all four edges with color, no transparency, no text, no objects, no ring or ribbon shape, no border, no checkerboard, no background or scenery, no beige, no grid, no isolated splash in the middle, no static photographed sea from overhead. The same sample will be compressed to a 512x128 tile after generation.

</details>

## Authoring and tuning

The explicit editor command is **Tools → Aevareth → Skills → Author Water Shield Orbit**. Run its batch method `Aevareth.Editor.WaterShieldOrbitAuthoring.Author` in a closed Unity Editor with an `AEVARETH_TEST_SESSION` token. The tool saves both ribbon canvases under the status template in the existing prefab.

The aura Inspector controls the center height, width and height ratios, edge padding, and cue volume. Each ribbon Inspector controls the flow speed, ribbon width, and water colors. Keep the paired geometry settings and flow speed identical so the current joins cleanly at each side.

For a future elemental shield, use the same handoff from the cast to the persistent status view and the same sorting around the protected monster. Author the element's own material, silhouette, and response while using the shared combat status to drive activation, absorption, and exit.

## Unity verification

The `WaterShieldOrbit` PlayMode tests exercise Mirrorpool on both sides of the authored battle scene. They cover confirmed activation, absorption and reflection, position following, break cleanup, and reduced motion. With `AEVARETH_WATER_SHIELD_CAPTURE_DIR` set to an output directory outside `Assets`, the tests also verify that removing either ribbon changes the battle camera image and that the water moves only when motion is enabled. The captured player sequence runs at 25 frames per second.
