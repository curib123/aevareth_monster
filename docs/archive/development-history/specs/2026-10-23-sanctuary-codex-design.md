# Sanctuary and Monster Codex

The user delegates creative recommendations and implementation of a substantially
improved farm Home and an integrated Monster Codex. Keep native game mechanics,
portrait responsiveness, player identity, stats, recovery, saves and all canonical
monster/associated production content intact. This is an architectural presentation
feature. Their explicit instruction to use our recommendations authorizes design
choices and inline execution; no additional design/implementation approval gate,
commit, push, merge or publication is needed.

Home becomes a cozy lantern-lit sanctuary using a new sibling V5 painting (retain
V4), restrained teal/brass surfaces, quieter resident plaques, readable quest and
recovery cards and a clear persistent navigation dock. All three paddocks, free
global spring recovery, withdrawal, collection/training, adventurer editing,
Explore and Title continue using their existing services. Preserve farm browsing
and modal pause/focus behavior, add recenter and an immediately accessible Codex.
Fit a consistent 1080x1920 composition on portrait, tablet and wide hosts.

Monster Codex is a dedicated full-screen view within Home, with a back action that
restores the exact farm view/focus. This preserves the existing intentional legacy
Monster Codex scene and all seven scene indices/build settings. No alternate
progression authority, new save field or dependency is needed. List all fifty
catalog families with stable numeric entries, discovery/ownership status,
search, ten elemental filters, status filters and a bounded reusable paged grid.
Unknown species retain silhouettes and concealed names/details. Starter and
captured species count as owned/discovered; native seen records reveal entries.

Selecting a discovered entry opens a clear full-screen detail page with actual
front/back art, all produced forms and native threshold labels, reference stats,
passive, elemental relationships, real habitat maps and skill information. Any
preview is read-only and explicitly labeled reference/level to distinguish it
from trained companion stats. Unknown entries explain how discovery works and
do not reveal hidden stats/names/forms. Search must not leak unknown names.
Known owned moves use the actual persistent learned assignment; native skill
reference information must not imply the player has learned/equipped it.

Use shared native UI styling and unscaled transitions/idle motion; honor existing
reduced-motion preference, touch/mouse/keyboard/controller input, Escape/back,
focus containment and restoration. Build grid rows once and update/reuse them;
avoid per-frame allocations and unchanged layout rebuilds. Canonical art/data/GUIDs
remain unchanged. New generated art must be copied into the candidate Assets with
provenance and validated import metadata before guarded promotion.

Validate read-only index/query/discovery/habitats/forms, empty searches, native
Home/Codex navigation, modal/pan preservation, filtering/paging, actual form
previews and saved-file immutability; retain full farm/campaign regression suites.
Author Home only with explicit isolated builders, capture/inspect both screens
and details across portrait/tall/tablet/wide hosts, run full editor and Windows
gameplay tests, obtain one independent whole-change review, build/package a new
Windows preview, then guard copy against the fresh baseline. Never overwrite an
active main scene or use player saves for testing.
