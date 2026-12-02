"""Sons des pouvoirs : souffle, décharge, charge d'énergie, rayon, électricité, flammes, gel, toile, téléportation,
cri sonique, tonnerre, arrêt du temps, sens d'araignée."""
import sys, numpy as np, dsp
from dsp import *
dsp.OUT = sys.argv[1]
R = np.random.default_rng(21)
def U(a, b): return float(R.uniform(a, b))


def whoosh():
    sec = 0.6; n = int(sec*SR); t = t_axis(sec)
    fc = 300 + 2500*np.sin(np.pi*t/sec)**2
    return reverb(tv_bandpass(rng.standard_normal(n), fc, fc*0.6) * env(n, 0.15, 0.4, 1.5), 0.3, 0.1)


def blast():
    sec = 0.5; n = int(sec*SR); t = t_axis(sec)
    zap = np.sin(2*np.pi*(1800*np.exp(-t*12) + 120)*t) * np.exp(-t*9)
    noise_ = bp(rng.standard_normal(n), 400, 5000) * np.exp(-t*14)
    thump = np.sin(2*np.pi*(80 + 60*np.exp(-t*20))*t) * np.exp(-t*10)
    return reverb(zap*0.7 + noise_*0.5 + thump*0.8, 0.5, 0.15)


def charge():
    sec = 1.0; n = int(sec*SR); t = t_axis(sec)
    f = 120 + 500*t/sec
    hum = np.sin(2*np.pi*np.cumsum(f)/SR) + 0.5*np.sin(2*np.pi*np.cumsum(f*2.01)/SR) + 0.25*np.sin(2*np.pi*np.cumsum(f*3.03)/SR)
    crackle = bp(rng.standard_normal(n), 2000, 8000) * (R.random(n) > 0.995) * 3
    return reverb((hum*0.5 + crackle*0.4) * env(n, 0.5, 0.2), 0.4, 0.15)


def beam():
    sec = 2.2; n = int(sec*SR); t = t_axis(sec)
    roar = lp(rng.standard_normal(n), 900) * 1.2 + bp(rng.standard_normal(n), 1000, 6000) * 0.4
    tone = np.sin(2*np.pi*180*t + 3*np.sin(2*np.pi*7*t)) * 0.5 + np.sin(2*np.pi*360*t) * 0.25
    return reverb((roar + tone) * adsr(n, 0.05, 0.2, 0.8, 0.6), 0.8, 0.2)


def zap():
    sec = 0.45; n = int(sec*SR); t = t_axis(sec)
    y = np.zeros(n)
    for k in range(int(U(8, 16))):
        p = int(U(0, 0.3)*SR); L = int(U(0.005, 0.03)*SR)
        if p+L < n: y[p:p+L] += hp(rng.standard_normal(L), 1500) * U(0.4, 1.0)
    buzz = np.sign(np.sin(2*np.pi*U(90, 140)*t)) * 0.2 * np.exp(-t*6)
    return reverb(y + buzz, 0.3, 0.1)


def thunder():
    sec = 2.5; n = int(sec*SR); t = t_axis(sec)
    crack = hp(rng.standard_normal(n), 800) * np.exp(-t*25) * 1.4
    rumble = lp(brown(sec), 220) * env(n, 0.05, 1.6) * 3
    return reverb(crack + rumble, 1.5, 0.3)


def flame():
    sec = 0.8; n = int(sec*SR); t = t_axis(sec)
    roar = bp(rng.standard_normal(n), 150, 1800) * (0.7 + 0.3*np.sin(2*np.pi*13*t))
    crackle = bp(rng.standard_normal(n), 2000, 7000) * (R.random(n) > 0.993) * 2.5
    return reverb((roar + crackle) * env(n, 0.08, 0.5), 0.3, 0.1)


def freeze():
    sec = 0.9; n = int(sec*SR); t = t_axis(sec)
    hiss = hp(rng.standard_normal(n), 3000) * env(n, 0.05, 0.6) * 0.5
    cr = np.zeros(n)
    for k in range(30):
        p = int(U(0, 0.7)*SR); L = 200
        if p+L < n: cr[p:p+L] += bp(rng.standard_normal(L), 2500, 9000) * np.exp(-np.arange(L)/30) * U(0.2, 0.8)
    tinkle = modal([U(3000, 4000), U(5200, 6000), U(7500, 8500)], [0.3, 0.2, 0.15], [0.15, 0.1, 0.08], sec)
    return reverb(hiss + cr + tinkle, 0.6, 0.15)


def web():
    sec = 0.35; n = int(sec*SR); t = t_axis(sec)
    thwip = bp(rng.standard_normal(n), 1200, 6000) * np.exp(-t*25) * (1 + np.sin(2*np.pi*(400 - 300*t/sec)*t))
    return reverb(thwip, 0.15, 0.05)


def teleport():
    sec = 0.7; n = int(sec*SR); t = t_axis(sec)
    sweep = np.sin(2*np.pi*np.cumsum(200 + 2400*(t/sec)**2)/SR) * env(n, 0.05, 0.5)
    shimmer = bp(rng.standard_normal(n), 3000, 9000) * env(n, 0.2, 0.4) * 0.3
    return reverb(sweep*0.6 + shimmer, 0.7, 0.25)


def sonic():
    sec = 1.2; n = int(sec*SR); t = t_axis(sec)
    tone = sum(np.sin(2*np.pi*f*t + U(0, 6)) for f in (220, 330, 445, 660, 890)) * 0.25
    tone *= (1 + 0.5*np.sin(2*np.pi*35*t))
    roar = bp(rng.standard_normal(n), 300, 4000) * 0.6
    return reverb((tone + roar) * env(n, 0.03, 0.9), 0.8, 0.2)


def timestop():
    sec = 1.6; n = int(sec*SR); t = t_axis(sec)
    down = np.sin(2*np.pi*np.cumsum(1200*np.exp(-t*3) + 60)/SR) * env(n, 0.02, 1.2)
    bell = modal([220, 553, 1037], [1.2, 0.8, 0.5], [0.5, 0.3, 0.2], sec)
    return reverb(down*0.5 + bell, 2.0, 0.4)


def sense():
    sec = 0.6; n = int(sec*SR); t = t_axis(sec)
    tone = (np.sin(2*np.pi*880*t) + np.sin(2*np.pi*1320*t)) * np.exp(-t*5) * (np.sin(2*np.pi*14*t) > 0)
    return reverb(tone * 0.5, 0.5, 0.2)


for name, fn, k in [('whoosh', whoosh, 3), ('blast', blast, 3), ('charge', charge, 2), ('beam', beam, 2), ('zap', zap, 3),
                    ('thunder', thunder, 2), ('flame', flame, 2), ('freeze', freeze, 2), ('web', web, 3), ('teleport', teleport, 2),
                    ('sonic', sonic, 1), ('timestop', timestop, 1), ('sense', sense, 1)]:
    for i in range(k):
        save(f'power/{name}_{i}', fn())
