"""Génère tous les sons de BlockForge VR (synthèse physique, aucun enregistrement)."""
import sys
import numpy as np
import dsp
from dsp import *

dsp.OUT = sys.argv[1] if len(sys.argv) > 1 else 'out'
R = np.random.default_rng(99)


def U(a, b): return float(R.uniform(a, b))


# ════════════════════════ COMBAT ════════════════════════
def swish(sec, f_lo, f_hi, heavy=0.0):
    """Arme qui fend l'air : bruit filtré dont la fréquence monte puis redescend (effet de passage)."""
    n = int(sec * SR)
    u = np.linspace(0, 1, n)
    bell = np.sin(np.pi * u) ** 1.6
    fc = f_lo + (f_hi - f_lo) * np.sin(np.pi * np.clip(u * 1.1, 0, 1)) ** 2
    x = tv_bandpass(rng.standard_normal(n), fc, 0.28)
    low = lp(rng.standard_normal(n), 160 + 150 * (1 - heavy)) * (0.3 + heavy * 0.7)
    return (x + low * 0.5) * bell


for i in range(4):
    save(f'combat/swish_light_{i}', swish(U(0.2, 0.3), U(700, 900), U(2600, 3400)))
    save(f'combat/swish_heavy_{i}', swish(U(0.35, 0.48), U(250, 350), U(900, 1300), heavy=0.8))


def flesh_hit(power=1.0, sec=0.25):
    """Coup qui touche le corps : choc sourd + chair qui s'écrase."""
    n = int(sec * SR)
    t = t_axis(sec)
    thump = np.sin(2 * np.pi * (70 + 40 * np.exp(-t * 30)) * t) * np.exp(-t * (28 - power * 6))
    slap = bp(rng.standard_normal(n), 600, 3500) * np.exp(-t * 70)
    squish = bp(rng.standard_normal(n), 300, 1200) * np.exp(-t * 22) * (0.5 + 0.5 * np.sin(2 * np.pi * 37 * t))
    return thump * 1.2 + slap * 0.5 * power + squish * 0.35


for i in range(4):
    save(f'combat/punch_{i}', reverb(flesh_hit(U(0.7, 1.0)), 0.25, 0.08))
    save(f'combat/punch_heavy_{i}', reverb(flesh_hit(U(1.3, 1.6)) + lp(flesh_hit(1.5), 300), 0.3, 0.1))


def blade_cut():
    """Lame qui tranche : sifflement court, entaille humide, petit tintement de la lame."""
    sec = 0.45
    n = int(sec * SR)
    t = t_axis(sec)
    cut = hp(rng.standard_normal(n), 2500) * np.exp(-t * 35)
    wet = bp(rng.standard_normal(n), 400, 1800) * np.exp(-t * 14) * (1 + 0.6 * np.sin(2 * np.pi * 23 * t))
    ring = modal([3150, 5320, 7900], [0.08, 0.05, 0.03], [0.15, 0.08, 0.05], sec)
    return cut * 0.6 + wet * 0.7 + ring + flesh_hit(0.6, sec) * 0.6


for i in range(4):
    save(f'combat/slash_{i}', blade_cut())


def metal_clang(f0, sec=1.6, hard=1.0):
    """Choc métal contre métal : modes inharmoniques d'une barre + éclat du contact."""
    ratios = [1, 2.76, 5.40, 8.93, 13.34, 1.51, 3.9]
    freqs = [f0 * r * U(0.98, 1.02) for r in ratios]
    decays = [sec * 0.55, sec * 0.35, sec * 0.22, sec * 0.12, sec * 0.07, sec * 0.4, sec * 0.18]
    amps = [1, 0.7, 0.45, 0.3, 0.15, 0.5, 0.3]
    y = modal(freqs, decays, amps, sec * 2.2)
    n = len(y)
    click = hp(rng.standard_normal(n), 3000) * np.exp(-t_axis(sec * 2.2)[:n] * 120) * hard
    return reverb(y + click * 0.8, 0.8, 0.18)


for i in range(4):
    save(f'combat/clang_{i}', metal_clang(U(820, 1150)))
    save(f'combat/clank_light_{i}', metal_clang(U(1700, 2300), 0.5, 0.6))


def bone_crack():
    sec = 0.4
    n = int(sec * SR)
    t = t_axis(sec)
    y = np.zeros(n)
    for k in range(7):
        p = int(U(0, 0.06) * SR)
        g = hp(rng.standard_normal(600), 1500) * np.exp(-np.arange(600) / 60)
        y[p:p + 600] += g * U(0.4, 1)
    crunch = bp(rng.standard_normal(n), 200, 1500) * np.exp(-t * 18)
    return y + crunch * 0.7 + flesh_hit(1.2, sec) * 0.8


for i in range(3):
    save(f'combat/dismember_{i}', reverb(bone_crack(), 0.3, 0.1))

