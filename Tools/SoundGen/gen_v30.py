"""Sons de la v0.30 (synthèse, aucun enregistrement) : os, lames, chutes, toux, moto volante, voitures, foule de l'arène."""
import numpy as np, os, sys
import dsp
from dsp import *
dsp.OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../Assets/BlockForge/Audio/Resources/Sounds')
R = dsp.rng = np.random.default_rng(3030)
only = sys.argv[1:]
def U(a, b): return R.uniform(a, b)
def want(k): return not only or any(o in k for o in only)
def sv(name, x, **k):
    if want(name): save(name, x, **k)
def nz(sec): return R.standard_normal(int(sec * SR))
def ev(y, x, sec, g=1.0):
    p = int(sec * SR); m = min(len(x), len(y) - p)
    if p >= 0 and m > 0: y[p:p + m] += x[:m] * g

def warm(x, k=2.4):
    """Saturation douce : le corps du son remonte par rapport au clic initial."""
    return np.tanh(x / (np.abs(x).max() + 1e-9) * k)

# ───────── Os ─────────
def snap(f=1900, body=420, hard=1.0):
    """Rupture sèche : clic très bref, l'os creux qui résonne, puis quelques éclats."""
    s = 0.16; t = t_axis(s)
    click = hp(nz(s), 2200) * np.exp(-t * 420) * 1.3
    tick = bp(nz(s), 700, 5200) * np.exp(-t * 130)
    res = modal([body * U(.95, 1.05), f * U(.95, 1.05), f * 1.71, f * 2.63], [.018, .012, .008, .005], [1.1, .9, .5, .35], s, .0004)
    return (click + tick * .8 + res * hard)
def splinters(sec, n, f0=1400, f1=4200, decay=7.0):
    y = np.zeros(int(sec * SR))
    for _ in range(n):
        p = sec * R.random() ** 2.1 * .85; ev(y, snap(U(f0, f1), U(350, 800), .5), p, U(.12, .5) * np.exp(-p * decay))
    return y
def wet(sec, lo=250, hi=1500, rate=34, d=14):
    t = t_axis(sec); g = np.clip(lp(nz(sec), rate) * 9, 0, 1.4); return bp(nz(sec), lo, hi) * g * np.exp(-t * d)
def thump(sec, f=62, d=22): t = t_axis(sec); return np.sin(2 * np.pi * (f * t + f * .6 / 30 * (1 - np.exp(-t * 30)))) * np.exp(-t * d)
def bone_snap():
    y = np.zeros(int(.62 * SR)); ev(y, snap(U(1500, 2100), U(330, 470), 1.2), 0, 1.25); ev(y, snap(U(2100, 2900), U(500, 700)), U(.011, .022), .7)
    ev(y, splinters(.3, 9), .02, .8); ev(y, wet(.45), .015, .55); ev(y, thump(.35, U(70, 90), 20), 0, .6)
    return reverb(y, .22, .1)
for i in range(4): sv(f'combat/bone_snap_{i}', warm(bone_snap(), 3.2))
def bone_crunch():
    y = np.zeros(int(.8 * SR)); ev(y, splinters(.5, 26, 900, 3200, 4), 0, 1); ev(y, wet(.7, 220, 1900, 42, 6), 0, .8); ev(y, thump(.4, 64, 16), 0, .45)
    return reverb(y, .25, .1)
for i in range(3): sv(f'combat/bone_crunch_{i}', warm(bone_crunch(), 2.6))
def neck():
    y = np.zeros(int(.9 * SR)); tt = 0
    for k in range(4): ev(y, snap(U(1100, 1600), U(260, 380), 1.0), tt, [.45, .6, 1.35, .7][k]); tt += [.05, .04, .016, 0][k] + U(0, .008)
    ev(y, splinters(.25, 7, 1200, 2600), .12, .6); ev(y, wet(.5, 200, 900, 26, 9), .09, .35); ev(y, thump(.4, 72, 16), .1, .5); return reverb(y, .25, .1)
