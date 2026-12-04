# Grass skill expansion

Dawnpetal Mend (`grass-dawnpetal-mend`) restores 17% of the caster’s maximum HP, up to their missing HP. A Curse halves the amount. It has three uses per battle and leaves any active buff or shield in place. All seven Grass families learn it at level 25 without moving any earlier unlocks.

The existing skill card shows the Recovery label and the generated healing description. The saved cast keeps both monsters in place. A seed rises and opens at the caster’s forward flank, with runtime pollen on the heal beat and a softly fading flower. No effect remains after the cast. The source atlas and rune are in `tools/artwork/sources/dawnpetal-mend/`, and the saved cast binds five original synchronized audio cues.

The release passed 10 source check groups, 323 native EditMode cases, and two graphics-enabled PlayMode cases in Verdant Reach. The camera sample covered both caster sides and the player-side mixer peaked at 0.158. EditMode separately verified capped healing, Curse and retaining an active guard. The camera sample used full-health casters. Its phase captures, mixer trace and preservation report are under `Logs/SkillSystemRedesign/grass/`.
