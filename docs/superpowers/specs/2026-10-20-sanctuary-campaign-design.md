# Sanctuary campaign design

The player explores Verdant Reach and Tideglass Coast, bonds with wild companions, restores the lantern network, and brings the companions home to recover. Preserve the prior decision to retire the Fire adventure world. Fire companions and all other monster production assets remain preserved.

## Preservation

Restore the complete monster library from the commit before cleanup, including the manifest, 50 families, 225 stages, 450 front/back sprites, comparison sheets, and metadata. Do not delete monster material because runtime code does not reference it. Existing species IDs, starter selection, captures, and experience remain compatible.

## Connected gameplay

WorldSession remains the authority for progress. Add per-species persistent HP and three sanctuary paddocks to its existing atomic save document. Older saves begin with full HP and empty paddocks. Injuries persist across battles, retreats, reloads, and active-companion changes. Level growth adds only the increase in maximum HP. New captures arrive healthy. Preserve unknown saved species records.

Home becomes Lanternroot Farm: an illustrated scrollable environment with a cottage, forest meadow, waterside paddock, warm sheltered paddock, healing spring, and departure gate. Owned companions can be assigned to a paddock and withdrawn. Rest restores assigned companions to full HP for free, commits the result atomically, and clearly reports success or a retryable save error. A resting companion cannot join battle until withdrawn; the last injured companion always has access to recovery. No real-time waiting or payment is required.

## Story and encounters

Complete the existing Lanterns Beneath the Tide campaign rather than introduce a competing plot. Chapters: establish a sanctuary, hear Lira's warning, earn the forest guardian's trust, reach Mira, recover the echo pearl, return to unlock the hidden root, win the root warden's trial, restore the sea beacon, and return home for an epilogue. Objective text derives from existing story flags and completed locations. Previously completed saves enter the appropriate chapter.

Both adventure worlds retain long two-axis exploration and four quiet travel stops between major encounters. Capturable wild habitats have visible species, clear wild labels, and varied pools. Trainer and guardian partners cannot be captured. Display capture probability before acting, show elemental advantages and skill costs, and keep combat/result controls locked during animations and pending save retries. Defeat offers a direct route home. Damage, capture, experience, coins, and story completion resolve together once.

## Visual direction

Use existing painted fantasy environments, grounded creature sprites, warm gold/ivory framing, Cinzel headings, readable body text, and restrained elemental accents. Farm art uses the exploration perspective and detailed physical places rather than a menu-only backdrop. Menus remain readable at portrait, tall portrait, tablet, and landscape sizes. Preserve native mouse, touch, keyboard, and controller operation.

## Validation

Use an isolated Unity project with the CodexValidation save identity. Cover legacy migration, invalid saves, failed writes, persistent injuries, farm assignment, free recovery, duplicate assignment, battle readiness, story milestones, encounter capture eligibility, and the full campaign route. Run EditMode and PlayMode suites, render the home/world/battle layouts, inspect references and metadata, and apply only validated authored assets. Do not claim physical-device validation without performing it.
