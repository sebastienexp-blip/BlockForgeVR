"""Outils de synthèse sonore (BlockForge VR) : filtres, enveloppes, voix à formants, réverbération."""
import numpy as np
from scipy import signal
import subprocess, os

SR = 44100
rng = np.random.default_rng(1234)
OUT = None


def t_axis(sec):
    return np.arange(int(sec * SR)) / SR


def noise(sec):
    return rng.standard_normal(int(sec * SR))


def pink(sec):
    n = int(sec * SR)
    w = rng.standard_normal(n)
    f = np.fft.rfft(w)
    k = np.arange(len(f)); k[0] = 1
    f /= np.sqrt(k)
    x = np.fft.irfft(f, n)
    return x / (np.abs(x).max() + 1e-9)


def brown(sec):
    x = np.cumsum(rng.standard_normal(int(sec * SR)))
    x = hp(x, 15)
    return x / (np.abs(x).max() + 1e-9)


def _sos(kind, f, order=2):
    nyq = SR / 2
    if kind == 'band':
        lo, hi = max(10, f[0]), min(nyq * 0.98, f[1])
        return signal.butter(order, [lo / nyq, hi / nyq], btype='band', output='sos')
    f = min(max(f, 10), nyq * 0.98)
    return signal.butter(order, f / nyq, btype=kind, output='sos')


def lp(x, f, order=2): return signal.sosfilt(_sos('low', f, order), x)
def hp(x, f, order=2): return signal.sosfilt(_sos('high', f, order), x)
def bp(x, lo, hi, order=2): return signal.sosfilt(_sos('band', (lo, hi), order), x)


def reson(x, f, q):
    """Résonateur (pic) à fréquence f."""
    b, a = signal.iirpeak(min(f, SR / 2 * 0.95) / (SR / 2), q)
    return signal.lfilter(b, a, x)


def tv_bandpass(x, fc, bw):
    """Passe-bande dont la fréquence centrale varie (fc tableau) : filtre d'état variable."""
    y = np.zeros_like(x)
    low = band = 0.0
    fcs = np.broadcast_to(fc, x.shape)
    q = np.broadcast_to(bw, x.shape)
    for i in range(len(x)):
        f = 2 * np.sin(np.pi * min(fcs[i], SR * 0.2) / SR)
        damp = min(2.0, q[i])
        high = x[i] - low - damp * band
        band += f * high
        low += f * band
        y[i] = band
    return y


def env(n, a, d, shape=1.0):
    """Attaque linéaire a (s), décroissance exponentielle d (constante de temps, s)."""
    t = np.arange(n) / SR
    e = np.exp(-np.maximum(t - a, 0) / max(d, 1e-4))
    if a > 0:
        e = np.where(t < a, (t / a) ** shape, e)
    return e


def adsr(n, a, d, s, r):
    t = np.arange(n) / SR
    T = n / SR
    e = np.ones(n) * s
    e[t < a] = t[t < a] / max(a, 1e-4)
    m = (t >= a) & (t < a + d)
    e[m] = 1 - (1 - s) * (t[m] - a) / max(d, 1e-4)
    m = t > T - r
    e[m] *= (T - t[m]) / max(r, 1e-4)
    return e


def fade(x, a=0.005, r=0.02):
    n = len(x)
    na, nr = int(a * SR), int(r * SR)
    if na > 0: x[:na] *= np.linspace(0, 1, na)
    if nr > 0: x[-nr:] *= np.linspace(1, 0, nr)
    return x


def norm(x, peak=0.89):
    m = np.abs(x).max()
    return x * (peak / m) if m > 0 else x


def mix(*parts):
    n = max(len(p) for p in parts)
    y = np.zeros(n)
    for p in parts: y[:len(p)] += p
    return y


def at(x, sec, total=None):
    """Décale x de sec secondes (zéros devant)."""
    pad = np.zeros(int(sec * SR))
    y = np.concatenate([pad, x])
    if total: y = np.pad(y, (0, max(0, int(total * SR) - len(y))))[:int(total * SR)]
    return y


def tailfade(x, frac=0.25):
    """Fondu doux sur la fin : aucune coupure brutale."""
    x = np.array(x, dtype=float)
    k = max(1, int(len(x) * frac))
    x[-k:] *= np.cos(np.linspace(0, np.pi / 2, k)) ** 2
    return x


def reverb(x, t60=1.2, wet=0.3, damp=4000, pre=0.01):
    x = tailfade(x, 0.2)
    n = int(t60 * SR)
    ir = rng.standard_normal(n) * np.exp(-6.9 * np.arange(n) / n)
    ir = lp(ir, damp)
    ir = np.concatenate([np.zeros(int(pre * SR)), ir])
    ir /= np.sqrt(np.sum(ir ** 2)) + 1e-9
    w = signal.fftconvolve(x, ir)[:len(x) + n]
    dry = np.pad(x, (0, len(w) - len(x)))
    return dry * (1 - wet) + w * wet * 0.6


def loopify(x, xf=0.6):
    """Boucle sans couture : la fin est fondue dans le début."""
    n = int(xf * SR)
    a, b = x[:n], x[-n:]
    w = np.linspace(0, 1, n)
    head = a * w + b * (1 - w)
    return np.concatenate([head, x[n:-n]])


def modal(freqs, decays, amps, sec, strike=0.002):
    """Synthèse modale : un objet qui résonne (métal, bois, verre)."""
    t = t_axis(sec)
    y = np.zeros_like(t)
    for f, d, a in zip(freqs, decays, amps):
        if f < SR / 2 * 0.95:
            y += a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6.28)) * np.exp(-t / d)
    y *= np.minimum(1, t / strike)
    return tailfade(y, 0.3)