# Arc : corde qu'on tend (grincement par frottement), corde qui claque, flèche qui siffle, flèche qui se plante
def bow_creak(sec=0.9):
    n = int(sec * SR)
    y = np.zeros(n)
    tpos = 0.0
    while tpos < sec - 0.01:
        rate = 25 + 90 * (tpos / sec)                       # le frottement accélère en tirant
        tpos += U(0.6, 1.4) / rate
        p = int(tpos * SR)
        if p >= n - 400: break
        y[p] += U(0.4, 1.0) * (1 if R.random() < 0.5 else -1)
    y = reson(y, 420, 6) + reson(y, 1150, 9) * 0.6 + reson(y, 2600, 12) * 0.3
    return y * np.linspace(0.3, 1, n)


save('combat/bow_draw', bow_creak())


def bow_release():
    sec = 0.7
    s = karplus(98, sec) * np.exp(-t_axis(sec) * 5)
    thump = lp(rng.standard_normal(int(sec * SR)), 250) * np.exp(-t_axis(sec) * 30)
    sw = swish(0.18, 1500, 4500)
    return s + thump * 1.2 + np.pad(sw, (0, len(s) - len(sw))) * 0.5


for i in range(2):
    save(f'combat/bow_release_{i}', bow_release())
for i in range(3):
    save(f'combat/arrow_fly_{i}', swish(U(0.25, 0.35), U(1800, 2200), U(5000, 6500)) * 0.8)


def thunk(f=180):
    sec = 0.45
    t = t_axis(sec)
    body = modal([f, f * 2.3, f * 3.9], [0.09, 0.05, 0.03], [1, 0.5, 0.3], sec)
    click = hp(rng.standard_normal(len(t)), 1500) * np.exp(-t * 90)
    quiver = np.sin(2 * np.pi * 34 * t) * np.exp(-t * 9) * modal([f * 5.2], [0.25], [0.2], sec)
    return body + click * 0.6 + quiver


for i in range(3):
    save(f'combat/arrow_hit_{i}', thunk(U(150, 230)))

# Explosions
def explosion(dist=1.0):
    sec = 3.2
    n = int(sec * SR)
    t = t_axis(sec)
    boom = lp(rng.standard_normal(n), 220, 4) * env(n, 0.004, 0.55) * 3
    sub = np.sin(2 * np.pi * (60 * np.exp(-t * 1.5) + 28) * t) * env(n, 0.002, 0.7) * 1.5
    crack = hp(rng.standard_normal(n), 1200) * env(n, 0.001, 0.05) * (1.2 - dist * 0.8)
    debris = np.zeros(n)
    for k in range(120):
        p = int(U(0.1, 2.2) * SR)
        g = bp(rng.standard_normal(800), U(600, 2500), 6000) * np.exp(-np.arange(800) / U(40, 150))
        debris[p:p + 800] += g * U(0.02, 0.12) * np.exp(-p / SR * 1.2)
    rumble = lp(brown(sec), 90) * env(n, 0.05, 1.2) * 0.8
    y = boom + sub + crack + debris + rumble
    if dist > 1: y = lp(y, 1200 / dist)
    return reverb(y, 2.6, 0.35, 2500, 0.03)


save('combat/explosion_0', explosion())
save('combat/explosion_1', explosion())
save('combat/explosion_far', explosion(3.0))


def fuse(sec=2.0):
    n = int(sec * SR)
    y = hp(rng.standard_normal(n), 3000) * 0.25 * (0.7 + 0.3 * np.sin(2 * np.pi * 13 * t_axis(sec)))
    for k in range(int(sec * 40)):
        p = int(U(0, sec - 0.01) * SR)
        y[p:p + 200] += hp(rng.standard_normal(200), 2000) * np.exp(-np.arange(200) / 25) * U(0.5, 1.5)
    return loopify(y, 0.2)


save('combat/fuse_loop', fuse())

# ════════════════════════ BLOCS ════════════════════════
def grains(sec, count, f_lo, f_hi, dec_lo, dec_hi, spread, q=8):
    n = int(sec * SR)
    y = np.zeros(n)
    for k in range(count):
        p = int(min(U(0, spread) ** 1.5 / spread ** 0.5, sec - 0.06) * SR)
        f = U(f_lo, f_hi)
        L = int(0.06 * SR)
        g = np.sin(2 * np.pi * f * np.arange(L) / SR + U(0, 6)) * np.exp(-np.arange(L) / (U(dec_lo, dec_hi) * SR))
        g += hp(rng.standard_normal(L), f * 0.7) * np.exp(-np.arange(L) / 40) * 0.5
        y[p:p + L] += g * U(0.3, 1.0)
    return y


