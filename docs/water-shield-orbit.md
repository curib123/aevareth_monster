# Water Shield orbit

Mirrorpool Shield uses the supplied Glowing Ocean Wave Shield PNG. Three copies
of the full artwork orbit the protected monster. They share one texture and
represent one gameplay shield.
[Mirrorpool Shield prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-mirrorpool-shield.prefab)
[Shield artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/MirrorpoolShield/glowing-swirling-water-shield.png)

- The shields travel 120 degrees apart along a circle projected into the portrait
  view. Each face keeps its proportions, with a slight tilt and depth scaling.
  The existing front and rear canvases sort each shield against the monster.
- Confirmed activation brings in all three shields. The formation follows the
  visible body during idle, movement and attacks. Absorbed hits produce a short
  reaction, and all three shields fade when the status expires or breaks.
- Reduced motion holds the shields in a fixed formation that still follows the
  monster. Reduced flash lowers their opacity.

The persistent effect renders three quads across the existing two canvases.
The importer uses the project's Android texture compression settings. The
battle state owns absorption, reflection, the hit budget and cast uses.

Use **Tools > Aevareth > Skills > Author Water Shield Orbit** to regenerate the
prefab in the Editor. For batch authoring, close the interactive Editor and run
`Aevareth.Editor.WaterShieldOrbitAuthoring.Author` with a fresh
`AEVARETH_TEST_SESSION` token. The Water style's saved orbit period is 3.6 seconds.

The Water Shield PlayMode fixtures cover the full-image mesh, spacing, depth
handoff, confirmed contact, reflection, fighter movement, cleanup and reduced
motion. Set `AEVARETH_WATER_SHIELD_CAPTURE_DIR` outside `Assets` for portrait
battle-camera frames.
