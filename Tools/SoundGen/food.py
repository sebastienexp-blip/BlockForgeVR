import sys, numpy as np, dsp
from dsp import *
dsp.OUT = sys.argv[1]
R = np.random.default_rng(7)
def U(a,b): return float(R.uniform(a,b))

def crunch():
    """Croquer une pomme : fracture nette de la chair (craquements secs) puis jus et mastication."""
    sec = 0.55; n = int(sec*SR); t = t_axis(sec)
    y = np.zeros(n)
    # éclatement initial : une rafale de micro-fractures
    for k in range(60):
        p = int((U(0, 0.07) ** 1.4) * SR * 2)
        L = 300
        g = bp(rng.standard_normal(L), U(1500, 3000), U(5000, 9000)) * np.exp(-np.arange(L)/U(15,50))
        y[p:p+L] += g * U(0.3, 1.0)
    # jus : bruit humide modulé
    wet = bp(rng.standard_normal(n), 600, 3500) * env(n, 0.02, 0.09) * (0.6 + 0.4*np.sin(2*np.pi*31*t)) * 0.4
    # mâchoire qui se referme
    thump = lp(rng.standard_normal(n), 220) * env(n, 0.005, 0.04) * 0.6
    # deux coups de mastication
    for c in (0.25, 0.4):
        for k in range(14):
            p = int((c + U(0, 0.05)) * SR)
            L = 250
            if p + L < n: y[p:p+L] += bp(rng.standard_normal(L), 1200, 5000) * np.exp(-np.arange(L)/30) * U(0.1, 0.35)
    return reverb(y + wet + thump, 0.15, 0.05)

def soft():
    """Mordre dans du pain / une banane : écrasement doux et mastication."""
    sec = 0.5; n = int(sec*SR); t = t_axis(sec)
    y = bp(rng.standard_normal(n), 300, 2500) * env(n, 0.01, 0.06) * 0.8
    y += lp(rng.standard_normal(n), 250) * env(n, 0.005, 0.05) * 0.5
    for c in (0.22, 0.36):
        p = int(c*SR); L = int(0.08*SR)
        if p + L < n: y[p:p+L] += bp(rng.standard_normal(L), 400, 2000) * env(L, 0.01, 0.025) * 0.5
    return y

def gulp():
    sec = 0.35; t = t_axis(sec)
    f = 180 + 300*np.exp(-t*12)
    y = np.sin(2*np.pi*np.cumsum(f)/SR) * env(len(t), 0.01, 0.06)
    y += lp(rng.standard_normal(len(t)), 400) * env(len(t), 0.005, 0.03) * 0.4
    return y

def heart():
    a = modal([1318, 1760, 2637], [0.35, 0.3, 0.25], [1, 0.6, 0.35], 0.8) * 0.8
    b = np.pad(modal([1046, 1568], [0.3, 0.25], [0.8, 0.4], 0.6), (int(0.1*SR), 0))
    return reverb(mix(a, b), 0.8, 0.25)

for i in range(4): save(f'world/eat_crunch_{i}', crunch())
for i in range(3): save(f'world/eat_soft_{i}', soft())
save('world/gulp_0', gulp())
save('ui/heart', heart())
print('ok')