def stone_break():
    sec = 0.55
    t = t_axis(sec)
    thud = lp(rng.standard_normal(len(t)), 300) * env(len(t), 0.002, 0.05) * 1.5
    crack = hp(rng.standard_normal(len(t)), 1500) * env(len(t), 0.001, 0.015)
    return reverb(thud + crack + grains(sec, 45, 900, 4200, 0.004, 0.02, 0.35), 0.4, 0.12)


def wood_break():
    sec = 0.6
    t = t_axis(sec)
    snap = hp(rng.standard_normal(len(t)), 900) * env(len(t), 0.001, 0.02) * 1.3
    body = modal([210, 470, 830, 1290], [0.07, 0.05, 0.03, 0.02], [1, 0.6, 0.4, 0.2], sec)
    splinter = grains(sec, 25, 1200, 3500, 0.003, 0.012, 0.3)
    creak = reson(bow_creak(0.25), 600, 5)
    return reverb(snap + body + splinter * 0.7 + np.pad(creak, (0, len(t) - len(creak))) * 0.4, 0.35, 0.1)


def glass_break():
    sec = 1.1
    t = t_axis(sec)
    crash = hp(rng.standard_normal(len(t)), 2500) * env(len(t), 0.001, 0.04) * 1.4
    tinkle = np.zeros(len(t))
    for k in range(70):
        p = int(U(0, 0.7) ** 1.3 * SR)
        f = U(2800, 9000)
        L = int(0.25 * SR)
        g = modal([f, f * 1.58, f * 2.31], [U(0.03, 0.12), 0.04, 0.02], [1, 0.5, 0.3], 0.25)
        tinkle[p:p + L] += g[:max(0, min(L, len(t) - p))] * U(0.1, 0.5) * np.exp(-p / SR * 2.5)
    return reverb(crash + tinkle, 0.6, 0.15)


def soft_break(lo=300, hi=2500, sec=0.35):
    t = t_axis(sec)
    y = grains(sec, 60, lo, hi, 0.002, 0.008, 0.25) * 0.8
    y += bp(rng.standard_normal(len(t)), lo, hi) * env(len(t), 0.005, 0.08)
    return y


def leaves_break():
    sec = 0.5
    t = t_axis(sec)
    rustle = bp(rng.standard_normal(len(t)), 1800, 7000) * (np.abs(lp(rng.standard_normal(len(t)), 40)) * 6) * env(len(t), 0.01, 0.15)
    return rustle + grains(sec, 25, 2500, 6000, 0.002, 0.006, 0.3) * 0.4


for i in range(3):
    save(f'blocks/break_stone_{i}', stone_break())
    save(f'blocks/break_wood_{i}', wood_break())
    save(f'blocks/break_glass_{i}', glass_break())
    save(f'blocks/break_dirt_{i}', soft_break(250, 2200))
    save(f'blocks/break_sand_{i}', soft_break(800, 6000, 0.3))
    save(f'blocks/break_leaves_{i}', leaves_break())


def place(kind):
    sec = 0.25
    t = t_axis(sec)
    if kind == 'stone':
        y = lp(rng.standard_normal(len(t)), 900) * env(len(t), 0.001, 0.02) + modal([310, 780], [0.03, 0.02], [0.6, 0.3], sec)
    elif kind == 'wood':
        y = modal([240, 560, 1020], [0.05, 0.03, 0.02], [1, 0.5, 0.3], sec) + hp(rng.standard_normal(len(t)), 1500) * env(len(t), 0.001, 0.006)
    elif kind == 'glass':
        y = modal([1900, 3100, 4700], [0.08, 0.05, 0.03], [0.6, 0.4, 0.25], sec) + lp(rng.standard_normal(len(t)), 600) * env(len(t), 0.001, 0.015)
    else:
        y = lp(rng.standard_normal(len(t)), 500) * env(len(t), 0.002, 0.03) + soft_break(300, 1500, sec)[:len(t)] * 0.3
    return y


for k in ['stone', 'wood', 'glass', 'dirt']:
    for i in range(3):
        save(f'blocks/place_{k}_{i}', place(k))


def mining_hit(f):
    sec = 0.35
    t = t_axis(sec)
    tick = hp(rng.standard_normal(len(t)), 2000) * env(len(t), 0.0005, 0.008) * 1.2
    ring = modal([f, f * 2.4, f * 4.1], [0.06, 0.03, 0.02], [0.5, 0.3, 0.2], sec)
    chips = grains(sec, 8, 1500, 5000, 0.002, 0.006, 0.08) * 0.5
    return tick + ring + chips


for i in range(4):
    save(f'blocks/hit_stone_{i}', mining_hit(U(1700, 2600)))
    save(f'blocks/hit_wood_{i}', thunk(U(200, 320))[:int(0.3 * SR)])
    save(f'blocks/hit_dirt_{i}', soft_break(200, 1500, 0.2))

