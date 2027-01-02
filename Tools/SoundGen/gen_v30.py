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
print('v30 ok')
