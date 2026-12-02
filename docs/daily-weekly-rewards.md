# Daily and weekly rewards

A quiet reason to visit Home each day: a **Rewards** tile on Home (with a gold badge when something can be claimed) opens
the Victory-style rewards card: seven gift tiles (day 7 is the double-width featured gift), one Claim action, and the
Weekly Chest with its progress track and contents. Claiming saves first; the gift then jumps, its collected mark stamps
in and a short gold burst plays, and the chest plays its opening frames. See [commerce presentation](commerce-ui-design-system.md).

## Rules

* **Daily**: one gift per day, on a seven-day cycle (day 8 is day 1 again). Claiming on consecutive days keeps the run;
  a missed day starts it over at day 1.
* **Weekly chest**: claim five dailies in a Monday-to-Sunday week to open it once that week.
* **Reset**: 00:00 UTC (`ResetHourUtc` in the table). The panel shows the time left as a countdown.
* **Gifts** (`PeriodicRewards.asset`): coins, an item, or both, in one saved transaction through the existing commerce
  receipts, so a repeated tap or retry never pays twice. A gift that does not fit the 99-per-item bag becomes coins.
* Days 1–3 award 20 coins and a Growth Berry, a Vital Draught, then a Grass Prism.
  Days 4–7 award 30 coins and a Draw Ticket, a Skill Renewal Tonic, a Greater Vital Draught,
  then a Revival Draught and 20 coins. The weekly chest awards 50 coins and an Aegis Tonic.

## Protecting it from the phone's date and time

Rewards never read the phone's date directly. `TrustedClock` (Runtime/Adventure/Rewards) keeps a protected game clock:

1. While the device stays on, protected time advances with **device uptime** (Android `SystemClock.elapsedRealtime`, which
   counts while the screen is off and ignores date changes). Moving the date forward or back is ignored, and the panel says
   "Your phone's clock changed".
2. The protected clock **never goes earlier than the latest time the game has seen**, so setting the date back, with or without
   a restart, cannot reopen a claimed day.
3. After a **restart** (a different Android boot count, or uptime that went backwards) the phone's date is used again, but only
   forward of what the game has already seen, so an honest day away is honoured.
4. Claims, the streak, the week count and the clock anchor are saved with the world progress in an optional block, so they
   survive restarts, ride along in `.aevsave` exports and are covered by the existing backups. Older saves start with nothing
   claimed; the world format version is unchanged.

**Limit, stated plainly:** with no server, someone who restarts the phone with the date moved forward can still collect one day
at a time (each time costs a restart). They cannot repeat a day, go backwards, or skip ahead without restarting. A server or
network time source would be needed to close that, and the game deliberately needs no network.

## Where things are

| Piece | File |
| --- | --- |
| Protected clock, device time source | `Runtime/Adventure/Rewards/TrustedClock.cs` |
| Reward table, saved state, day and week rules | `Runtime/Adventure/Rewards/PeriodicRewardTable.cs`, `PeriodicRewards.cs` |
| Saved block, status and claim command | `Runtime/Adventure/Session/WorldSession.PeriodicRewards.cs` |
| Screen presenter | `Runtime/UI/Rewards/PeriodicRewardsView.cs` |
| Authoring (table, Home tile and panel) | `Tools/Aevareth/Rewards/Author Daily and Weekly Rewards` |

## Tests

`PeriodicRewardTests` (19) cover the clock (back, forward, restart, unknown boot), day and week numbering, the cycle, missed days,
the weekly chest, idempotent claims, persistence and a corrupted block. `PeriodicRewardsAuthoringTests` pins the saved scene
bindings and the table. `AdventureFlowTests.Rewards` taps through the real screen: open, claim, change the phone clock, close,
and claim again a real day later. Camera previews are camera evidence, not device evidence; no physical Android device was used.