# ════════════════════════ PAS ════════════════════════
def step(kind):
    sec = 0.3
    t = t_axis(sec)
    n = len(t)
    heel = lp(rng.standard_normal(n), 250) * env(n, 0.003, 0.025) * 0.8
    if kind == 'grass':
        y = heel * 0.6 + bp(rng.standard_normal(n), 1500, 7000) * np.abs(lp(rng.standard_normal(n), 60)) * 5 * env(n, 0.01, 0.07)
    elif kind == 'stone':
        y = heel + hp(rng.standard_normal(n), 1800) * env(n, 0.001, 0.012) * 0.7 + at(hp(rng.standard_normal(int(0.05 * SR)), 2000) * env(int(0.05 * SR), 0.001, 0.008) * 0.4, 0.07, sec)
    elif kind == 'wood':
        y = heel * 0.6 + modal([190, 430, 880], [0.04, 0.03, 0.02], [0.7, 0.4, 0.2], sec)
    elif kind == 'sand':
        y = heel * 0.4 + grains(sec, 70, 1500, 6000, 0.001, 0.004, 0.12) * 0.6
    elif kind == 'snow':
        y = heel * 0.5 + bp(rng.standard_normal(n), 600, 4000) * (np.abs(lp(rng.standard_normal(n), 120)) * 6) * env(n, 0.02, 0.08)
    elif kind == 'gravel':
        y = heel * 0.5 + grains(sec, 40, 1000, 4500, 0.003, 0.01, 0.12)
    elif kind == 'water':
        y = splash(0.4, 0.25)[:n]
    return y


def bubble(f0, dec):
    sec = dec * 6
    t = t_axis(sec)
    f = f0 * (1 + 0.12 * t / sec * 6)  # la bulle monte en fréquence
    return np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t / dec)


def splash(sec=1.0, size=1.0):
    n = int(sec * SR)
    t = t_axis(sec)
    y = lp(rng.standard_normal(n), 3000) * env(n, 0.005, 0.08 * size) * 0.8
    y += bp(rng.standard_normal(n), 300, 1500) * env(n, 0.01, 0.15 * size) * 0.5
    for k in range(int(40 * size)):
        p = int(U(0, sec * 0.7) * SR)
        b = bubble(U(400, 1800), U(0.008, 0.03))
        L = min(len(b), n - p)
        if L > 0: y[p:p + L] += b[:L] * U(0.1, 0.4) * np.exp(-p / SR * 3)
    return y


for k in ['grass', 'stone', 'wood', 'sand', 'snow', 'gravel', 'water']:
    for i in range(5):
        save(f'steps/{k}_{i}', step(k))
for i in range(3):
    save(f'world/splash_{i}', reverb(splash(1.0, 1.0), 0.4, 0.1))

# ════════════════════════ VOIX ET CRÉATURES ════════════════════════
def zombie(i):
    sec = U(1.2, 1.9)
    v = voice(sec, [(0, U(70, 85)), (0.4, U(90, 105)), (1, U(55, 70))], [(0, 'm'), (0.25, 'oe'), (0.7, 'u'), (1, 'm')],
              scale=0.85, jitter=0.05, shimmer=0.25, breath=0.25, creak=0.7, a=0.15, r=0.35)
    rasp = bp(rng.standard_normal(len(v)), 300, 2000) * np.abs(v) * 2
    return reverb(v + rasp * 0.5, 0.5, 0.15)


for i in range(5):
    save(f'creatures/zombie_{i}', zombie(i))
for i in range(3):
    sec = 0.5
    save(f'creatures/zombie_hurt_{i}', voice(sec, [(0, 130), (0.3, 110), (1, 70)], [(0, 'a'), (1, 'oe')], 0.85, 0.06, 0.3, 0.3, 0.6, a=0.01, r=0.2))


def golem(i):
    sec = 1.4
    n = int(sec * SR)
    grind = lp(rng.standard_normal(n), 400) * (np.abs(lp(rng.standard_normal(n), 25)) * 5)
    groan = voice(sec, [(0, 45), (0.5, 55), (1, 40)], [(0, 'o'), (1, 'u')], 0.6, 0.03, 0.2, 0.15, 0.4, a=0.2, r=0.4)
    return reverb(grind * 0.7 + groan, 0.6, 0.2)


for i in range(3):
    save(f'creatures/golem_{i}', golem(i))


def skeleton_rattle():
    sec = 0.6
    y = np.zeros(int(sec * SR))
    for k in range(18):
        p = int(U(0, 0.5) * SR)
        g = modal([U(1800, 3200), U(4000, 5500)], [0.012, 0.008], [1, 0.5], 0.05)
        y[p:p + len(g)] += g[:len(y) - p] * U(0.3, 1)
    return y


for i in range(3):
    save(f'creatures/skeleton_{i}', skeleton_rattle())


