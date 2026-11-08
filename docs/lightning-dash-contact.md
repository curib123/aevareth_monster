# Lightning Dash — physical Electric attack
Retired: Vine Lash. New canonical ID: `electric-lightning-dash` (Electric, Direct).
The attacking **monster** winds up, dashes to the opposing monster, makes one transactional hit at the exact authored contact marker, and returns to its original location. Its blue arc sprite frames and local trails are anchored to the moving caster and the target, **never** to a flying projectile. The engine uses the current direct-strike displacement to avoid visual overlap and respects both battle sides. Ranged skills keep their separate stationary caster/projectile behavior.

Authored 2048×2048 4×4 transparent lightning sheet (16 frames), small circular lightning icon, and five distinct mono WAV cues: charge, release, impact, block and recovery. The existing prefab/asset Unity GUIDs are preserved when renamed, as are the battle clock, hit commit, and saved camera rig. Existing skill save IDs migrate on load to the replacement; retired Vine Lash cannot be equipped.

Unity Editor test: `Tools > Aevareth > Skills > Validate Lightning Dash`. Build and native PlayMode/EditMode/Android validation are not run by this GitHub-side change.
