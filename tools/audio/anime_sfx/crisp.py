"""The selected crisp-anime palette: short material hits, low-Q air, no sustained pitched carriers.

The canonical skill modules own their arrangements. SkillScore remains the only timing/mastering
authority, and the explicit renderer writes the existing referenced clips in place.
"""
import numpy as np

from . import dsp, foley
from .score import SkillScore


# Rates, bands and grain lengths of the chip, fine silt and stratified stone during compression.
_EARTH_CHARGE_GRAINS = {
    'terra-scree-skip': (780, 550, 4400, .0018),
    'terra-silt-burden': (1600, 380, 3300, .0026),
    'terra-strata-lock': (620, 320, 3800, .0040),
}


def _norm(x):
    return x / (np.max(np.abs(x)) + 1e-12)


def _noise(seconds, seed, lo, hi, decay, attack=.0008):
    n = dsp.samples(seconds)
    x = _norm(dsp.lp(dsp.hp(dsp.noise(n, seed), lo), hi))
    return dsp.fade(x * dsp.ad(n, attack, decay), .0004, .02)


def _body(n, seed, hz, decay=.06):
    return _norm(foley.thump(n, 0, hz, seed, drop=1.12, decay=decay,
                             harmonics=.5, click=.015))


def _material(kind, seed, blocked=False):
    n = dsp.samples(.24)
    # A's common dry attack is shaped by actual material, rather than a pitched laser sweep.
    attack = _noise(.24, seed, 650, 7400, .012)
    body = _body(n, seed + 1, 145) * .48
    tail = _noise(.24, seed + 2, 450, 4300, .036) * .10
    if kind == 'leaf':
        attack = _noise(.24, seed, 1500, 6900, .007)
        body = _norm(foley.wood(n, 0, 480, seed + 1, decay=.018)) * .28
        tail = _norm(foley.leaves(n, 450, seed + 2, bright=.65)) * dsp.expdecay(n, .037) * .22
    elif kind == 'focus':
        attack = _noise(.24, seed, 1100, 6200, .009) * .75
        body = _norm(foley.wood(n, 0, 360, seed + 1, decay=.025, strike=.3)) * .32
        tail = _norm(foley.leaves(n, 350, seed + 2, bright=.6)) * dsp.expdecay(n, .045) * .23
    elif kind == 'root':
        attack = _noise(.24, seed, 700, 5100, .009) * .65
        body = _norm(foley.wood(n, 0, 240, seed + 1, decay=.035, strike=.3)) * .58 + _body(n, seed + 3, 150) * .22
        tail = _norm(foley.crumple(n, 500, seed + 2, lo=500, hi=4500, bands=4, grain=.002)) * dsp.expdecay(n, .035) * .13
    elif kind == 'thorn':
        attack = _noise(.24, seed, 1600, 6300, .008)
        body = _norm(foley.wood_snap(n, 0, seed + 1, f0=530, size=.6)) * .48
        tail = _norm(foley.leaves(n, 500, seed + 2, bright=.7)) * dsp.expdecay(n, .03) * .14
    elif kind == 'seed':
        attack = _noise(.24, seed, 1100, 6600, .008)
        body = _norm(foley.wood(n, 0, 420, seed + 1, decay=.02)) * .42 + _body(n, seed + 3, 190, .05) * .25
        tail = _norm(foley.crumple(n, 650, seed + 2, lo=900, hi=4800, bands=4, grain=.0018)) * dsp.expdecay(n, .04) * .16
    elif kind == 'water':
        attack = _noise(.24, seed, 500, 6800, .025)
        splash = foley.splash(n, 0, seed + 1, size=.65, droplets=7, spread=.12)
        body = _norm(dsp.lp(splash, 4900)) * dsp.expdecay(n, .07) * .38 + _body(n, seed + 3, 180, .045) * .23
        tail = _noise(.24, seed + 2, 1400, 5400, .045) * .14
    elif kind == 'dash':
        arc = foley.crackle(n, 850, seed + 2, lo=1100, hi=6100, cluster=2, ring_q=1.1)
        tail = _norm(arc) * dsp.expdecay(n, .035) * .18
    elif kind == 'bolt':
        attack = _noise(.24, seed, 1200, 7900, .008)
        body = _body(n, seed + 1, 115, .075) * .6 + _noise(.24, seed + 3, 200, 2100, .065) * .2
        arc = foley.crackle(n, 600, seed + 2, lo=1500, hi=5800, cluster=2, ring_q=1)
        tail = _norm(arc) * dsp.expdecay(n, .055) * .17
    elif kind == 'air':
        attack = _noise(.24, seed, 900, 6500, .01)
        body = _body(n, seed + 1, 175, .06) * .56 + _noise(.24, seed + 3, 320, 2600, .04) * .25
        tail = _noise(.24, seed + 2, 650, 3700, .045) * .16
    elif kind == 'claw':
        attack = _noise(.24, seed, 1000, 6100, .009)
        fibres = foley.crumple(n, 1400, seed + 1, lo=650, hi=4900, bands=4, grain=.0018)
        body = _norm(fibres) * dsp.expdecay(n, .04) * .36 + _body(n, seed + 3, 125, .055) * .35
        tail = _noise(.24, seed + 2, 200, 1900, .05) * .14
    elif kind == 'raven':
        attack = _noise(.24, seed, 1500, 5700, .007) * .8
        body = _norm(foley.wood(n, 0, 720, seed + 1, decay=.012, strike=.4)) * .28 + _body(n, seed + 3, 220, .035) * .22
        feathers = foley.whoosh(n, 0, .015, .17, seed + 2, f_lo=650, f_hi=3500, q=.65, flutter=.55, flutter_rate=30)
        tail = _norm(feathers) * .22
    elif kind == 'psychic':
        attack = _noise(.24, seed, 1000, 6900, .007)
        body = _body(n, seed + 1, 155, .06) * .5 + _norm(foley.knock(n, 0, seed + 3, f=980, decay=.008)) * .19
        tail = _noise(.24, seed + 2, 350, 2700, .055) * .2
    # Materials for the code-ready pipeline elements (anime_sfx.pipeline); the kinds above are unchanged.
    elif kind == 'fire':
        attack = _noise(.24, seed, 800, 6600, .011)
        body = _body(n, seed + 1, 120, .07) * .55 + _noise(.24, seed + 3, 180, 1500, .06) * .28
        tail = _norm(foley.crackle(n, 520, seed + 2, lo=1400, hi=5600, cluster=3, ring_q=1.4)) * dsp.expdecay(n, .05) * .2
    elif kind == 'ice':
        attack = _noise(.24, seed, 1700, 7200, .006)
        body = _norm(foley.glass(n, 0, 1450, seed + 1, decay=.06)) * .3 + _body(n, seed + 3, 210, .04) * .3
        tail = _norm(foley.crumple(n, 900, seed + 2, lo=1600, hi=6400, bands=4, grain=.0014)) * dsp.expdecay(n, .03) * .16
    elif kind == 'light':
        attack = _noise(.24, seed, 1300, 6400, .007) * .8
        body = _norm(foley.glass(n, 0, 980, seed + 1, decay=.05)) * .24 + _body(n, seed + 3, 190, .045) * .3
        tail = _noise(.24, seed + 2, 900, 4200, .05) * .15
    elif kind == 'poison':
        attack = _noise(.24, seed, 700, 5600, .01)
        body = _norm(dsp.lp(foley.splash(n, 0, seed + 1, size=.45, droplets=4, spread=.08), 4200)) * dsp.expdecay(n, .05) * .34 +             _body(n, seed + 3, 150, .05) * .3
        tail = _norm(foley.bubbles(n, 80, seed + 2, r_min=.8, r_max=3.0)) * dsp.expdecay(n, .04) * .13
    elif kind == 'terra':
        attack = _noise(.24, seed, 400, 2900, .012) * .7
        body = _body(n, seed + 1, 105, .075) * .65 + _norm(foley.knock(n, 0, seed + 3, f=330, decay=.025)) * .25
        tail = _noise(.24, seed + 2, 180, 1700, .055) * .16
    elif kind == 'dragonic':
        attack = _noise(.24, seed, 800, 4200, .008) * .75
        body = _body(n, seed + 1, 180, .065) * .45 + _norm(foley.glass(n, 0, 740, seed + 3, decay=.045)) * .25
        tail = _noise(.24, seed + 2, 400, 2100, .04) * .18
    elif kind == 'mythic':
        attack = _noise(.24, seed, 1200, 4300, .009) * .55
        body = _norm(foley.glass(n, 0, 1120, seed + 1, decay=.065)) * .25 + _body(n, seed + 3, 280, .07) * .3
        tail = _noise(.24, seed + 2, 650, 2700, .065) * .12
    elif kind == 'glass':
        attack = _noise(.24, seed, 1750, 5500, .006) * .65
        pane = dsp.lp(foley.glass(n, 0, 1720, seed + 1, decay=.033), 4800)
        body = _norm(pane) * .45 + _norm(foley.knock(n, 0, seed + 3, f=450, decay=.016)) * .28
        flecks = foley.crumple(n, 210, seed + 2, lo=1900, hi=4500, bands=3, grain=.0013)
        tail = _norm(flecks) * dsp.expdecay(n, .028) * .09
    elif kind == 'crownwake':
        attack = _noise(.24, seed, 500, 3300, .013) * .64
        growl = foley.creak(n, np.linspace(109, 63, n), seed + 1, formants=(275, 610, 1250), q=2.7,
                            roughness=.18, gain_env=dsp.ad(n, .006, .055))
        body = _body(n, seed + 3, 120, .045) * .48 + _norm(growl) * .31
        tail = _noise(.24, seed + 2, 750, 2900, .037) * .15
    else:
        raise ValueError('No crisp material for ' + kind)
    if blocked:
        attack = dsp.lp(attack, 3900) * .7
        body = dsp.lp(body, 1900) * .5
        body += _norm(foley.wood(n, 0, 570, seed + 7, decay=.025, strike=.2)) * .2
        tail *= .45
    return dsp.fade(attack, .0002, .025), dsp.fade(body, .001, .03), dsp.fade(tail, .002, .035)