def human(kind, f0, i):
    if kind == 'hurt':
        sec = U(0.25, 0.4)
        return voice(sec, [(0, f0 * 1.15), (0.3, f0 * 1.25), (1, f0 * 0.85)], [(0, 'a'), (1, 'oe')], 1.0 if f0 < 180 else 1.15, 0.02, 0.1, 0.15, a=0.005, r=0.12)
    if kind == 'death':
        sec = 0.9
        return voice(sec, [(0, f0 * 1.3), (0.2, f0 * 1.35), (1, f0 * 0.6)], [(0, 'a'), (0.6, 'o'), (1, 'u')], 1.0 if f0 < 180 else 1.15, 0.03, 0.15, 0.2, creak=0.3, a=0.01, r=0.4)
    # « hmm » / « hein ? » des villageois
    sec = U(0.45, 0.7)
    contour = [[(0, f0), (0.5, f0 * 1.25), (1, f0 * 0.9)], [(0, f0 * 1.1), (1, f0 * 0.8)], [(0, f0 * 0.9), (0.6, f0 * 0.85), (1, f0 * 1.3)]][i % 3]
    return voice(sec, contour, [(0, 'm'), (0.5, 'm' if i % 2 == 0 else 'oe'), (1, 'm')], 1.0, 0.015, 0.06, 0.08, nasal=0.4, a=0.04, r=0.15)


for i in range(4):
    save(f'voices/male_hurt_{i}', human('hurt', U(110, 140), i))
    save(f'voices/female_hurt_{i}', human('hurt', U(210, 250), i))
    save(f'voices/villager_{i}', human('talk', U(110, 150), i))
    save(f'voices/villager_f_{i}', human('talk', U(200, 240), i))
for i in range(2):
    save(f'voices/male_death_{i}', human('death', 120, i))
    save(f'voices/female_death_{i}', human('death', 220, i))
for i in range(3):
    save(f'voices/player_hurt_{i}', human('hurt', U(125, 145), i))

# Animaux
def moo():
    return voice(U(1.3, 1.8), [(0, 95), (0.3, 120), (0.8, 105), (1, 80)], [(0, 'm'), (0.2, 'u'), (0.6, 'o'), (1, 'u')], 0.7, 0.02, 0.1, 0.12, a=0.12, r=0.3)


def baa():
    return voice(U(0.7, 1.0), [(0, 420), (0.2, 480), (1, 380)], [(0, 'e'), (0.4, 'a'), (1, 'e')], 1.3, 0.04, 0.4, 0.15, vib=0.06, vibrate=8, a=0.03, r=0.2)


def oink():
    parts = []
    for k in range(int(R.integers(2, 4))):
        v = voice(U(0.12, 0.2), [(0, 180), (1, 140)], [(0, 'm'), (1, 'oe')], 1.0, 0.08, 0.3, 0.3, nasal=0.7, a=0.01, r=0.05, noise_mix=0.3)
        parts.append(np.concatenate([v, np.zeros(int(U(0.05, 0.12) * SR))]))
    return np.concatenate(parts)


def cluck():
    parts = []
    for k in range(int(R.integers(3, 6))):
        v = voice(U(0.05, 0.09), [(0, U(550, 700)), (1, U(450, 550))], [(0, 'a'), (1, 'oe')], 1.8, 0.05, 0.2, 0.3, a=0.004, r=0.02, noise_mix=0.2)
        parts.append(np.concatenate([v, np.zeros(int(U(0.06, 0.15) * SR))]))
    return np.concatenate(parts)


def bark(big=1.0):
    parts = []
    for k in range(int(R.integers(1, 3))):
        v = voice(U(0.14, 0.22), [(0, 520 / big), (0.2, 600 / big), (1, 330 / big)], [(0, 'a'), (1, 'oe')], 1.2 / big, 0.06, 0.3, 0.35, a=0.006, r=0.06, noise_mix=0.25)
        parts.append(np.concatenate([v, np.zeros(int(U(0.12, 0.25) * SR))]))
    return reverb(np.concatenate(parts), 0.3, 0.1)


def meow():
    return voice(U(0.6, 0.9), [(0, 550), (0.35, 820), (1, 480)], [(0, 'i'), (0.4, 'a'), (1, 'u')], 1.6, 0.03, 0.1, 0.1, a=0.04, r=0.2)


def howl():
    return reverb(voice(2.4, [(0, 320), (0.25, 620), (0.8, 560), (1, 380)], [(0, 'u'), (0.3, 'o'), (1, 'u')], 1.1, 0.01, 0.05, 0.08, vib=0.012, vibrate=5, a=0.25, r=0.5), 1.8, 0.35)


