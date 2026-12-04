# Restoring Current water buff

Restoring Current uses the supplied cyan whirlwind painting for its activation. A bright pool gathers at the monster’s feet and draws inward as a painted ribbon sweeps upward. A thinner curl, bubbles, and droplets follow it into a 3.2-second loop. The water thins and drifts upward as the status expires. [Restoring Current prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-restoring-current.prefab) · [Supplied artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/RestoringCurrent/cyan-water-buff-whirlwind.png)

## Depth and timing

- The battle status controller starts the spiral on confirmed contact and fits it to the monster’s painted bounds. Each depth canvas samples the same helix. The front canvas draws one sorting order above the monster SpriteRenderer and the rear canvas draws one below. The full painting appears on the rear layer during activation.
- The ribbons and droplets share the status view’s existing replacement and expiry fades. Reduced motion holds the settled pose and reduced flash softens the highlights. The existing heal, defense status, qualifying hits, and audio cues stay tied to Restoring Current.
- Use **Tools → Aevareth → Skills → Author Restoring Current** through `Aevareth.Editor.WaterBuffAuthoring.Author` in a closed batch Unity Editor with `AEVARETH_TEST_SESSION` set. The supplied artwork imports with alpha and a 512-pixel Android texture limit. Both `SkillWaterBuffGraphic` components use the same 512 × 128 RGB ribbon texture with mirrored horizontal sampling. Geometry and vertex opacity shape the ribbons, and a pale foam sample colors the bubbles and droplets. [Painted water texture](../Assets/_Aevareth_Monster_Realm/Art/VFX/RestoringCurrent/restoring-current-ribbon.png)

For another elemental buff, keep the contact, status, and depth-layer handoff. Give the element its own motion and appearance, from a clearly readable activation to a quieter active effect.

## Unity verification

The `WaterBuffRestoringCurrent` PlayMode tests cover healing and Guard on confirmed contact, expiry after two incoming hits, live depth order on both fighters, the shared ribbon texture, and reduced motion. Set `AEVARETH_WATER_BUFF_CAPTURE_DIR` to a folder outside `Assets` to capture the battle camera and check each layer’s visible contribution.

<details>
<summary>Built-in image generation prompt</summary>

> Use case: stylized-concept. Create one wide, unwrapped, painted water texture for the moving Restoring Current buff ribbon in a vivid hand-painted fantasy RPG. The runtime will bend this rectangular UV tile into an upward spiral around a monster. Fill the entire rectangle edge to edge with horizontally sweeping liquid brushstrokes. Paint the bottom quarter a substantial midnight sapphire and dark petrol blue with bright blue reflected streaks. Paint the middle a saturated blue-green teal and clean turquoise, with bold folded caustic strokes and dark blue channels. Place a thin, broken but horizontally connected pale pearl and icy cyan foam lip in the upper quarter, with a few brush-shaped curled crests. Strong large-scale stroke design that reads when shown only 6 to 12 pixels tall. Both left and right edges need the same broad color bands, for mirrored horizontal UV sampling. The overall shape is flat and extremely wide, a continuous game texture rather than an illustration of an entire object. Use an opaque RGB background with color right up to the corners. No object silhouette, frame, scene, characters, letters, rectangular transparency or glow haze. Show a clear light foam accent near the center of the upper band.

</details>