for i in range(3): sv(f'combat/neck_snap_{i}', warm(neck(), 3.2))
def creak():
    """Articulation forcée : craquements de plus en plus serrés, ligaments qui grincent."""
    sec = .75; y = np.zeros(int(sec * SR)); tt = .02
    while tt < sec - .06: ev(y, snap(U(900, 1500), U(240, 420), .9), tt, .25 + .7 * (tt / sec) ** 1.5); tt += U(.02, .09) * (1.25 - tt / sec)
    t = t_axis(sec); ph = np.cumsum(110 + 95 * (t / sec) ** 2 + 18 * lp(nz(sec), 14) * 8) / SR; fr = (np.mod(ph, 1) < .07) * 1.0
    return y + reson(fr, 620, 7) * .25 * np.sin(np.pi * t / sec) + bp(nz(sec), 300, 900) * .08 * np.sin(np.pi * t / sec)
for i in range(3): sv(f'combat/joint_creak_{i}', creak())
def rib():
    y = np.zeros(int(.6 * SR)); ev(y, snap(U(850, 1150), U(210, 290), 1.2), .004); ev(y, snap(U(1000, 1400), U(240, 330)), U(.03, .05), .75)
    ev(y, thump(.5, 52, 13), 0, 1.2); ev(y, bp(nz(.3), 120, 700) * env(int(.3 * SR), .002, .045), 0, .7); return reverb(lp(y, 6500), .2, .08)
for i in range(3): sv(f'combat/rib_crack_{i}', warm(rib(), 2.4))

# ───────── Lames ─────────
def flesh(sec, d=11): t = t_axis(sec); return bp(nz(sec), 450, 4200) * (1 - np.exp(-t * 300)) * np.exp(-t * d) * (.7 + .3 * np.clip(lp(nz(sec), 60) * 6, -1, 1))
def blade_deep():
    y = np.zeros(int(.75 * SR)); ev(y, flesh(.32, 15), 0, .9); ev(y, thump(.4, U(58, 70), 15), .018, 1.3); ev(y, snap(U(1300, 1800), U(300, 420), 1), .03, .8); ev(y, splinters(.2, 5), .035, .5)
    ev(y, modal([2350 * U(.9, 1.1), 3900, 6100], [.16, .09, .05], [.16, .1, .06], .5), .006, .55); ev(y, wet(.55, 260, 1700, 30, 8), .05, .6); return reverb(y, .25, .1)
for i in range(3): sv(f'combat/blade_deep_{i}', warm(blade_deep(), 2.6))
def blade_flat():
    y = np.zeros(int(.9 * SR)); t = t_axis(.25); ev(y, bp(nz(.25), 700, 3600) * np.exp(-t * 62), 0, 1); ev(y, thump(.3, 88, 26), 0, .8)
    f = U(900, 1150); ev(y, modal([f, f * 2.76, f * 5.4, f * 1.5], [.28, .16, .08, .2], [.4, .28, .16, .2], .85), .001, .8); return reverb(y, .35, .12)
for i in range(3): sv(f'combat/blade_flat_{i}', blade_flat())
def blade_pull():
    sec = .5; n = int(sec * SR); u = np.linspace(0, 1, n); x = tv_bandpass(nz(sec)[:n], 900 + 2600 * u ** 1.4, .5) * np.sin(np.pi * np.clip(u * 1.15, 0, 1)) ** .8
    y = np.zeros(int(.85 * SR)); ev(y, x / (np.abs(x).max() + 1e-9), 0, .6); ev(y, wet(.5, 300, 1900, 38, 5), 0, .8); ev(y, modal([2700 * U(.94, 1.06), 4300, 7100], [.3, .2, .1], [.14, .1, .07], .45), .3, 1); return y
for i in range(3): sv(f'combat/blade_pull_{i}', blade_pull())
def parry():
    f = U(1250, 1700); rt = [1, 1.52, 2.76, 3.94, 5.4, 8.93]; y = modal([f * r * U(.985, 1.015) for r in rt], [.75, .5, .42, .28, .2, .1], [1, .6, .75, .4, .35, .25], 1.7, .0006)
    y += np.roll(modal([f * 1.02 * r for r in rt], [.5, .4, .3, .2, .15, .1], [.5] * 6, 1.7, .0006), int(.014 * SR)) * .7; t = t_axis(1.7)
    y += hp(nz(1.7), 3500) * np.exp(-t * 95) * 1.6; sc = bp(nz(1.7), 2800, 9000) * np.clip((t - .02) * 30, 0, 1) * np.exp(-np.maximum(t - .05, 0) * 16); return reverb(y + sc * .45, 1.0, .2)
for i in range(3): sv(f'combat/parry_{i}', parry())