def roar(f=85):
    sec = U(1.4, 1.9)
    v = voice(sec, [(0, f), (0.2, f * 1.4), (1, f * 0.7)], [(0, 'o'), (0.3, 'a'), (1, 'o')], 0.75, 0.08, 0.4, 0.4, creak=0.5, a=0.08, r=0.5, noise_mix=0.35)
    rasp = bp(rng.standard_normal(len(v)), 200, 1500) * np.abs(v) * 3
    return reverb(v + rasp, 0.9, 0.2)


def growl():
    sec = 1.1
    v = voice(sec, [(0, 70), (0.5, 80), (1, 65)], [(0, 'o'), (1, 'u')], 0.7, 0.1, 0.5, 0.4, creak=0.6, a=0.1, r=0.3, noise_mix=0.3)
    return v * (0.7 + 0.3 * np.sin(2 * np.pi * 28 * t_axis(sec)))


def neigh():
    return reverb(voice(1.2, [(0, 700), (0.15, 1150), (0.6, 800), (1, 380)], [(0, 'i'), (0.3, 'e'), (1, 'a')], 1.2, 0.02, 0.2, 0.2, vib=0.08, vibrate=13, a=0.03, r=0.3, noise_mix=0.15), 0.5, 0.15)


def quack():
    parts = []
    for k in range(int(R.integers(1, 4))):
        v = voice(0.22, [(0, 260), (1, 220)], [(0, 'a'), (1, 'e')], 1.4, 0.04, 0.2, 0.3, nasal=0.5, a=0.01, r=0.06, noise_mix=0.2)
        parts.append(np.concatenate([v, np.zeros(int(0.08 * SR))]))
    return np.concatenate(parts)


def trumpet():
    sec = 1.2
    n = int(sec * SR)
    u = np.linspace(0, 1, n)
    f0 = np.interp(u, [0, 0.2, 0.7, 1], [380, 720, 680, 420])
    ph = np.cumsum(f0) / SR
    saw = 2 * (ph % 1) - 1
    y = reson(saw, 1500, 3) + reson(saw, 2800, 4) * 0.6 + saw * 0.2
    return reverb(y * adsr(n, 0.05, 0.1, 0.9, 0.3) + hp(rng.standard_normal(n), 2000) * 0.05, 1.0, 0.25)


def whale():
    sec = 3.5
    t = t_axis(sec)
    u = t / sec
    f = np.interp(u, [0, 0.3, 0.7, 1], [180, 320, 140, 90])
    ph = 2 * np.pi * np.cumsum(f) / SR
    y = np.sin(ph) + 0.4 * np.sin(2 * ph) + 0.2 * np.sin(3.01 * ph)
    y *= adsr(len(t), 0.4, 0.2, 0.9, 0.8)
    return reverb(lp(y, 1200), 3.0, 0.5, 1500)


def frog():
    sec = 0.45
    t = t_axis(sec)
    pulses = (np.sin(2 * np.pi * 32 * t) > 0.3).astype(float)
    y = reson(pulses * rng.standard_normal(len(t)) + pulses, 260, 4) + reson(pulses, 900, 6) * 0.3
    return y * adsr(len(t), 0.02, 0.05, 0.9, 0.08)


def squeak():
    return voice(U(0.1, 0.18), [(0, 2200), (0.5, 2900), (1, 2000)], [(0, 'i'), (1, 'e')], 3.5, 0.02, 0.1, 0.1, a=0.01, r=0.05)


def hiss():
    sec = 0.9
    return bp(rng.standard_normal(int(sec * SR)), 3000, 9000) * adsr(int(sec * SR), 0.08, 0.1, 0.8, 0.3)


def bird_song(kind):
    """Chants d'oiseaux : sifflements modulés (merle mélodieux, moineau qui pépie, mésange à deux notes)."""
    syl = []
    if kind == 0:   # merle : phrases mélodiques
        for k in range(int(R.integers(4, 7))):
            sec = U(0.08, 0.18)
            t = t_axis(sec)
            f0, f1 = U(1600, 2800), U(1600, 3200)
            f = np.linspace(f0, f1, len(t)) + 150 * np.sin(2 * np.pi * U(20, 40) * t)
            s = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * t / sec) ** 2
            syl += [s, np.zeros(int(U(0.03, 0.09) * SR))]
    elif kind == 1:  # moineau : pépiements
        for k in range(int(R.integers(3, 7))):
            sec = U(0.04, 0.07)
            t = t_axis(sec)
            f = np.linspace(U(4500, 5500), U(3000, 3800), len(t))
            s = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.sin(np.pi * t / sec)
            syl += [s, np.zeros(int(U(0.06, 0.14) * SR))]
    else:            # mésange : « ti-tu ti-tu »
        for k in range(int(R.integers(3, 5))):
            for ff in (U(5000, 5600), U(3400, 3800)):
                sec = 0.07
                t = t_axis(sec)
                s = np.sin(2 * np.pi * ff * t) * np.sin(np.pi * t / sec) ** 2
                syl += [s, np.zeros(int(0.04 * SR))]
            syl.append(np.zeros(int(0.08 * SR)))
    y = np.concatenate(syl)
    return reverb(y, 1.2, 0.25, 6000)