def _position(cue, marker):
    if isinstance(marker, str):
        return 0.0 if marker == cue.phase else cue.at(getattr(cue.score.tl, marker))
    if isinstance(marker, tuple):
        if marker[0] == 'strike':
            return cue.at(cue.score.tl.strike_markers[marker[1]])
        return marker[1] if marker[0] == 'seconds' else cue.frame(marker[0], marker[1])
    return cue.at(marker)


def score(skill_id, kind, seed, arrangement, s=None):
    s = s if s is not None else SkillScore(skill_id)
    for phase, events in arrangement.items():
        cue = s.cue(phase)
        n = cue.n
        charge = phase == 'charge'
        release = phase == 'release'
        recovery = phase in ('recovery', 'status-exit')
        if charge or release:
            spectra = {'root': (220, 1400), 'focus': (650, 2300), 'leaf': (1000, 4000), 'thorn': (500, 2700),
                       'seed': (480, 2600), 'water': (1100, 4400), 'dash': (800, 3500), 'bolt': (450, 2300),
                       'air': (600, 4100), 'claw': (180, 1700), 'raven': (450, 2900), 'psychic': (350, 2100),
                       'fire': (300, 2200), 'ice': (900, 4200), 'light': (800, 3600), 'poison': (400, 2500),
                       'terra': (180, 1500), 'dragonic': (450, 2800), 'mythic': (650, 3100), 'glass': (1150, 4400),
                       'crownwake': (260, 1700)}
            lo, hi = spectra[kind]
            wind = foley.whoosh(n, .015, cue.length * (.88 if charge else .66), cue.length,
                               seed + 10, f_lo=lo, f_hi=hi, q=.6,
                               flutter=.35 if kind == 'raven' else .1, flutter_rate=27)
            if charge and skill_id in _EARTH_CHARGE_GRAINS:
                rate, low, high, grain = _EARTH_CHARGE_GRAINS[skill_id]
                friction = foley.crumple(n, rate, seed + 15, lo=low, hi=high, bands=6, grain=grain)
                friction *= dsp.swell(n, .015, cue.length * .80, cue.length)
                wind += _norm(friction)
            cue.add(_norm(wind), gain=.09 if charge else .18)
        audible = [(name, marker, verified) for name, marker, verified in events if verified]
        for index, (name, marker, verified) in enumerate(events):
            at = _position(cue, marker)
            if abs(at) < .00001:
                at = 0.0
            if not verified:
                cue.beat(name, at, verify=False)
                continue
            event_seed = seed + 100 * list(arrangement).index(phase) + index * 11
            attack, body, tail = _material(kind, event_seed, phase == 'block')
            if phase == 'impact':
                midrange = {'leaf': (650, 4200), 'focus': (600, 3400), 'root': (220, 2500), 'thorn': (500, 4100),
                            'seed': (400, 3100), 'water': (450, 4500), 'dash': (500, 4100), 'bolt': (180, 2700),
                            'air': (400, 3600), 'claw': (300, 3000), 'raven': (900, 4100), 'psychic': (380, 3300),
                            'fire': (220, 3000), 'ice': (600, 4400), 'light': (500, 3800), 'poison': (350, 3200),
                            'terra': (220, 2500), 'dragonic': (450, 3200), 'mythic': (650, 3400), 'glass': (850, 3600),
                            'crownwake': (260, 2200)}
                lo, hi = midrange[kind]
                # A wet slap needs a longer pressure body beneath its fine droplets.
                body += _noise(.24, event_seed + 1000, lo, hi, .075 if kind == 'water' else .038, .0015) * .8
                if skill_id == 'grass-quakeroot-ring':
                    # The woody snap leads the slower displacement of earth as the ring closes.
                    soil = _noise(.24, event_seed + 23, 230, 1800, .075, .009)
                    body += .85 * soil + .32 * _body(len(body), event_seed + 24, 185, .078)
            if charge:
                body *= .3; tail *= .25
                body *= dsp.expdecay(len(body), .016)
                tail *= dsp.expdecay(len(tail), .028)
            elif recovery:
                body *= .35; tail *= .5
                envelope = dsp.expdecay(len(attack), min(.025, max(.006, (cue.length - at) * .18)))
                attack *= envelope; body *= envelope; tail *= envelope
                if kind == 'crownwake':
                    strings = foley.wood(len(body), 0, 392, event_seed + 5, decay=.035, strike=.18)
                    strings += foley.wood(len(body), .065, 523, event_seed + 6, decay=.035, strike=.16)
                    body += dsp.lp(_norm(strings), 2600) * .24
            gain = .45 if charge else .32 if recovery else .75 if phase == 'release' else 1
            if any(word in name for word in ('chip', 'husk', 'boom ring', 'rings collapse')):
                gain *= .45
            if any(word in name for word in ('slam', 'smash')):
                body *= 1.45
            cue.hit(name, at, attack * (.4 if phase == 'impact' else .8), body, tail, gain=gain)
        if not audible:
            # Ambient recovery is still a finite material gesture, never a musical drone or a return movement.
            length = min(cue.length, .22)
            cue.add(_noise(length, seed + 900, 500, 2900, .045, .004), gain=.16)
        if release and not any(abs(_position(cue, marker)) < .00001 for _, marker, verified in events if verified):
            attack, body, tail = _material(kind, seed + 950)
            cue.hit('release', 0, attack * .5, body * .3, tail * .2, gain=.5)
        cue.notes = 'Crisp anime: ' + kind + '; dry material transients and short tails; authored ' + phase + ' markers'
        if s.tl.kind in (2, 3) and phase == 'impact':
            cue.trim = -1.5
        cue.tail_fade = .025 if phase in ('charge', 'release') else .06
    return s
