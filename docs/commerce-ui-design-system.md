# Shop, Inventory, Rewards and Draw presentation

The four economy screens share the Victory card's language (`PostBattleProgressionBuilder`, `BattleHudArtworkAuthoring`).
Gameplay, prices, odds, rewards, receipts and saves stay with `WorldSession`; these screens only bind saved state and
present outcomes after they are committed.

## Visual language

| Element | Rule | Where it is defined |
| --- | --- | --- |
| Card | Paper face, 4-unit inset gold hairline, no ornate inner frames or nested framed cards | `CommerceUiTheme.Paper`, `BattleHudArtworkAuthoring.ResultOutline` |
| Title | Heading face, Victory brown for modal titles, centred split rule with a small diamond | `CommerceUi.Title`, `CommerceShellBuilder.TitleRule` |
| Text roles | Heading face for names, numbers and actions; body face for descriptions and status | `CommerceShellBuilder.Body` / `Number` |
| Commit action | One ink-filled action per screen (Buy, Claim, Open, Draw) with the gold hairline | `CommerceUi.CommitColors`, `CommerceShellBuilder.CommitSurface` |
| Secondary action | Paper with the gold hairline (Cancel, Continue, Skip, Back), or a light outline (Odds) | existing Victory action style |
| Selection | A 4-unit gold underline under an icon tab; today's reward uses a gold ring and soft wash | Draw modes, catalog categories, rewards |
| Progress | Teal fill on the beige track | `CommerceUi.Progress` / `CommerceUi.Track` |
| Warnings | Red-brown status line, shown once | `CommerceUi.Notice` |
| Rewards and prices | Icons and numbers; names only where an icon is ambiguous | presenters |

Colors are `CommerceUi` constants used by the explicit authoring tools; after authoring every color, font, size and
position lives on the saved component and is tuned in the Inspector. Runtime code never restyles authored controls on
refresh; it only toggles state objects (underlines, rings, collected marks, chest frames, currency icons).

## Motion

| Moment | Motion | Owner |
| --- | --- | --- |
| Card shown (Rewards, Draw, Shop sheet, Inventory sheet, Draw result/details) | Fade in and settle from 96% (98% for state changes) over the theme's `TransitionDuration`; input is accepted at once | `AevarethCardEntrance` |
| Card dismissed | The visible card fades and scales down. Its controls lock while the underlying screen stays covered. Reduced motion closes it immediately. | `AevarethCardEntrance` and the screen that opened the card |
| Button press | Press scale from the theme (`PressScale`, `MotionDuration`) | `AevarethButtonFeedback` |
| Tab or category change | Underline grows from its centre; the catalog grid fades up | `WayfarerDrawView`, `InventoryShopView.Categories` |
| Balance change | Header wallets roll to the saved total in 0.45 s; opening shows the total at once | `AevarethRollingNumber` (`CommerceHost`, `CelestialHeader`) |
| Purchase saved | The bought tile lifts once with a short gold burst; the list keeps its scroll position | `InventoryShopView.Shop` |
| Daily gift claimed | The gift jumps, the collected mark stamps in, a gold burst plays around the tile | `PeriodicRewardsView` |
| Weekly chest opened | The chest squashes, plays its closed, opening and open frames, and bursts | `PeriodicRewardsView` |
| Draw | Anticipation (seal swell, gathering motes), reveal on the effect's flash, follow-through while the reward pops up from its ground line; Continue is ready at the reveal and Skip ends the anticipation | `WayfarerDrawView` |

Easing is shared: `AevarethMotion.EaseOutCubic` for entrances and underlines, `EaseOutBack` (one small overshoot) for pops.
Bursts reuse the texture-free `ProgressionCelebrationGraphic`: Light motes for items and currency, the companion's element
for companion draws. Reduced motion shows every end state at once; reduced flash removes the reveal flash ring and dims the
glow. All motion uses unscaled time and restores its rest state when interrupted or disabled.

## Sound

Existing cues only; the `NonSkillSfxPlayer` shares headroom between layered voices.

