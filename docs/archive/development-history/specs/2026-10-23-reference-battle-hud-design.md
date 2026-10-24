# Reference battle HUD

The user supplied `1000203877.png` as the approved visual target and requested implementation in `curib123/aevareth_monster`. Preserve all ten arena paintings, monsters, skill mechanics, saves, cinematics, capture probability and battle results.

Match the portrait reference: bright edge-to-edge environment; centered white serif enemy name/level above a thin ornate green HP bar and its current/maximum count; centered player name/level and HP immediately above four equal illustrated skill cards in one row; large blue Capture and red Retreat buttons below. Each card contains only its unique ability illustration, name and live remaining/maximum uses. No surrounding skills panel, status cards, sound/motion controls, intent strip or persistent message panel. Temporary damage feedback and battle results still work.

Use the existing native uGUI presenters and stable serialized references. Add a scoped battle skin and responsive layout. Preserve shared UI resources used by other scenes. Keep the environment outside safe-area insets while controls respect safe bounds. Artwork follows the screenshot; text and values come from battle state. Existing settings continue to govern sound and reduced motion.

Approach: extend the current scene and builder, with separate battle resources. Replacing the battle controller or importing a flattened screenshot would discard live controls and is outside scope. AI-generated ability artwork is packaged as per-skill sprites; deterministic SVG borders provide scalable reference-shaped cards, bars and buttons.

Validation: inspect the authored scene and bindings, run repository checks, check all C# syntax and asset GUIDs, and add Unity tests for layout/interaction. Unity Editor/MCP is not exposed in this environment; native compilation, PlayMode, Android builds and a pixel-perfect in-game comparison must be reported as unverified.
