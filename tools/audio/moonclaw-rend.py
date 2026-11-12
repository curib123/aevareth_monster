"""Moonclaw Rend (Dark, Direct): the monster dissolves into a shadow wolf that howls, leaps,
tears the enemy with three claw rends and a finishing slam, then dissolves and reforms at home.

Every beat is read from Prefabs/Skills/dark-moonclaw-rend.prefab:
  charge   hollow eclipse drone; the monster dissolves (opacity 0.05-0.13); four wolf-gathering
           frames pulse like a forming heartbeat; the wolf howls on its last frames
  release  the pounce: launch snarl and dark rush following the leap arc (peak lift 0.385),
           paws land in front of the enemy at 0.50
  impact   rends at the recoil keys 0.53, 0.565, 0.61 and the slam at 0.645 (shake 18), each
           built as transient + material body + space; the wolf dissolves into smoke
  block    the same four beats deflected by a ward
  recovery the shadow darts home (0.86-0.89) and the monster reforms (0.90-0.95)

Run: python tools/audio/render-skill-sfx.py moonclaw-rend
"""
import numpy as np

from anime_sfx import dsp, elements as el, foley
from anime_sfx.score import SkillScore

SKILL_ID = 'dark-moonclaw-rend'
N = el.norm


def howl(n, start, length, seed, f_from=380.0, f_peak=640.0, f_end=300.0):
    """A ghostly wolf howl: a glottal source through 'oo' formants, rising then falling, with vibrato."""
    m = dsp.samples(length)
    t = np.arange(m) / dsp.SR
    rise = np.clip(t / (length * 0.35), 0, 1) ** 0.6
    fall = np.clip((t - length * 0.35) / (length * 0.65), 0, 1) ** 1.4
    f0 = np.where(t < length * 0.35, f_from + (f_peak - f_from) * rise, f_peak + (f_end - f_peak) * fall)
    f0 = f0 * (1 + 0.012 * np.sin(dsp.TAU * 5.5 * t) * np.clip(t / 0.12, 0, 1))
    source = dsp.saw(f0, m) * 0.35 + dsp.sine(f0, m)
    voice = sum(dsp.bp(source, f, q) * g for f, q, g in ((360, 6, 1.0), (820, 7, 0.55), (2400, 9, 0.12)))
    breath = dsp.bp(dsp.noise(m, seed), 1200, 0.8) * 0.12
    x = (N(voice) + breath) * dsp.swell(m, 0, length * 0.25, length, power=1.2)
    out = np.zeros(n)
    return dsp.place(out, N(x), start)


def rend(cue, at, seed, pitch, weight, space):
    """One claw rend: a tearing transient, a shadow-darkened scrape and a short smear."""
    n = dsp.samples(0.5)
    attack = el.claw(n, 0.0, seed, f_from=4200 * pitch, f_to=1500 * pitch, length=0.05, grit=0.8)
    attack += 0.5 * dsp.hp(foley.knock(n, 0.0, seed + 1, f=2600 * pitch, decay=0.004), 1500)
    scrape = el.claw(n, 0.004, seed + 2, f_from=2600 * pitch, f_to=520 * pitch, length=0.16, grit=0.5)
    scrape = dsp.freq_shift(scrape, -110.0)          # Shadow-darkened: partials pulled down, inharmonic.
    thud = foley.thump(n, 0.0, 120 * pitch, seed + 3, drop=1.7, decay=0.05, harmonics=0.6)
    body = 0.75 * N(scrape) + 0.55 * weight * N(thud)
    smear = dsp.shimmer_space(N(scrape) * dsp.ad(n, 0.001, 0.05), space, dsp.ramp(n, [(0, -40), (0.5, -160)]))
    tail = 0.4 * N(smear) * dsp.ad(n, 0.01, 0.1)
    return cue.hit('rend', at, 0.9 * N(attack), body, tail, space=space, send=0.12, gain=weight)