# ───────── Corps qui tombent, toux ─────────
def fall():
    y = np.zeros(int(.95 * SR)); d = [0, U(.07, .11), U(.17, .25), U(.28, .36)]
    for k, p in enumerate(d): ev(y, thump(.35, U(44, 60) * (1 + .15 * k), 15 + 5 * k), p, [1.3, .8, .5, .3][k]); ev(y, bp(nz(.22), 90, 900) * env(int(.22 * SR), .003, .035), p, [.9, .6, .45, .3][k])
    c = bp(nz(.8), 1400, 5200) * np.clip(lp(nz(.8), 18) * 7, 0, 1) * np.exp(-t_axis(.8) * 5); ev(y, c, .01, .16); return reverb(y, .3, .1)
for i in range(4): sv(f'world/body_fall_{i}', fall())
def knees():
    y = np.zeros(int(.6 * SR))
    for p, g in ((0, 1), (U(.05, .09), .8)): ev(y, thump(.3, U(75, 95), 24), p, g); ev(y, bp(nz(.15), 200, 1800) * env(int(.15 * SR), .002, .02), p, g * .8)
    return reverb(y, .25, .1)
for i in range(2): sv(f'world/body_knees_{i}', knees())
def cough(fem):
    y = np.zeros(int(1.5 * SR)); p = .02
    for k in range(int(R.integers(2, 4))):
        d = U(.2, .3); f = U(210, 250) if fem else U(115, 140); v = voice(d, [(0, f * 1.5), (.25, f * 1.1), (1, f * .7)], [(0, 'a'), (.4, 'oe'), (1, 'oe')], 1.16 if fem else .98, .05, .3, .6, creak=.5, a=.004, r=.12, noise_mix=.55)
        v = v / (np.abs(v).max() + 1e-9); b = bp(nz(d), 500, 3600)[:len(v)] * env(len(v), .002, .03); ev(y, v * np.exp(-t_axis(d)[:len(v)] * 6) + b * .9, p, [1, .8, .6][k]); p += d + U(.06, .16)
    rasp = bp(nz(.5), 350, 1400) * np.clip(lp(nz(.5), 28) * 8, 0, 1) * np.sin(np.pi * t_axis(.5) / .5); ev(y, rasp, p, .22); return tailfade(y, .15)
for i in range(3): sv(f'voices/male_cough_{i}', cough(False)); sv(f'voices/female_cough_{i}', cough(True))

# ───────── Moto volante ─────────
def perio(n, shape): f = np.fft.rfftfreq(n, 1 / SR); s = shape(f) * np.exp(2j * np.pi * R.random(len(f))); s[0] = 0; x = np.fft.irfft(s, n); return x / np.std(x)
def bell(c, w): return lambda f: np.exp(-.5 * ((np.log2(np.maximum(f, 1)) - np.log2(c)) / w) ** 2)
if want('vehicle/hover_loop'):
    n = SR * 4; t = np.arange(n) / SR; x = np.zeros(n)
    for f, a, m in ((72, 1, .25), (72.5, .8, .5), (144, .55, .75), (216.25, .5, 1), (433, .22, 1.5), (866.5, .1, 2), (1299.75, .06, 2.5)): x += a * np.sin(2 * np.pi * f * t + .8 * np.sin(2 * np.pi * m * t))
    w = .5 + .5 * np.sin(2 * np.pi * 18 * t); x = np.tanh(x * .8) * (.8 + .2 * w) + .3 * perio(n, bell(1500, .7)) * (.7 + .3 * w) + .22 * perio(n, bell(260, .9)); save('vehicle/hover_loop', x / np.abs(x).max())
def sweep(sec, f0, f1, up=True, air=.5):
    t = t_axis(sec); u = t / sec; f = f0 * (f1 / f0) ** (u ** .7); ph = 2 * np.pi * np.cumsum(f) / SR; x = np.sin(ph) + .5 * np.sin(2.01 * ph) + .3 * np.sin(3.02 * ph); return np.tanh(x * .8) * np.sin(np.pi * np.clip(u, 0, 1)) ** .6 + tv_bandpass(nz(sec)[:len(t)], f * 4, .5) * .35 * air
sv('vehicle/hover_start', reverb(sweep(1.5, 45, 230), .5, .15)); sv('vehicle/hover_stop', reverb(sweep(1.3, 210, 40), .5, .15))
def boost():
    s = 1.4; t = t_axis(s); x = bp(nz(s), 180, 5200) * (1 - np.exp(-t * 60)) * np.exp(-t * 2.6) + .8 * thump(s, 48, 5) + .5 * sweep(s, 120, 420)[:len(t)] * np.exp(-t * 2); return np.tanh(x * 1.2)
