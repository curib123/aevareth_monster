# Elemental shield orbits

All 20 playable Shield skills use Mirrorpool's three-object orbit. Each of the
18 elements has one full shield sprite. The cast and the persistent orbit share
that sprite. All three faces represent one gameplay shield.

Thetis' Tide Shield, whose skill ID is `water-mirrorpool-shield`, uses the supplied
Glowing Ocean Wave Shield PNG. The other elements use their own shield materials
and crests. The same sprites appear on the skill cards. See [Shield names and
artwork](shield-mythology.md) for the current names and their mythological sources.

[Mirrorpool Shield prefab](../Assets/_Aevareth_Monster_Realm/Prefabs/Skills/water-mirrorpool-shield.prefab)
[Water artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/MirrorpoolShield/glowing-swirling-water-shield.png)
[Elemental artwork](../Assets/_Aevareth_Monster_Realm/Art/VFX/ElementalShields/)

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

Close the interactive Editor and run
`Aevareth.Editor.WaterShieldOrbitAuthoring.AuthorConfigured` in batch mode with
a fresh `AEVARETH_TEST_SESSION` token. Set `AEVARETH_SHIELD_ELEMENTS` to a
comma-separated list to author a subset. The saved profiles specify each
element's orbit speed, direction, opening, expiry and recoil. Water takes
3.6 seconds per revolution.

The elemental PlayMode fixtures cover the full-image mesh, spacing, depth
handoff, confirmed contact, reflection, cleanup and reduced motion. The stage
matrix checks all 18 styles in the three canonical forms on both fighter sides.
Set `AEVARETH_ELEMENTAL_SHIELD_CAPTURE_DIR` outside `Assets` for portrait battle
camera frames.
