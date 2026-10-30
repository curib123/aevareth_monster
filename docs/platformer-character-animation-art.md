# Platformer character animation artwork

The platformer uses the existing Wanderer and Wayfarer directional atlases for
idle, blink, walking and interaction. Their original PNGs and asset identifiers
remain unchanged. Each `*-platformer-reactions.png` adds six illustrated poses
for that same character: anticipation, rising, falling, landing, wall impact,
and ceiling impact, in reading order.

The reaction sheets were generated with the built-in image-generation tool
using the corresponding existing directional atlas as the identity, costume,
color, proportions and anime-style reference. The generation prompt requested
six separated right-facing profile poses on transparent backgrounds. A second
pass used both the candidate sheet and the original atlas to correct the profile,
remove floating effects and retain the established costume and palette.
The sheets are imported without repainting or modifying the original atlas.