for i in range(2): sv(f'vehicle/hover_boost_{i}', boost())

# ───────── Voitures ─────────
def engine(f, n, rough=.3):
    """Moteur 4 cylindres : explosions régulières dans un pot d'échappement (formants graves)."""
    t = np.arange(n) / SR; cyc = f; ph = t * cyc; x = np.zeros(n); amps = [1, .86, .95, .8]
    for c in range(4): q = np.mod(ph / 2 + c / 4, 1); x += amps[c] * np.exp(-q * 2 / cyc * 90 * cyc / 14) * np.sin(2 * np.pi * q * 2 / cyc * 105)
    y = np.real(np.fft.ifft(np.fft.fft(x) * 1)); w = perio(n, bell(900, 1.3)) * (.35 + .65 * np.abs(np.sin(np.pi * ph * 2))); return y / np.std(y) + rough * w
if want('vehicle/car_loop'):
    n = SR * 4; x = engine(28.0, n); X = np.fft.rfft(x); f = np.fft.rfftfreq(n, 1 / SR); g = 1 / (1 + (f / 900) ** 2) + .7 * bell(95, .35)(f) + .5 * bell(240, .3)(f) + .25 * bell(620, .4)(f); x = np.fft.irfft(X * g, n); x = np.tanh(x / np.std(x) * .42); save('vehicle/car_loop', x / np.abs(x).max())
def horn(f): s = .75; t = t_axis(s); x = sum(a * np.sign(np.sin(2 * np.pi * k * t)) for k, a in ((f, 1), (f * 1.26, .9))); return reverb(lp(bp(x, 280, 5200), 3600) * adsr(len(t), .012, .04, .92, .06), .5, .15)
for i, f in enumerate((392, 440, 349)): sv(f'vehicle/car_horn_{i}', horn(f))
def door(): y = np.zeros(int(.5 * SR)); ev(y, thump(.35, 84, 24), .03, 1.2); ev(y, bp(nz(.2), 180, 2400) * env(int(.2 * SR), .002, .018), .03, 1); ev(y, snap(2100, 620, .6), 0, .35); ev(y, snap(1700, 520, .6), .055, .3); return reverb(y, .25, .1)
for i in range(2): sv(f'vehicle/car_door_{i}', door())
def skid(): s = 1.0; t = t_axis(s); f = 980 + 130 * lp(nz(s), 9) * 10 - 160 * t; ph = 2 * np.pi * np.cumsum(f) / SR; x = (np.sin(ph) + .5 * np.sin(1.5 * ph + 1) + .35 * np.sin(2.02 * ph)) * (.7 + .3 * lp(nz(s), 45) * 7) + bp(nz(s), 900, 4200) * .8; return x * np.clip(t * 18, 0, 1) * np.clip((s - t) * 3, 0, 1)
for i in range(3): sv(f'vehicle/car_skid_{i}', skid())
def crash():
    y = np.zeros(int(1.6 * SR)); ev(y, thump(.6, 50, 9), 0, 1.5); ev(y, bp(nz(.5), 120, 3200) * env(int(.5 * SR), .002, .07), 0, 1.4)
    for k in range(7): f = U(300, 1900); ev(y, modal([f, f * 1.47, f * 2.3, f * 3.7], [.12, .09, .06, .04], [1, .7, .5, .4], .4), U(0, .22), U(.15, .5))
    for k in range(26): f = U(3200, 8800); ev(y, modal([f, f * 1.6], [.03, .02], [1, .5], .15, .0004), .05 + .9 * R.random() ** 2, U(.04, .16))
    return reverb(y, .5, .15)
for i in range(3): sv(f'vehicle/car_crash_{i}', warm(crash(), 2.4))