| Moment | Cue (Inspector field) |
| --- | --- |
| Daily claim | `sfx_quest_claim` (`PeriodicRewardsView._dailyClaimCue`) |
| Weekly chest | `sfx_world_treasure_open` (`_weeklyClaimCue`) |
| Draw anticipation | `sfx_realm_seal_glow` (`WayfarerDrawView._anticipationCue`), 0.78 s so it ends before the reveal |
| Item or currency reveal | `sfx_inventory_pickup` (`_revealCue`) |
| Wild companion reveal | `sfx_summon_complete` (`_companionRevealCue`) plus the element's `sfx_prism_element_*` |
| Divine companion reveal | `sfx_codex_discovery` (`_divineRevealCue`) plus the element cue, with a gold glow |
| Purchase, tab change, cancel | existing `ui_purchase`, `sfx_ui_tab_switch`, `ui_cancel` / `ui_click` |

## Screens

**Shop.** Icon category tabs (All, Recovery, Battle, Prisms, Growth, Monsters) above the two-column grid. Each tile shows
the price with its real currency icon (Coins or Crystals). The purchase sheet keeps the two-step Buy, Confirm, the bag
limit and the insufficient-currency states; a locked companion's reason appears once, on the sheet. After a purchase the
grid keeps its place, the tile lifts and the header wallet rolls to the new total.

**Inventory.** The bag opens in name order on the first visit. Tap **By name** to show the largest stacks first.
Equal quantities stay in alphabetical order. The selected order carries across category changes. The detail sheet
shows the owned quantity and supports growth-item use.

**Rewards.** The Victory card with a 4x2 day grid (day 7 is the double-width featured gift), item art with a small coin and
amount for bonus coins, a breathing gold ring on today's gift, collected marks, one ink Claim action that the countdown
replaces once claimed, a one-line claim summary, and the weekly chest with its progress track, contents and Open action.

**Draw.** Five icon modes share the card. Each reward preview shows its artwork, a quantity row with any overflow
Coins, then its chance. The Odds button opens the full breakdown. Draw uses the selected ticket or crystal payment
and reveals the saved reward with a companion element badge when applicable.

## Authoring and tuning

Run each explicit tool once in a closed batch Editor with a fresh `AEVARETH_TEST_SESSION`; each is additive, keeps
existing names and bindings, and refuses to rerun once applied so Inspector tuning is preserved.

| Tool | Saves |
| --- | --- |
| `CommerceShellBuilder.WireCrystalWalletBalances` | Commerce header Crystal Wallet binding in Home and World Map |
| `PeriodicRewardsAuthoring.AuthorVictoryPresentation` | Rewards panel in the Home scene |
| `CommerceShellBuilder.AuthorPremiumDrawPresentation` | Draw card in `CommerceShell.prefab` |
| `CommerceShellBuilder.AuthorPremiumCatalogPresentation` | Shop and Inventory categories, Inventory sort control, purchase feedback and wallet spacing in `CommerceShell.prefab` |

```powershell
$env:AEVARETH_TEST_SESSION = 'premium-ui-' + [guid]::NewGuid().ToString('N')
& 'C:\Program Files\Unity\Hub\Editor\6000.5.6f1-x86_64\Editor\Unity.exe' -batchmode -nographics -quit -projectPath (Get-Location).Path -executeMethod Aevareth.Editor.PeriodicRewardsAuthoring.AuthorVictoryPresentation -logFile Logs/PremiumCommerce/rewards-author.log
```

Tune without code in the Inspector:

- `AevarethUiTheme`: `TransitionDuration`, `MotionDuration`, `PressScale` for every card and button.
- `AevarethCardEntrance` on each card: seconds (zero follows the theme), start scale, start alpha.
- `PeriodicRewardsView`: celebration seconds, burst element and size, today's ring pulse, claim cues, chest frames.
- `WayfarerDrawView`: anticipation (`_revealSeconds`) and follow-through seconds, glow colors and element tint, Divine
  glow, item burst element, all reveal cues.
- `InventoryShopView`: category transition seconds, purchase burst seconds and size, tile aspect and list bounds.

Category membership is presentation only (`InventoryShopView.CategoryOf`): capture prisms, battle tonics and shields,
growth foods with the tome, seed and ticket, and recovery for everything else. Adding an item needs no UI change.
