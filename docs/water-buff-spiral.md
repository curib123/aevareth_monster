# Restoring Current water buff

Restoring Current uses the supplied cyan whirlwind painting for its activation. Water gathers at the protected monster’s feet, two ribbons rise and taper toward the body, and bubbles and droplets travel up the same spiral. The painted splash fades into a quiet 3.2-second loop. The water thins and drifts upward as the status expires. [Restoring Current prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-restoring-current.prefab) · [Supplied artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/RestoringCurrent/cyan-water-buff-whirlwind.png)

## Depth and timing

- The battle status controller starts the spiral on confirmed contact and fits it to the monster’s painted bounds. Each depth canvas samples the same helix. The front canvas draws one sorting order above the monster SpriteRenderer and the rear canvas draws one below. The full painting appears on the rear layer during activation.
- The ribbons and droplets share the status view’s existing replacement and expiry fades. Reduced motion holds the settled pose and reduced flash softens the highlights. The existing heal, defense status, qualifying hits, and audio cues stay tied to Restoring Current.
- Use **Tools → Aevareth → Skills → Author Restoring Current** through `Aevareth.Editor.WaterBuffAuthoring.Author` in a closed batch Unity Editor with `AEVARETH_TEST_SESSION` set. The supplied artwork imports with alpha and a 512-pixel Android texture limit. The two `SkillWaterBuffGraphic` components expose matching water colors in the prefab Inspector.

For another elemental buff, keep the contact, status, and depth-layer handoff. Give the element its own motion and appearance, from a clearly readable activation to a quieter active effect.

## Unity verification

The `WaterBuffRestoringCurrent` PlayMode tests cover healing and Guard on confirmed contact, expiry after two incoming hits, live depth order on both fighters, and reduced motion. Set `AEVARETH_WATER_BUFF_CAPTURE_DIR` to a folder outside `Assets` to capture the battle camera and check each layer’s visible contribution. In the desktop capture, settled player frames 3.2 seconds apart differed by one color value on four pixels. The reduced-motion frames were identical.