# ───────── Foule ─────────
def mass(sec, count, f_rng, path, contour, onset, dur, breath=.3, shout=.0):
    n = int(sec * SR); y = np.zeros(n)
    for k in range(count):
        fem = R.random() < .4; f0 = U(*f_rng) * (1.65 if fem else 1); d = U(*dur); v = voice(d, [(u, f0 * m * U(.96, 1.04)) for u, m in contour], path, U(1.1, 1.2) if fem else U(.95, 1.04), .03, .2, breath, vib=.015, vibrate=U(4, 6), a=U(.05, .18), r=min(.5, d * .4), noise_mix=shout)
        ev(y, v / (np.abs(v).max() + 1e-9), max(0, R.normal(onset, .12)), U(.15, .55) * U(.5, 1))
    y = hp(lp(y, 7500), 220); y /= np.std(y) + 1e-9
    e = np.sqrt(np.maximum(lp(y * y, 5), 0)); y = y + .5 * hp(y, 1200) + (.16 + shout) * e * bp(nz(sec), 1300, 6500)
    return warm(reverb(y / (np.abs(y).max() + 1e-9), 1.8, .4, 5200, .03), 1.8)
for i in range(2):
    sv(f'ambience/crowd_gasp_{i}', mass(2.6, 70, (125, 175), [(0, 'o'), (.6, 'o'), (1, 'u')], [(0, 1.25), (.3, 1.1), (1, .82)], .3, (.9, 1.7)))
    sv(f'ambience/crowd_boo_{i}', mass(3.6, 70, (95, 140), [(0, 'u'), (.15, 'o'), (1, 'u')], [(0, 1.0), (.3, 1.04), (1, .8)], .5, (1.6, 2.7)))
    sv(f'ambience/crowd_roar_{i}', mass(5.0, 110, (170, 250), [(0, 'a'), (.5, 'e'), (1, 'a')], [(0, .9), (.2, 1.35), (.7, 1.2), (1, .85)], .5, (1.8, 3.6), .45, .25))
def claps(sec, rate, people, sync):
    n = int(sec * SR); y = np.zeros(n); beat = 1 / rate
    for p in range(people):
        ph = R.normal(0, .02) if sync else U(0, beat); r = rate * (1 if sync else U(.8, 1.25)); g = U(.15, .6); f = U(900, 1900); k = bp(nz(.05), f * .6, f * 1.9) * env(int(.05 * SR), .0008, U(.005, .011)); tt = ph
        while tt < sec - .06:
            if tt >= 0: ev(y, k, tt + R.normal(0, .007), g * U(.7, 1.1))
            tt += 1 / r
    return y
if want('ambience/crowd_clap'):
    sv('ambience/crowd_clap_0', reverb(claps(4, 5.4, 60, False) * adsr(4 * SR, .4, .1, 1, 1.4), 1.3, .35)); sv('ambience/crowd_clap_1', reverb(claps(4, 2.2, 55, True) * adsr(4 * SR, .2, .1, 1, .5), 1.3, .35))

# ───────── Interface : missions, succès, analyse, crédits ─────────
def bellnote(f, sec, g=1.0, dec=1.0): return modal([f, f * 2, f * 2.76, f * 4.07, f * 5.4], [.5 * dec, .3 * dec, .2 * dec, .1 * dec, .06 * dec], [1, .35, .28, .14, .08], sec, .0008) * g
def seq(notes, sec, wet=.28):
    y = np.zeros(int(sec * SR))
    for p, f, g, d in notes: ev(y, bellnote(f, sec - p if sec - p > .2 else .2, g, d), p)
    return reverb(y, 1.2, wet)
sv('ui/mission', seq([(0, 392, .7, 1), (.11, 523.25, .8, 1), (.22, 659.25, .85, 1), (.36, 783.99, 1, 1.8), (.36, 1046.5, .5, 1.6), (.36, 523.25, .5, 1.6)], 1.9))
sv('ui/achievement', seq([(0, 880, .6, .8), (.07, 1108.7, .7, .8), (.14, 1318.5, .8, 1), (.24, 1760, 1, 2), (.24, 880, .5, 2), (.31, 2217.5, .4, 1.6)], 2.0, .35))
sv('ui/coins', sum_ := mix(*[at(bellnote(U(2100, 2500), .35, U(.5, 1), .35), .045 * k) for k in range(4)]))
sv('ui/buy', mix(at(bellnote(1568, .6, .9, .6), 0), at(bellnote(2093, .8, 1, .9), .09), at(bp(nz(.08), 1800, 6000) * env(int(.08 * SR), .001, .012), 0) * .5))
def tone(f, sec, a=.004, r=.03, k=.25): t = t_axis(sec); return (np.sin(2 * np.pi * f * t) + k * np.sin(4 * np.pi * f * t)) * adsr(len(t), a, .01, .85, r)
sv('ui/error', mix(tone(196, .13), at(tone(155.6, .24), .15)))
sv('ui/scan', mix(*[at(tone(900 + 130 * k, .035, .002, .012), .085 * k) * .8 for k in range(8)], bp(nz(.7), 2500, 5200) * .05 * np.sin(np.pi * t_axis(.7) / .7)))
sv('ui/scan_done', reverb(mix(tone(1320, .07), at(tone(1760, .07), .08), at(tone(2640, .22, .004, .15), .16)), .6, .2))

