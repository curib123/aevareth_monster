# Water shield orbit

Mirrorpool Shield displays three copies of the supplied Glowing Swirling Water Shield artwork around the protected monster. The three copies share one PNG and represent one protective status. [Mirrorpool Shield prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-mirrorpool-shield.prefab) · [Shield artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/MirrorpoolShield/glowing-swirling-water-shield.png)

## Render depth and motion

- The three copies orbit the monster's torso at 120° intervals. Each shield spins as it travels. Its apparent width and opacity ease at the side crossing to give the turn a sense of depth.
- Two authored override-sorting canvases draw the near and far sides of the same orbit. The status view follows the monster's SpriteRenderer sorting layer and places the rear canvas one sorting order below the monster and the front canvas one above it. Each copy passes from one canvas to the other during its orbit.
- The confirmed activation starts the opening sweep. An absorbed hit pulses the formation, and expiration or break fades all three copies together. The status presentation uses the existing Mirrorpool hit and exit clips. Reduced motion holds a fixed pose, and reduced flash lowers the effect's intensity.

## Authoring and tuning

Run **Tools → Aevareth → Skills → Author Water Shield Orbit** through the batch method `Aevareth.Editor.WaterShieldOrbitAuthoring.Author` in a closed Unity Editor with an `AEVARETH_TEST_SESSION` token. The tool imports the supplied PNG with its alpha and binds it to both orbit layers on the existing status template.

The aura Inspector controls the center height, width and height ratios, edge padding, and cue volume. Keep the artwork and orbit settings matched across the two layers so the copies cross smoothly.

## Unity verification

The `WaterShieldOrbit` PlayMode tests exercise Mirrorpool with either fighter protected in the authored battle scene. They verify exactly three full-image copies, handoffs between depth layers, confirmed activation, absorption and reflection, position following, break cleanup, and reduced motion. Set `AEVARETH_WATER_SHIELD_CAPTURE_DIR` to a directory outside `Assets` to capture the battle camera and check that both depth layers contribute to the rendered image.