def score():
    s = SkillScore(SKILL_ID)
    tl = s.tl
    space = s.space(0.55, 7101, low_rt=0.7, high_rt=0.28, brightness=5200)

    # --- charge: the wolf gathers -------------------------------------------
    c = s.cue('charge')
    n = c.n
    dissolve_start, dissolve_end = c.at(0.05), c.at(0.13)
    drone = el.hollow(n, 0.0, c.length, 7110, f0=55.0, notch_from=420, notch_to=1900)
    c.add(drone, gain=0.4)
    # Smoke inhales into the wolf while the monster fades out.
    c.add(el.suck(n, dissolve_end + 0.05, 0.3, 7111, space, lo=600, hi=6000), gain=0.35)
    # Beds first, so each heartbeat's pre-impact dip also clears the howl and growl.
    c.add(howl(n, c.frame('wolf gathers', 2), c.length - c.frame('wolf gathers', 2) - 0.02, 7140), gain=0.42)
    c.add(el.growl(n, 0.25, c.length, 7141, f0=58, formants=(380, 760, 1500)), gain=0.3)
    for k in range(4):
        when = c.frame('wolf gathers', k)
        m = dsp.samples(0.4)
        # A dark heartbeat: a padded mid knock (audible on phones) over a low pulse, plus a claw tick.
        pulse = foley.thump(m, 0.0, 64 + 6 * k, 7120 + k, drop=1.6, decay=0.07, harmonics=0.7, click=0.6)
        knock = foley.knock(m, 0.0, 7125 + k, f=420 + 40 * k, decay=0.03)
        tick = dsp.hp(foley.knock(m, 0.0, 7130 + k, f=2100, decay=0.005), 900)
        c.hit('wolf frame %d' % (k + 1), when, N(tick) * 0.6, 0.6 * N(knock) + 0.5 * N(pulse),
              np.zeros(1), space=space, send=0.25, gain=0.8 + 0.12 * k, duck=k > 0)
    c.notes = 'hollow drone, smoke inhale at the dissolve, four heartbeat pulses on the wolf frames, howl'

    # --- release: the pounce -------------------------------------------------
    r = s.cue('release')
    n = r.n
    land = r.at(0.50)
    crest = r.at(0.385)
    rush = foley.whoosh(n, 0.0, crest, land + 0.02, 7150, f_lo=180, f_hi=1500, q=0.9, flutter=0.3, flutter_rate=38)
    rush = dsp.freq_shift(rush, dsp.ramp(n, [(0, 60), (land, -90)]))
    snarl = el.growl(n, 0.0, 0.26, 7151, f0=96, formants=(520, 1150, 2300), roughness=0.16)
    launch_air = el.gust(n, 0.0, 0.03, 0.2, 7152, f_lo=400, f_hi=2600)
    fur = foley.leaves(n, dsp.swell(n, 0.0, 0.05, 0.3) * 1500, 7153, bright=0.6)
    # The push-off: a fur-and-claw scuff on the ground gives the launch a definite start.
    scuff = dsp.hp(foley.knock(n, 0.0, 7156, f=2200, decay=0.008), 900) + 0.6 * foley.gravel(
        n, dsp.swell(n, 0.0, 0.003, 0.04) * 2500, 7157)
    r.add(rush, gain=0.65)
    r.hit('pounce', 0.0, N(scuff) * 0.8, 0.6 * N(snarl) + 0.4 * N(fur) + 0.4 * N(launch_air), np.zeros(1),
          space=space, send=0.15, duck=False)
    paws = foley.knock(n, 0.0, 7154, f=700, decay=0.018) + 0.5 * foley.gravel(n, dsp.swell(n, 0, 0.004, 0.05) * 1200, 7155)
    r.hit('paws land', land, dsp.hp(N(paws), 500) * 0.6, N(paws) * 0.4, np.zeros(1), gain=0.55)
    r.notes = 'snarling launch, dark rush shaped by the leap arc, paws land in front of the enemy'

    # --- impact: three rends and the slam ------------------------------------
    i = s.cue('impact')
    n = i.n
    rends = (0.53, 0.565, 0.61)
    for k, (when, pitch, weight) in enumerate(zip(rends, (1.0, 1.12, 0.92), (0.82, 0.86, 0.8))):
        rend(i, i.at(when), 7160 + 10 * k, pitch, weight, space)
    slam_at = i.at(0.645)
    m = dsp.samples(1.0)
    crack = foley.stone_crack(m, 0.0, 7190, size=1.2)
    boom = foley.thump(m, 0.0, 58, 7191, drop=2.4, decay=0.16, harmonics=0.65, click=0.4)
    shards = sum(foley.glass(m, 0.004 + 0.011 * k, 620 * 1.37 ** k, 7192 + k, decay=0.09, gain=0.6 / (k + 1))
                 for k in range(5))
    shards = dsp.freq_shift(shards, -75.0)
    dark_air = dsp.lp(dsp.noise(m, 7197, 'pink'), 1400) * dsp.ad(m, 0.002, 0.12)
    tail = dsp.shimmer_space(N(boom) + 0.6 * N(shards), space, dsp.ramp(m, [(0, -20), (1.0, -140)]), wet_hp=150,
                             wet_lp=5000) * dsp.ad(m, 0.02, 0.3)
    i.hit('slam', slam_at, 0.9 * N(dsp.hp(crack, 600)), 0.95 * N(boom) + 0.45 * N(shards) + 0.3 * N(dark_air),
          0.5 * N(tail), space=space, send=0.22, gain=1.0)
    # The wolf dissolves into smoke on the last claw frames.
    smoke_from = i.frame('Claw rends', 4)
    smoke = foley.whoosh(n, smoke_from, smoke_from + 0.18, i.at(0.88), 7198, f_lo=500, f_hi=3200, q=0.7)
    smoke = dsp.freq_shift(smoke, dsp.ramp(n, [(smoke_from, 0), (i.length, -200)]))
    i.add(N(smoke) * dsp.swell(n, smoke_from, smoke_from + 0.15, i.length - 0.05), gain=0.22)
    i.trim = 1.0          # The largest visible hit of the dark pair (shake 18, recoil 34).
    i.notes = 'rends at 0.53/0.565/0.61 and the slam at 0.645 (+0.065 s hold); smoke dissolve on frames 5-8'

    # --- block: the same beats on a ward -------------------------------------
    b = s.cue('block')
    n = b.n
    for k, when in enumerate(rends + (0.645,)):
        at = b.at(when)
        m = dsp.samples(0.4)
        ward = foley.glass(m, 0.0, 1750 * (1 + 0.06 * k), 7200 + k, decay=0.12, gain=0.8)
        scrape = el.claw(m, 0.0, 7210 + k, f_from=2800, f_to=1400, length=0.05, grit=0.4)
        thud = foley.thump(m, 0.0, 150, 7220 + k, drop=1.3, decay=0.03, harmonics=0.4)
        b.hit('guarded %s' % ('slam' if k == 3 else 'rend %d' % (k + 1)), at, N(scrape) * 0.6,
              0.6 * N(ward) + 0.4 * N(thud), np.zeros(1), space=space, send=0.15, gain=0.55 + (0.25 if k == 3 else 0))
    b.notes = 'four deflected beats: muffled scrape, ward ring and a dull thud'

    # --- recovery: dart home and reform ---------------------------------------
    v = s.cue('recovery')
    n = v.n
    home_from, home_to = v.at(0.86), v.at(0.89)
    v.add(dsp.freq_shift(foley.whoosh(n, home_from - 0.03, (home_from + home_to) / 2, home_to + 0.05, 7230,
                                      f_lo=300, f_hi=2000, q=1.0), -60.0), gain=0.45)
    reform_from, reform_to = v.at(0.90), v.at(0.95)
    swell = el.riser(n, reform_from - 0.06, reform_to, 7231, 500, 3400, q=2.0)
    m = dsp.samples(0.2)
    chord = dsp.partials([220, 330, 440.5, 659], [1, 0.6, 0.45, 0.3], [0.04, 0.035, 0.03, 0.025], m, seed=7232)
    settle = foley.knock(m, 0.0, 7233, f=1400, decay=0.006)
    v.add(swell, gain=0.35)
    v.hit('reformed', reform_to, N(settle) * 0.4, N(chord) * 0.35, np.zeros(1), space=space, send=0.3, gain=0.8)
    v.add(N(dsp.convolve(dsp.lp(dsp.noise(n, 7234, 'pink'), 900) * dsp.ad(n, 0.02, 0.08), space)), gain=0.08)
    v.tail_fade = 0.06
    v.notes = 'shadow darts home (0.86-0.89), the monster reforms (0.90-0.95) with a soft settle'
    return s


if __name__ == '__main__':
    import runpy, sys
    sys.argv = [sys.argv[0], 'moonclaw-rend'] + sys.argv[1:]
    runpy.run_path(__file__.replace('moonclaw-rend.py', 'render-skill-sfx.py'), run_name='__main__')