# ───────── Temple, gardien, coffre ─────────
def growl(sec, f0, f1, k=1.0):
    t = t_axis(sec); u = t / sec; f = f0 + (f1 - f0) * u + 5 * lp(nz(sec), 8) * 8; ph = np.cumsum(f) / SR; src = (np.mod(ph, 1) - .5) + .6 * (np.mod(ph * .5, 1) - .5) + .35 * nz(sec)
    y = reson(src, 190, 3) + .8 * reson(src, 420, 4) + .5 * reson(src, 900, 5) + .25 * reson(src, 2100, 6); return np.tanh(y / np.std(y) * .8 * k) * np.sin(np.pi * np.clip(u * 1.02, 0, 1)) ** .5
def stone(sec, d=3): t = t_axis(sec); g = np.clip(lp(nz(sec), 26) * 9, 0, 1.6); return (bp(nz(sec), 70, 900) * 1.2 + .35 * bp(nz(sec), 900, 3200)) * g * np.minimum(1, t * 12) * np.exp(-np.maximum(t - sec * .6, 0) * d * 3)
for i in range(2): sv(f'space/guardian_roar_{i}', warm(reverb(mix(growl(2.2, U(52, 60), 34), at(stone(1.6), .1) * .5, thump(1.5, 40, 3) * .6), 2.2, .35, 2600), 1.6))
sv('space/guardian_charge', reverb(mix(sweep(1.1, 70, 620) * .7, growl(1.1, 46, 74) * .4, *[at(bellnote(300 * 1.335 ** k, .5, .16, .5), .12 * k) for k in range(8)]), 1.2, .25))
def slam(): y = np.zeros(int(2.2 * SR)); ev(y, thump(1.6, 36, 3.2), 0, 1.6); ev(y, bp(nz(1), 60, 1600) * env(int(SR), .002, .16), 0, 1.3); ev(y, stone(1.3, 2), .05, .6); [ev(y, snap(U(700, 1500), U(180, 360), .5), .05 + R.random() ** 1.6 * 1.2, U(.1, .4)) for _ in range(24)]; return warm(reverb(y, 1.8, .25, 2600), 2)
for i in range(2): sv(f'space/guardian_slam_{i}', slam())
def bolt(): s = .42; t = t_axis(s); f = 1500 * np.exp(-t * 7) + 170; ph = 2 * np.pi * np.cumsum(f) / SR; x = np.sin(ph) + .5 * np.sin(1.503 * ph) + .25 * np.sign(np.sin(ph * .5)); return reverb(np.tanh(x * 1.2) * np.exp(-t * 7.5) + hp(nz(s), 2500) * np.exp(-t * 45) * .5 + thump(s, 70, 14) * .7, .5, .15)
for i in range(3): sv(f'space/bolt_{i}', bolt())
def ret(): y = np.zeros(int(1.4 * SR)); ev(y, parry()[:int(1.3 * SR)], 0, .7); ev(y, sweep(.5, 300, 1900), .01, .55); ev(y, thump(.4, 90, 12), 0, .7); return tailfade(y, .3)
for i in range(2): sv(f'space/bolt_parry_{i}', ret())
sv('space/chest_open', reverb(mix(stone(1.5, 2) * .9, at(thump(.5, 60, 9), 1.15) * .9, at(snap(1300, 330), 1.16) * .5, *[at(bellnote(f, 2.2, .22, 2.2), 1.2 + .07 * k) for k, f in enumerate((523.25, 659.25, 783.99, 987.77, 1174.7, 1568))]), 2.0, .35))
def drips(n, count, lo=700, hi=1900):
    y = np.zeros(n)
    for _ in range(count): d = .16; t = t_axis(d); f = U(lo, hi); q = np.sin(2 * np.pi * (f * t + f * 1.6 * t * t)) * np.exp(-t * 34); p = R.integers(0, n); m = len(q); idx = (p + np.arange(m)) % n; y[idx] += q * U(.15, 1)
    return y
