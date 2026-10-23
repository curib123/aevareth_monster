# RPG Home hub

The user selected the RPG home hub and delegated the remaining design decisions
and implementation without further approval steps. The structure baseline was
committed and synced first as `518eae5`.

Replace the farm-first Home presentation with a polished portrait RPG hub. A new
painted terrace provides breathing room behind the player's active monster. A
compact top bar contains the adventurer, earned coins and settings. The hero shows
the monster's actual evolved sprite, name, level and HP. A readable journal card
and one prominent Continue Adventure action lead into the existing journey.
The bottom dock contains Home, Companions, Adventure, Sanctuary and Codex.

Sanctuary keeps the existing farm, three paddocks, free recovery, resident
assignment and withdrawal. It is a tab inside the existing Home scene, with the
same persistent WorldSession authority. Switching tabs only changes presentation.
Collection, training, Codex, presentation preferences and return-to-title remain
available. Controls behind modals must be disabled and focus must return safely.

Use existing Unity 6000.5.6f1 uGUI, Input System and assemblies. Reuse HomeScreen
for navigation, SanctuaryScreen for farm transactions, the existing collection
and Codex views, and the shared UI theme. Add a focused HomeHubScreen for tab,
hero/status and layout presentation. The shared dock and header have one owner.
Remove the inactive old party-panel prototype from the authored scene. Preserve
the Home scene GUID, all monster/data content and save IDs/schemas. New artwork
lives in Art/UI/Home; its prompt and provenance live in docs/art.

Use the established responsive safe-area calculations at 1080x1920, tall portrait,
tablet and wide hosts. Touch targets remain generous; all destinations have text
as well as icons. Use restrained motion and honor reduced-motion preferences.
No shops, premium currencies, invented rewards, energy timers or new gameplay.

Alternatives considered: reskin the farm as Home (keeps the old busy hierarchy),
or create a new scene/navigation framework (unnecessary state and save risk).
The selected hub keeps the existing scene and gameplay while improving hierarchy.

Acceptance: new hub opens by default; every dock destination works; Sanctuary
transactions survive reload; modals block background input; actual companion
progress is visible; no old hidden Home composition remains; native captures
show legible, non-overlapping controls at all four host sizes. Builders and tests
run only in the disposable validation project, never over the open main scene.
