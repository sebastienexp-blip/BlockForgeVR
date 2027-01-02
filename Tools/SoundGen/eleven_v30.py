"""Intègre les prises ElevenLabs de la v0.30 : décodage, silence du début retiré, mêmes volumes que les sons remplacés, variantes dérivées.
Usage : python3 eleven_v30.py <dossier des prises : combat__parry_0.bin…> <dossier Sounds du jeu> <dossier de sortie>"""
import sys, os, glob, re, subprocess
import numpy as np
from scipy import signal
SR = 44100
NEED = {'combat/bone_snap': 4, 'combat/bone_crunch': 3, 'combat/rib_crack': 3, 'combat/neck_snap': 3, 'combat/joint_creak': 3, 'combat/blade_deep': 3, 'combat/blade_flat': 3,
        'combat/blade_pull': 3, 'combat/parry': 3, 'voices/male_cough': 3, 'voices/female_cough': 3, 'world/body_fall': 4, 'world/body_knees': 2,
        'ambience/crowd_roar': 2, 'ambience/crowd_boo': 2, 'ambience/crowd_clap': 2, 'ambience/crowd_gasp': 2}


def load(p):
    r = subprocess.run(['ffmpeg', '-v', 'error', '-i', p, '-ac', '1', '-ar', str(SR), '-f', 'f32le', '-'], capture_output=True, check=True)
    return np.frombuffer(r.stdout, np.float32).astype(float)


def env(x, ms=5):
    k = max(1, int(SR * ms / 1000)); return np.sqrt(np.convolve(x * x, np.ones(k) / k, 'same') + 1e-12)


def loud(x):
    """Niveau perçu approché : moyenne quadratique de la partie audible."""
    e = env(x, 30); m = e > e.max() * 0.1; return float(np.sqrt(np.mean(x[m] ** 2)) + 1e-9)


def trim(x, crowd):
    x = signal.sosfilt(signal.butter(2, 28 / (SR / 2), 'high', output='sos'), x); e = env(x); pk = e.max(); idx = np.where(e > pk * (0.05 if crowd else 0.07))[0]
    a = max(0, idx[0] - int(SR * 0.004)); tail = np.where(e > pk * 0.006)[0][-1]; x = x[a:min(len(x), tail + int(SR * 0.05))].copy()
    f = min(len(x) // 3, int(SR * (1.2 if crowd else 0.06))); x[-f:] *= np.cos(np.linspace(0, np.pi / 2, f)) ** 2; h = int(SR * 0.002); x[:h] *= np.linspace(0, 1, h)
    return x, a / SR


def vary(x, k):
    """Variante : hauteur et couleur légèrement différentes."""
    r = [1.0, 0.925, 1.075, 0.96][k % 4]; n = int(len(x) / r); y = np.interp(np.arange(n) * r, np.arange(len(x)), x)
    f = [0, 1900, 900, 3200][k % 4]
    if f: b = signal.butter(1, f / (SR / 2), 'high', output='sos'); y = y + signal.sosfilt(b, y) * [0, -0.22, 0.25, 0.2][k % 4]
    return y


def level(y, ref):
    y = y * (ref / loud(y)); pk = np.abs(y).max()
    if pk > 0.89: y = np.where(np.abs(y) > 0.6, np.sign(y) * (0.6 + 0.29 * np.tanh((np.abs(y) - 0.6) / 0.29)), y)   # crêtes arrondies, jamais d'écrêtage
    return y


def first_hit(x, n=0, before=0.006, length=0.13):
    """Isole le n-ième craquement d'une prise."""
    e = env(x, 3); pk, _ = signal.find_peaks(e, height=e.max() * 0.3, distance=int(SR * 0.035)); c = pk[min(n, len(pk) - 1)]; a = max(0, c - int(SR * before)); y = x[a:a + int(SR * length)].copy(); f = int(SR * 0.05); y[-f:] *= np.linspace(1, 0, f) ** 2; return y


def assembled(raw):
    """Familles sans prise à elles : montées à partir d'autres prises (un craquement net + une courte traîne d'éclats, double choc sourd)."""
    g = lambda n: os.path.join(raw, n + '.bin'); r = {}
    if all(os.path.exists(g(n)) for n in ('combat__neck_snap_0', 'combat__neck_snap_1', 'combat__bone_crunch_0', 'combat__bone_crunch_1')):
        ns = load(g('combat__neck_snap_0')); cr = [trim(load(g('combat__bone_crunch_%d' % i)), False)[0] for i in (0, 1)]; l = []
        for i in range(4):
            c = first_hit(ns, i) if i < 3 else first_hit(load(g('combat__neck_snap_1')), 0, length=0.1); c = c / np.abs(c).max(); k = cr[i % 2]; o = int(SR * (0.05 + 0.07 * (i // 2))); t = k[o:o + int(SR * 0.28)].copy(); t = t / np.abs(t).max() * np.linspace(1, 0, len(t)) ** 1.6 * 0.38
            y = np.zeros(int(SR * 0.42)); y[:len(c)] += c; d = int(SR * 0.012); y[d:d + len(t)] += t; l.append(y)
        r['combat/bone_snap'] = l
    if os.path.exists(g('world__body_fall_1')):
        b = trim(load(g('world__body_fall_1')), False)[0]; lo = signal.butter(2, 2200 / (SR / 2), 'low', output='sos'); r['world/body_knees'] = [signal.sosfilt(lo, vary(b, k)) for k in (1, 3)]
    return r


if __name__ == '__main__':
    raw, snd, out = sys.argv[1:4]; made = assembled(raw)
    for fam, need in NEED.items():
        takes = sorted(glob.glob(os.path.join(raw, fam.replace('/', '__') + '_*.bin')))
        if not takes and fam not in made: print('%-24s pas encore de prise' % fam); continue
        crowd = 'crowd' in fam; old = [load(p) for p in sorted(glob.glob(os.path.join(snd, fam + '_[0-9].ogg')))]; ref = float(np.median([loud(o) for o in old]))
        cut = [trim(load(t), crowd) for t in takes] or [(y, 0.0) for y in made[fam]]
        for i in range(need):
            x, lead = cut[i % len(cut)]; rep = i // len(cut); y = level(vary(x, rep), ref); p = os.path.join(out, '%s_%d.ogg' % (fam, i)); os.makedirs(os.path.dirname(p), exist_ok=True)
            subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'f32le', '-ar', str(SR), '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '6', p], input=y.astype(np.float32).tobytes(), check=True)
            sp = np.abs(np.fft.rfft(y)); fq = np.fft.rfftfreq(len(y), 1 / SR); e = env(y)
            print('%-24s %d prise %d%s  durée %.2f  silence retiré %.2f  crête %.2f  niveau %.3f/%.3f  attaque %.0f ms  brillance %.0f Hz' % (fam, i, i % len(cut), ' dérivée' if rep else '', len(y) / SR, lead, np.abs(y).max(), loud(y), ref, 1000 * np.argmax(e) / SR, (sp * fq).sum() / sp.sum()))