def karplus(f, sec, decay=0.996, bright=0.5):
    """Corde pincée (arc)."""
    n = int(sec * SR)
    p = int(SR / f)
    buf = rng.uniform(-1, 1, p)
    y = np.zeros(n)
    for i in range(n):
        y[i] = buf[i % p]
        nxt = buf[(i + 1) % p]
        buf[i % p] = decay * 0.5 * (buf[i % p] + nxt)
    return y


# ───────────────────────── Voix (formants) ─────────────────────────
VOWELS = {
    'a': [(730, 90), (1090, 110), (2440, 160)],
    'e': [(530, 80), (1840, 120), (2480, 160)],
    'i': [(290, 60), (2250, 150), (2890, 200)],
    'o': [(570, 80), (840, 100), (2410, 160)],
    'u': [(320, 60), (870, 100), (2240, 160)],
    'oe': [(520, 90), (1190, 120), (2390, 170)],   # « euh »
    'm': [(260, 70), (1000, 300), (2200, 400)],    # nasal
}


def glottal(f0, n, jitter=0.01, shimmer=0.05, breath=0.05, creak=0.0):
    """Source vocale : train d'impulsions arrondies avec micro-variations."""
    f0 = np.broadcast_to(f0, (n,)).astype(float)
    jit = 1 + jitter * lp(rng.standard_normal(n), 30) * 8
    ph = np.cumsum(f0 * jit / SR)
    frac = ph % 1.0
    src = (1 - frac) ** 2 - 0.33           # rampe adoucie, riche en harmoniques
    if creak > 0:                          # voix « cassée » : une période sur deux plus faible
        src *= 1 - creak * ((np.floor(ph) % 2) * 0.8)
    amp = 1 + shimmer * lp(rng.standard_normal(n), 20) * 6
    src = src * amp + breath * rng.standard_normal(n)
    return src


def formant_filter(src, path, scale=1.0, nasal=0.0):
    """path : liste de (temps 0-1, voyelle) ; interpolation des formants le long du son."""
    n = len(src)
    y = np.zeros(n)
    times = np.array([p[0] for p in path])
    seg = 512
    out = np.zeros(n)
    zi = [None, None, None]
    for s0 in range(0, n, seg):
        s1 = min(n, s0 + seg)
        u = s0 / n
        k = np.searchsorted(times, u, side='right') - 1
        k = max(0, min(k, len(path) - 2)) if len(path) > 1 else 0
        if len(path) > 1:
            ta, tb = times[k], times[k + 1]
            w = 0 if tb == ta else min(1, max(0, (u - ta) / (tb - ta)))
            va, vb = VOWELS[path[k][1]], VOWELS[path[k + 1][1]]
        else:
            w, va, vb = 0, VOWELS[path[0][1]], VOWELS[path[0][1]]
        chunk = np.zeros(s1 - s0)
        for j in range(3):
            f = (va[j][0] * (1 - w) + vb[j][0] * w) * scale
            bw = (va[j][1] * (1 - w) + vb[j][1] * w) * scale
            f = min(f, SR / 2 * 0.9)
            r = np.exp(-np.pi * bw / SR)
            th = 2 * np.pi * f / SR
            b = [1 - r]
            a = [1, -2 * r * np.cos(th), r * r]
            if zi[j] is None: zi[j] = signal.lfilter_zi(b, a) * 0
            c, zi[j] = signal.lfilter(b, a, src[s0:s1], zi=zi[j])
            chunk += c * (1.0, 0.6, 0.35)[j]
        out[s0:s1] = chunk
    if nasal > 0:
        out = out * (1 - nasal) + lp(out, 400) * nasal * 2
    return out


def voice(sec, f0_points, path, scale=1.0, jitter=0.01, shimmer=0.05, breath=0.05, creak=0.0,
          vib=0.0, vibrate=6.0, nasal=0.0, a=0.03, r=0.12, noise_mix=0.0):
    """Voix complète : contour de hauteur (liste de (temps 0-1, Hz)), voyelles, enveloppe."""
    n = int(sec * SR)
    u = np.linspace(0, 1, n)
    tp = [p[0] for p in f0_points]; fp = [p[1] for p in f0_points]
    f0 = np.interp(u, tp, fp)
    if vib > 0:
        f0 = f0 * (1 + vib * np.sin(2 * np.pi * vibrate * u * sec))
    src = glottal(f0, n, jitter, shimmer, breath, creak)
    if noise_mix > 0:
        src = src * (1 - noise_mix) + rng.standard_normal(n) * noise_mix * 0.8
    y = formant_filter(src, path, scale, nasal)
    y *= adsr(n, a, 0.05, 0.9, r)
    return y


# ───────────────────────── Sortie ─────────────────────────
def save(rel, x, peak=0.89, tail=0.0):
    x = np.asarray(x, dtype=float)
    if tail: x = np.pad(x, (0, int(tail * SR)))
    x = norm(x, peak)
    if not rel.endswith('_loop'): x = fade(x, 0.0015, min(0.03, len(x) / SR * 0.2))     # (une boucle ne doit pas s'éteindre à la jointure)
    path = os.path.join(OUT, rel + '.ogg')
    os.makedirs(os.path.dirname(path), exist_ok=True)
    pcm = (np.clip(x, -1, 1) * 32767).astype(np.int16).tobytes()
    subprocess.run(['ffmpeg', '-y', '-loglevel', 'error', '-f', 's16le', '-ar', str(SR), '-ac', '1', '-i', '-',
                    '-c:a', 'libvorbis', '-q:a', '5', path], input=pcm, check=True)
    return path