def parrot():
    return voice(0.4, [(0, 900), (0.4, 1200), (1, 800)], [(0, 'a'), (1, 'e')], 1.8, 0.08, 0.4, 0.4, a=0.01, r=0.1, noise_mix=0.3)


def buzz(sec=2.0):
    t = t_axis(sec)
    f = 225 + 15 * np.sin(2 * np.pi * 0.7 * t)
    ph = np.cumsum(f) / SR
    saw = 2 * (ph % 1) - 1
    y = reson(saw, 700, 2) + saw * 0.3
    return loopify(y * (0.8 + 0.2 * np.sin(2 * np.pi * 9 * t)), 0.3)


def blub():
    return splash(0.4, 0.3)


animals = {
    'moo': moo, 'baa': baa, 'oink': oink, 'cluck': cluck, 'bark': bark, 'bark_big': lambda: bark(1.5), 'meow': meow,
    'howl': howl, 'roar': roar, 'roar_big': lambda: roar(65), 'growl': growl, 'neigh': neigh, 'quack': quack,
    'trumpet': trumpet, 'whale': whale, 'frog': frog, 'squeak': squeak, 'hiss': hiss, 'parrot': parrot, 'blub': blub,
}
for name, fn in animals.items():
    for i in range(3 if name not in ('whale', 'howl') else 2):
        save(f'animals/{name}_{i}', fn())
save('animals/buzz_loop', buzz())
for i in range(6):
    save(f'ambience/bird_{i}', bird_song(i % 3))

# ════════════════════════ AMBIANCES (boucles) ════════════════════════
def wind(sec=14, strength=1.0, whistle=0.0):
    n = int(sec * SR)
    t = t_axis(sec)
    gust = 0.55 + 0.45 * (np.sin(2 * np.pi * t / 7.0) * 0.6 + np.sin(2 * np.pi * t / 3.1 + 1) * 0.4)
    base = lp(pink(sec), 500 + 400 * strength) * gust
    air = bp(rng.standard_normal(n), 300, 1600) * 0.15 * gust ** 2
    y = base + air
    if whistle > 0:
        f = 900 + 400 * np.sin(2 * np.pi * t / 5.3)
        y += tv_bandpass(rng.standard_normal(n), f, 0.03) * whistle * gust ** 3 * 0.4
    return loopify(y, 1.5)


save('ambience/wind_loop', wind(14, 0.6))
save('ambience/high_wind_loop', wind(12, 1.0, whistle=1.0))


def rain(sec=10):
    n = int(sec * SR)
    y = lp(pink(sec), 6000) * 0.25 + hp(rng.standard_normal(n), 4000) * 0.08
    drops = np.zeros(n)
    for k in range(int(sec * 900)):
        p = int(U(0, sec - 0.01) * SR)
        L = 120
        drops[p:p + L] += hp(rng.standard_normal(L), U(1500, 5000)) * np.exp(-np.arange(L) / U(10, 30)) * U(0.05, 0.4)
    return loopify(y + drops, 1.0)


save('ambience/rain_loop', rain())


def thunder(far=1.0):
    sec = 6.0
    n = int(sec * SR)
    crack = hp(rng.standard_normal(n), 800) * env(n, 0.002, 0.08) * (1.3 / far)
    rumble = lp(brown(sec), 160 / far ** 0.3) * (np.abs(lp(rng.standard_normal(n), 3)) * 4) * env(n, 0.1, 2.2)
    return reverb(crack + rumble * 1.5, 3.5, 0.45, 1800, 0.05)


save('ambience/thunder_0', thunder(1.0))
save('ambience/thunder_1', thunder(2.0))


def crickets(sec=10):
    n = int(sec * SR)
    y = np.zeros(n)
    t = t_axis(sec)
    for c in range(7):
        f = U(4200, 5200)
        rate = U(14, 24)          # stridulations par seconde dans une phrase
        phrase = U(0.25, 0.6)
        period = U(0.9, 2.2)
        off = U(0, period)
        gate = (((t + off) % period) < phrase).astype(float)
        puls = (np.sin(2 * np.pi * rate * t) > 0.2).astype(float)
        y += np.sin(2 * np.pi * f * t) * gate * puls * U(0.05, 0.25)
    y = lp(y, 7000)
    y += lp(pink(sec), 300) * 0.04
    return loopify(reverb(y, 0.8, 0.3)[:n], 1.0)


save('ambience/crickets_loop', crickets())