def wrapverb(x, t60, damp):   # réverbération circulaire : la boucle reste parfaite
    n = len(x); m = min(n, int(t60 * SR)); ir = np.zeros(n); ir[:m] = R.standard_normal(m) * np.exp(-6.9 * np.arange(m) / m); ir = lp(ir, damp); ir /= np.sqrt((ir ** 2).sum()); return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir), n)
def tones(n, L): t = np.arange(n) / SR; T = n / SR; return sum(a * np.sin(2 * np.pi * round(f * T) / T * t + U(0, 6)) * (1 + m * np.sin(2 * np.pi * max(1, round(w * T)) / T * t + U(0, 6))) for f, a, m, w in L)
n14 = SR * 14
if want('space/temple_loop'): x = tones(n14, [(41, 1, .3, .14), (61.5, .7, .5, .21), (82.4, .45, .6, .09), (123, .2, .8, .3), (164.5, .1, .9, .17)]) * .5 + .35 * perio(n14, bell(140, .9)) + .5 * wrapverb(drips(n14, 11), 3, 4200) * 3; save('space/temple_loop', x / np.abs(x).max())
if want('space/station_loop'): x = tones(n14, [(60, 1, .05, .1), (120, .6, .05, .2), (180, .25, .1, .3), (240, .12, .2, .14), (1830, .012, .9, .2)]) * .35 + .4 * perio(n14, bell(420, 1.3)) + .12 * perio(n14, bell(2600, .8)) * (1 + .4 * np.sin(2 * np.pi * np.arange(n14) / n14 * 3)); save('space/station_loop', x / np.abs(x).max())
sv('space/beacon', reverb(mix(tone(740, .11), at(tone(740, .11), .18), at(tone(740, .11), .36), at(tone(554.4, .34), .56)) + .03 * hp(nz(.9), 2000), .9, .3))
sv('space/hatch', warm(reverb(mix(bp(nz(.9), 900, 6500) * env(int(.9 * SR), .01, .22) * .8, at(stone(.9, 2), .1) * .5, at(door(), .75)), .7, .2), 1.6))
def chirp(): y = np.zeros(int(.8 * SR)); p = 0; [(ev(y, (lambda d, a, b: (np.sin(2 * np.pi * np.cumsum(np.linspace(a, b, int(d * SR))) / SR) + .3 * np.sin(4 * np.pi * np.cumsum(np.linspace(a, b, int(d * SR))) / SR)) * adsr(int(d * SR), .004, .01, .8, .02))(U(.05, .13), U(900, 2600), U(900, 2900)), .02 + k * .13, U(.5, 1))) for k in range(int(R.integers(3, 6)))]; return reverb(y, .3, .12)
for i in range(4): sv(f'space/drone_{i}', chirp())
for i in range(2): sv(f'space/worm_roar_{i}', warm(reverb(mix(growl(2.8, U(38, 44), 24, 1.3), at(growl(1.6, 130, 74), .25) * .4, bp(nz(2.8), 200, 2600) * np.sin(np.pi * t_axis(2.8) / 2.8) * .3), 2.4, .35, 3000), 1.8))
if want('space/worm_loop'): n = SR * 6; x = 1.3 * perio(n, bell(48, .7)) * (1 + .35 * np.sin(2 * np.pi * np.arange(n) / SR * 3)) + .55 * perio(n, bell(260, 1)) * np.clip(1 + .8 * perio(n, bell(11, .6)), 0, 3) + .15 * perio(n, bell(1900, .9)); save('space/worm_loop', np.tanh(x * .6))
sv('space/gem', reverb(mix(snap(2600, 900, .6) * .5, *[at(bellnote(f, 1.3, .5, 1.3), .03 * k) for k, f in enumerate((1318.5, 1661.2, 1975.5, 2637))]), 1.4, .35))
sv('space/monolith', reverb(mix(tones(int(3.4 * SR), [(55, 1, .2, .5), (82.5, .8, .2, .7), (110, .7, .2, .4), (164.8, .5, .3, .9), (220, .4, .3, 1.1)]) * np.sin(np.pi * t_axis(3.4) / 3.4) ** .7 * .5, at(bellnote(440, 2.6, .5, 3), .3), at(bellnote(659.25, 2.2, .4, 3), .8)), 2.6, .4))

