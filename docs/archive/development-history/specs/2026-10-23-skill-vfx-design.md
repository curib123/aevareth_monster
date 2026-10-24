# Elemental skill presentation redesign

User contract: individually audit and enhance all 120 existing skill prefabs,
with distinctive elemental/role/behavior/power identity, native Unity effects,
animation, sound, impact, cinematography and mobile-conscious rendering.
Combat rules, damage, properties, IDs, saves and all monster production content
remain authoritative and unchanged. This is architectural presentation work.

The existing battle is painted 2D art and uGUI. Extend its established cancellable
BattleCinematicPlayer and normalized phase markers. Keep the HUD stationary and
all effects confined to the arena. Native Particle Systems, Trail Renderers,
Animator-controlled accents and shared URP materials provide layered charge,
delivery, impact, ground reaction and aftermath. CPU-driven deterministic particle
sampling permits exact contact synchronization, previews, impact holds and resets
without touching gameplay randomness or global time scale. GPU-only VFX Graph and
Cinemachine are not dependencies of this UI/mobile rendering path.

Each skill receives a concrete authored recipe and audit record, rather than one
generic effect recolored 120 times. Elemental silhouettes, role choreography,
behavior motifs, trajectory, density, attack accent, light wash and audio identity
vary. Direct attacks connect caster movement to contact; piercing is narrow;
drains visibly return energy; support effects center on the caster; debuffs bind
the receiver; ultimates have stronger staging and larger bounded aftermath.

Each prefab retains its existing GUID and original objects. Upgrade through
PrefabUtility in isolation, append reusable native layers and bind explicit
presentation references. Preserve existing artwork and audio production files;
add a new texture/material/animation/audio set. Bake distinct layered cues with
bounded peaks and quiet tails, and use a small fixed voice pool for independent
phase pitch/envelopes. Existing mute and reduced motion preferences remain live.

Budgets: one active cast, at most 12 cached prefabs, at most 192 live particles,
two short trails, no runtime texture reads, no per-frame material creation or
managed particle buffers, no particle collision/light/shadow modules. Reduced
motion removes shakes, lunges, spirals and rapid expansion while retaining readable
contact/role feedback. Disable, cancellation, target loss and scene exit reset all
native particles, trails, poses, Animator accents and sound voices.

Inspect every existing prefab's authored values and actual rendered output;
record individual weaknesses and changes. Render all 120 before/after contact
frames and representative anticipation/travel/recovery strips; inspect element
contact sheets and focused full-size frames. Tests cover phase boundary visibility,
mirrored casts, cache reuse, deterministic samples, reduced motion, native cleanup,
audio headroom and immutable gameplay metadata. Full EditMode and Windows suites,
shader/build checks and measured representative native render telemetry provide
honest validation; physical phone FPS remains unclaimed without a device.

MCP: the existing Coplay 10.3.0 bridge is installed. HTTP localhost:8080 refused
connections and Windows Application Control blocked its installed server launcher.
No OS policy change, replacement package or bypass is authorized. Continue via
isolated Unity CLI/builders and report this tooling limitation explicitly.

Execution: the user directly authorizes redesign and creative implementation;
existing session instructions favor autonomous completion. Implement inline in
the isolated validation project, with a written ledger and one final independent
review. No new design approval, commits, pushes or merges are required.
