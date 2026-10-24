# Celestial Crest UI

Approved: the third displayed design, **Celestial Crest**, selected by the user on 2026-10-24. Reference: `docs/ui/celestial-crest-approved.png`. This authorizes native Unity implementation of the original request.

Use the approved art-led landscape monster card: midnight-indigo face, fine clipped-corner edge, elemental sigil behind the existing canonical creature, name at lower left, element at lower right, checkmark for selection and separate keyboard focus. One reusable prefab supports Home selection, the three existing starters, and Codex entries. Ten elemental variants retain Land's Grass enum/save identity and all original assets/GUIDs. Home retains HP, automatic rest and ETA as concise contextual content.

Replace Codex pagination with one vertical scroll containing all matching monster cards. Clicking a card opens a full-view modal. Show description, HP/offence/defence/critical stats, four currently equipped skills in a 2x2 section and all learned/unlearned catalog skills in a separate vertical scroll. Keep discovery concealment, produced form/front/back inspection, search/filtering, read-only browsing, focus restoration and nested Cancel behavior. Unknown entries reveal no private names, forms or skills. Unowned discovered entries use clearly labelled reference stats and have no invented equipped loadout.

Reusable skill panel: separate rune icon inside a diamond socket; title/role, concise effect, uses and explicit learned/unlearned/equipped state. Use real skill names, rules and current uses, not generated-image sample mechanics. Keep training and combat rules unchanged.

Header: circular head avatar, compact coin and crystal display components, inventory bag icon and settings icon. Coin/crystal components are UI-only placeholders (0), no purchasing or currency logic. Bag has no navigation or state mutation. Bottom navigation has four equal icon/label destinations: Home, Adventure, Companions, Codex, with one active state and independent focus. Existing destination behavior remains authoritative; no Farm surface returns.

Native uGUI, existing Cinzel/body fonts and existing original monster/rune/navigation art. Extend the repository's editable UI asset system for simple geometric shells and sigils. No web prototype, dependencies or save schema changes. Preserve mouse, touch, keyboard/controller focus and portrait responsive layout. Fixed header/dock and modal controls remain outside scroll clips. Only one safe-area owner per composition.

Approaches considered: Runic Medallion (dark compact rows), Parchment Folio (light journal rows), selected Celestial Crest (larger art-led panels). The selected design favors creature visibility over list density.

Author only through explicit focused builders in an isolated CodexValidation project. Never save the active main Editor scene or use player saves. Verify real native renders, compilation, changed-flow tests and protected-input hashes before guarded application to the user's checkout. Existing baseline failures are recorded separately; do not hide unrelated failures.