def crowd(sec=14, excited=0.3):
    """Foule de l'arène : des dizaines de voix qui parlent en même temps, plus un fond de rumeur."""
    n = int(sec * SR)
    y = np.zeros(n)
    vowels = ['a', 'e', 'o', 'oe', 'i', 'u']
    for k in range(70):
        dur = U(0.3, 1.2)
        f0 = U(100, 160) if R.random() < 0.6 else U(190, 260)
        f0 *= 1 + excited * 0.3
        path = [(0, vowels[R.integers(0, 6)]), (0.5, vowels[R.integers(0, 6)]), (1, vowels[R.integers(0, 6)])]
        v = voice(dur, [(0, f0), (0.5, f0 * U(0.9, 1.25)), (1, f0 * U(0.8, 1.0))], path, 1.0 if f0 < 180 else 1.15, 0.02, 0.15, 0.2, a=0.05, r=0.15)
        p = int(U(0, sec - dur) * SR)
        y[p:p + len(v)] += v * U(0.1, 0.4)
    y = lp(y, 3500)
    bed = bp(pink(sec), 200, 2500) * 0.25
    return loopify(reverb(y + bed, 2.0, 0.4, 3000)[:n], 1.5)


save('ambience/crowd_loop', crowd())


def cheer():
    sec = 4.0
    n = int(sec * SR)
    y = np.zeros(n)
    for k in range(90):
        dur = U(1.2, 2.6)
        f0 = U(150, 260) if R.random() < 0.6 else U(260, 380)
        v = voice(dur, [(0, f0), (0.3, f0 * 1.3), (1, f0 * 0.9)], [(0, 'a'), (0.7, 'e'), (1, 'a')], 1.0, 0.03, 0.2, 0.3, vib=0.02, vibrate=5, a=0.2, r=0.6)
        p = int(U(0, 0.8) * SR)
        y[p:p + len(v)] += v[:n - p] * U(0.1, 0.4)
    y += hp(pink(sec), 1500) * 0.3 * adsr(n, 0.3, 0.5, 0.7, 1.5)   # applaudissements
    return reverb(lp(y, 5000), 2.2, 0.4, 3500)


save('ambience/crowd_cheer_0', cheer())
save('ambience/crowd_cheer_1', cheer())


def space_hum(sec=12):
    t = t_axis(sec)
    y = np.sin(2 * np.pi * 42 * t) * 0.4 + np.sin(2 * np.pi * 63.3 * t) * 0.25 + np.sin(2 * np.pi * 84.1 * t) * 0.15
    y *= 0.8 + 0.2 * np.sin(2 * np.pi * t / 6.0)
    shimmer = bp(pink(sec), 2500, 6000) * 0.04 * (0.5 + 0.5 * np.sin(2 * np.pi * t / 4.0))
    return loopify(y + shimmer + lp(brown(sec), 80) * 0.3, 1.5)


save('ambience/space_loop', space_hum())


def underwater(sec=10):
    n = int(sec * SR)
    y = lp(brown(sec), 250) * 0.8
    for k in range(int(sec * 3)):
        p = int(U(0, sec - 0.3) * SR)
        b = bubble(U(300, 900), U(0.01, 0.03))
        y[p:p + len(b)] += b[:n - p] * U(0.05, 0.2)
    return loopify(y, 1.0)


save('ambience/underwater_loop', underwater())


def fire(sec=4):
    n = int(sec * SR)
    y = lp(pink(sec), 900) * 0.25
    for k in range(int(sec * 25)):
        p = int(U(0, sec - 0.01) * SR)
        y[p:p + 300] += hp(rng.standard_normal(300), 1500) * np.exp(-np.arange(300) / U(15, 60)) * U(0.1, 0.8)
    return loopify(y, 0.4)


save('ambience/fire_loop', fire())

# ════════════════════════ INTERFACE ════════════════════════
def ui_click(f):
    sec = 0.06
    t = t_axis(sec)
    return np.sin(2 * np.pi * f * t) * np.exp(-t * 90) + hp(rng.standard_normal(len(t)), 3000) * np.exp(-t * 400) * 0.3


save('ui/click', ui_click(1800))
save('ui/hover', ui_click(2600) * 0.5)
save('ui/open', swish(0.25, 500, 2200) * 0.6 + np.pad(ui_click(1200), (0, int(0.25 * SR) - int(0.06 * SR))))
save('ui/close', swish(0.2, 1800, 600) * 0.6)
save('ui/pop', voice(0.1, [(0, 900), (1, 450)], [(0, 'u'), (1, 'o')], 2.0, 0.0, 0.0, 0.0, a=0.003, r=0.05))
save('ui/checkpoint', reverb(modal([880, 1318, 1760, 2637], [0.6, 0.5, 0.4, 0.3], [1, 0.7, 0.5, 0.3], 1.2), 1.0, 0.3))
save('ui/equip', metal_clang(1400, 0.4, 0.4))
print('ok')