# ───────── Ambiances des planètes, panthéon ─────────
def gusts(n, k=5, depth=.6): t = np.arange(n) / n; g = sum(np.sin(2 * np.pi * (j * t) + U(0, 6)) / j for j in range(1, k + 1)); g = (g - g.min()) / (g.max() - g.min()); return 1 - depth + depth * g
def calls(n, count, make):
    y = np.zeros(n)
    for _ in range(count): q = make(); p = R.integers(0, n); idx = (p + np.arange(len(q))) % n; y[idx] += q * U(.25, 1)
    return y
def trill(): d = U(.25, .9); t = t_axis(d); f = U(1700, 4300); return np.sin(2 * np.pi * (f * t + 30 * np.sin(2 * np.pi * U(12, 34) * t) / 8)) * (.5 + .5 * np.sign(np.sin(2 * np.pi * U(14, 40) * t))) * np.sin(np.pi * t / d) ** .7 * .5
def croak(): d = U(.2, .5); return voice(d, [(0, U(70, 120)), (1, U(60, 95))], [(0, 'o'), (1, 'a')], 1.3, .03, .2, .2, creak=.7, a=.02, r=.1) * .9
def bubble(): d = U(.05, .14); t = t_axis(d); f = U(160, 520); return np.sin(2 * np.pi * (f * t + f * 3.2 * t * t)) * np.sin(np.pi * t / d)
def crackle(): return snap(U(1200, 3600), U(300, 900), .5) * .5
def pl(name, x):
    if want('planet/' + name): save('planet/' + name + '_loop', x / (np.abs(x).max() + 1e-9))
if want('planet/'):
    N = SR * 16
    pl('desert', perio(N, bell(330, .9)) * gusts(N) + .30 * perio(N, bell(3600, .8)) * gusts(N, 7, .9) + .25 * perio(N, bell(90, .7)))
    pl('ice', perio(N, bell(620, .35)) * gusts(N, 6, .85) * .8 + .5 * perio(N, bell(930, .12)) * gusts(N, 4, .95) + .3 * perio(N, bell(150, .8)) + .8 * wrapverb(calls(N, 22, crackle), 1.6, 5000) * 2)
    pl('jungle', .35 * perio(N, bell(260, 1)) + 1.1 * calls(N, 46, trill) + 2.2 * calls(N, 13, croak) + .25 * perio(N, bell(5200, .35)) * (.6 + .4 * np.sign(np.sin(2 * np.pi * 12 * np.arange(N) / SR))))
    pl('lava', 1.1 * perio(N, bell(58, .8)) * gusts(N, 6, .5) + .35 * perio(N, bell(420, .9)) * gusts(N, 9, .7) + 1.6 * calls(N, 90, bubble) + .8 * calls(N, 60, crackle))
    pl('toxic', .6 * perio(N, bell(210, 1)) * gusts(N) + 1.6 * calls(N, 130, bubble) + .5 * perio(N, bell(1400, .3)) * gusts(N, 5, .95) * .6)
    pl('crystal', .5 * tones(N, [(220, 1, .9, .12), (277.2, .7, .9, .19), (329.6, .7, .9, .07), (415.3, .5, .95, .25), (554.4, .35, .95, .31), (830.6, .2, .95, .14)]) + .35 * perio(N, bell(700, 1)) * gusts(N) + 1.2 * wrapverb(calls(N, 18, lambda: bellnote(U(1200, 3000), .7, .5, .6)), 2.5, 6000) * 2)
def choir():
    N = SR * 16; y = np.zeros(N)
    for f in (130.8, 196, 261.6, 329.6, 392): 
        for k in range(3): v = voice(16, [(0, f * U(.995, 1.005)), (1, f * U(.995, 1.005))], [(0, 'a'), (.5, 'o'), (1, 'a')], U(.95, 1.1), .004, .02, .06, vib=.006, vibrate=U(4.5, 5.6), a=.01, r=.01); y += v[:N] / (np.abs(v).max() + 1e-9) * (.6 if f > 300 else 1)
    w = int(1.5 * SR); u = np.linspace(0, 1, w); z = y.copy(); z[:w] = y[:w] * np.sqrt(u) + y[-w:] * np.sqrt(1 - u); z = z[:-w]; return wrapverb(lp(z, 2600), 2.8, 3200) + .25 * lp(z, 2600) / 6
if want('ambience/pantheon_loop'): x = choir(); save('ambience/pantheon_loop', x / np.abs(x).max())
print('v30 ok')
