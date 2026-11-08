# Four redesigned ranged/shooting skill sprite atlases

The downloadable ZIP is
`Aevareth_4_Ranged_Skill_Animations_Unity_Import.zip`.
It contains exactly four 2048×2048 transparent 4×4 sprite atlases,
with 512×512 pixels per frame:

- `grass-verdant-surge.png` — swirling leaf charge, fast nature projectile, expanding leaf hit
- `grass-bramble-feast.png` — thorn bud assembly, pointed bramble strike and thorn impact
- `grass-worldroot-rupture.png` — root/vine buildup, heavy nature projectile and rising impact
- `water-aqua-slash.png` — water spiral charge, focused water blade, splashing contact

The three supplied reference animations are **not** included or changed:
Leaf Dart, Seed Lance, and Pressure Needle.

## One-click Unity 6 Tools importer

1. Pull the latest `main` branch into the game project.
2. Open Unity with no unsaved scenes and exit Play Mode.
3. Use **Tools > Aevareth > Skills > Import 4 Redesigned Shooting Animations**.
4. Select the downloaded ZIP.
5. Open Battle World and test the four skills, including enemy contact
   frames; use the isolated three-monster showcase as needed.

The importer validates all four PNGs and the existing canonical skill
prefabs. It writes PNG bytes **in place** without deleting their
`.meta` files, reslices 16 frames, sets ASTC 6×6 compression on Android,
and authors only the three selected Batch 02 prefabs when they are not
already authored. It retains Verdant Surge's original 5-track cinematic.

For the three Batch 02 skills, animation tracks display:
- Frames 1–4: caster buildup
- Frames 5–8: flight/release or direct-motion buildup
- Frames 9–12: target impact at the gameplay contact marker
- Frames 13–16: target dissipation

The replacement is artwork-only: existing skill IDs, balance,
per-skill usage counts, attack hit events, SFX, and Cinemachine camera
work remain unchanged. Actual hit-based status counters are never
triggered by decorative particles. Existing generated artist tuning on
Batch 02 tracks is retained when refreshing their sprite frames.

## Testing

Run EditMode `FourShootingSkillAtlasTests` and check the four skills
in a native Unity PlayMode battle before creating a new Android build.
GitHub preflight jobs do not run the Unity Editor or prove that
the imported VFX are visually correct on a phone.

If the shared Cinematic Foundation hasn't been authored, run its
existing setup first: the selected Batch 02 authorer requires its
quality/preset materials and masks.
