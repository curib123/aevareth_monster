# Sleeping and HP recovery visuals

While a monster sleeps, the Home hero and each equipped monster's rest card show its sprite as a dark silhouette. The
original colours return from the bottom of the visible body to the top in step with current HP / maximum HP. This is
presentation only. `WorldSession` still owns HP, the sleeping flag, recovery rates, timestamps and battle availability,
and the persisted fainting lock. The existing save version accepts the optional lock field on each recovery record.

## What the player sees

- **Silhouette reveal.** The unrecovered share of the body (above the reveal line) is a dark navy silhouette that
  keeps faint interior shading and a soft cool rim. The reveal line is measured across the visible body, not the
  sprite's transparent padding, so 50% HP means half of the visible monster is back in colour. The drawn reveal eases
  toward the real value and never shows more than the real HP.
- **Recovery boundary.** While recovery is partial, a thin, soft green line glows at the reveal line. A recovery
  event brightens it briefly.
- **Zzz.** Three staggered Z glyphs (cream with a pale blue outline) rise, grow, sway and fade on a shared loop
  from the existing head anchor. At any moment at least one is fully visible.
- **Motes.** Eight small green motes rise continuously through the visible body while it sleeps.
- **Recovery event.** When real HP increases, a burst of motes leaves the reveal line, the boundary brightens and a
  floating "+N HP" shows the actual HP gained. The existing `sfx_sleep_pulse` cue plays. Recovery ticks inside the
  existing 6 s pulse gap are collected and announced together. A refresh without an HP change never repeats the feedback.
- **Full recovery.** A stronger burst, a halo, and an upright "Fully recovered!" with the final "+N HP" beneath it,
  shown once, together with the existing `sfx_sleep_recovered` cue. Full HP wakes the monster and starts the existing
  wake animation. The confirmation remains visible as the portrait returns to its awake state.
- **Falling asleep and waking.** The silhouette fades in and out with the existing 0.55 s sleep blend, which already
  cross-fades the front and back artwork at its midpoint. Waking always restores the original sprite and material,
  whatever the HP.
- **Reduced Motion.** The reveal follows HP immediately, the Z glyphs are still, and there are no motes or bursts.
  The silhouette, boundary, "+HP" and confirmation remain. **Reduced Flash** halves the boundary pulse and softens the
  burst and halo.

## Recovery rules

- A monster that reaches 0 HP enters automatic sleep when the battle settles. It stays unavailable for new battles
  and manual waking until it reaches full HP. During a suspended battle, the checkpoint retains the party and its HP,
  and those participants recover after the battle settles.
- An injured monster above 0 HP can sleep voluntarily and wake early. Any sleeping monster wakes at full HP, including
  after elapsed offline time or an instant full heal.
- Older saves at 0 HP enter automatic recovery. Older records with positive HP retain their recorded voluntary sleep
  or awake state because the older format did not record the cause of sleep. Full-HP sleep records clear at settlement.

## How it is built

| Part | Owner |
| --- | --- |
| `Runtime/UI/Shaders/Sleep/MonsterRecoveryReveal.shader` | "Aevareth/UI/Monster Recovery Reveal", a UI/Default-based shader. It keeps stencil masking, RectMask2D clipping and alpha clip. With no sleep amount its output equals UI/Default. The silhouette is composed in gamma space, so it reads equally dark in this Linear project. |
| `Art/VFX/Sleep/MonsterRecoveryReveal.mat` | The one shared material. Portraits never instance it, so batching is kept. |
| `Runtime/UI/Companions/MonsterRecoveryReveal.cs` | A `BaseMeshEffect` on the portrait. It writes per-vertex TEXCOORD1 (height in the visible body, reveal, pulse, amount) and swaps the shared material in only while asleep. It maps a packed atlas texture rect back to the full sprite rect. Because it modifies the portrait itself, the reveal follows the sleeping tilt and breathing. |
| `Runtime/UI/Companions/SleepRecoveryFx.cs` | Animates the authored overlay pool (Z glyphs, motes, burst, halo, gain and confirmation texts). No allocations per frame. |
| `Runtime/UI/Companions/SleepPresentation.cs` | The existing sleep state. It adds the eased reveal and `TryTakeRecoveryEvent`, which reports the actual HP gained once, in step with the existing cues. |
| `HomeHubScreen` / `MonsterRestCard` | Bind the real HP and sleep state to the reveal and overlay. The rest-card template's instances inherit the authored pool. |
| `Editor/Scenes/SleepRecoveryVisualAuthoring.cs` | Explicit tool: **Tools/Aevareth/Home/Author Sleep Recovery Visuals** (batch: `Aevareth.Editor.SleepRecoveryVisualAuthoring.AuthorBatch`). It creates the material, enables TexCoord1 on the Home canvas, and authors both overlays. It is additive and idempotent, and a rerun keeps Inspector tuning. |

The overlays reuse the existing tutorial glow sprite and the Zzz anchor's font. No monster artwork was generated,
replaced or modified, and no textures were added. The APK gains one small shader (a few variants: clip rect and alpha
clip), one material and serialized scene objects, with no measurable texture-memory change.

Tuning (Z period and drift, colours, mote size and rise, event durations, burst reach, halo colour) is exposed on each
`SleepRecoveryFx` in the Inspector. The silhouette colour, detail, rim, edge colour, width and glow live on the shared
material.

## Tests

- `SleepRecoveryRevealTests` (EditMode): reveal state and easing; reveal at 0, 25, 50, 75 and 100% HP; one
  announcement per real gain with the aggregated amount; no event on unchanged refreshes or hidden views; per-vertex
  mapping into the visible body (including atlas padding); material swap and the missing-channel fallback; authored
  Home bindings (shared material, TexCoord1 on the nearest canvas, pools, no raycast targets, portrait layer, shared
  glow sprite); and camera renders of five families and stages at 0%, 50% and 100%. The camera renders need a graphics
  batch Editor (no `-nographics`); set `AEVARETH_SLEEP_REVEAL_DIR` to keep the frames.
- `AdventureFlowTests.SleepingHeroAndCardRevealRealHpAndAnnounceEachGainOnce` (PlayMode): partial-HP reveal on the
  hero and rest card, Zzz and motes, the exact "+N HP", and one full recovery confirmation during automatic waking
  with Reduced Motion. Set `AEVARETH_REST_CAPTURE_DIR` to render in-game Home frames.

## Limits

- The reveal is drawn on the portrait's own mesh, so a future portrait material must be combined with this shader
  rather than replace it.
- On Home, the Zzz anchor keeps its existing rule (the visible top-right of the sleeping sprite). For wide back-facing
  forms it sits near the right-hand reward icon; the glyphs drift up and back over the body to stay clear.
- Cue playback is not asserted by an automated test. The visual event and the cue fire from the same branch of
  `SleepPresentation.Observe`.
