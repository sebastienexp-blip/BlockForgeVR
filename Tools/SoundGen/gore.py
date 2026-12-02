"""Sons du mode ultra gore : chair humide, os qui craquent, jets de sang, gouttes, viscères."""
import sys, numpy as np, dsp
from dsp import *
dsp.OUT = sys.argv[1]
R = np.random.default_rng(13)
def U(a, b): return float(R.uniform(a, b))


def wet_bubbles(n, rate, lo, hi, amp):
    """Petites bulles / clapotis : impulsions résonantes à fréquence montante (bruit de liquide épais)."""
    y = np.zeros(n)
    cnt = int(rate * n / SR)
    for _ in range(cnt):
        p = int(R.uniform(0, n - 1200))
        L = int(U(300, 1100))
        tt = np.arange(L) / SR
        f = U(lo, hi)
        y[p:p+L] += np.sin(2*np.pi*(f + f*0.8*tt/ (L/SR)) * tt) * np.exp(-tt*U(60, 140)) * U(0.3, 1.0)
    return y * amp


def squelch(power=1.0):
    """Lame ou coup qui ouvre la chair : déchirure humide, succion, liquide."""
    sec = 0.6; n = int(sec*SR); t = t_axis(sec)
    tear = bp(rng.standard_normal(n), 500, 4000) * env(n, 0.003, 0.08) * (1 + 0.7*np.sin(2*np.pi*U(25, 45)*t))
    suck = bp(rng.standard_normal(n), 180, 900) * env(n, 0.02, 0.18) * 0.7
    thump = np.sin(2*np.pi*(60 + 50*np.exp(-t*25))*t) * np.exp(-t*20) * 0.8 * power
    bub = wet_bubbles(n, 45, 250, 900, 0.35) * env(n, 0.03, 0.3)
    return reverb(tear*0.9*power + suck + thump + bub, 0.2, 0.06)


def bone_crack():
    """Os qui se brise : claquement sec, éclats, craquement grave."""
    sec = 0.4; n = int(sec*SR); t = t_axis(sec)
    y = np.zeros(n)
    snap = hp(rng.standard_normal(n), 1800) * np.exp(-t*160)
    y += snap * 1.1
    for k in range(int(U(5, 10))):
        p = int(U(0.0, 0.07) * SR)
        L = 400
        y[p:p+L] += bp(rng.standard_normal(L), U(900, 2000), U(4000, 8000)) * np.exp(-np.arange(L)/U(20, 60)) * U(0.3, 0.9)
    body = modal([U(320, 420), U(900, 1150), U(1900, 2300)], [0.05, 0.03, 0.02], [0.5, 0.3, 0.2], sec)
    low = lp(rng.standard_normal(n), 260) * np.exp(-t*30) * 0.8
    return reverb(y + body + low + squelch(0.5)[:n]*0.35, 0.18, 0.05)


def spurt():
    """Jet de sang (pulsation artérielle) : liquide sous pression qui gicle."""
    sec = 0.5; n = int(sec*SR); t = t_axis(sec)
    jet = bp(rng.standard_normal(n), 900, 5000) * env(n, 0.01, 0.12, 1.4) * (1 + 0.5*np.sin(2*np.pi*U(18, 30)*t))
    gurgle = wet_bubbles(n, 70, 300, 1200, 0.4) * env(n, 0.02, 0.25)
    return reverb(jet*0.8 + gurgle, 0.15, 0.05)


def splat():
    """Gouttes / giclée qui s'écrasent au sol."""
    sec = 0.35; n = int(sec*SR); t = t_axis(sec)
    y = np.zeros(n)
    for k in range(int(U(6, 14))):
        p = int(U(0, 0.18) * SR)
        L = 900
        tt = np.arange(L) / SR
        y[p:p+L] += (bp(rng.standard_normal(L), 700, 4500) * np.exp(-tt*90) + np.sin(2*np.pi*U(500, 1300)*tt)*np.exp(-tt*120)*0.4) * U(0.2, 1.0)
    return reverb(y, 0.12, 0.04)


def guts():
    """Viscères qui glissent / s'échappent : bruit visqueux, succions."""
    sec = 1.1; n = int(sec*SR); t = t_axis(sec)
    slide = bp(rng.standard_normal(n), 150, 1100) * env(n, 0.08, 0.6) * (0.6 + 0.4*np.sin(2*np.pi*U(3, 6)*t))
    suck = np.zeros(n)
    for c in (U(0.05, 0.2), U(0.3, 0.5), U(0.6, 0.8)):
        p = int(c*SR); L = int(0.18*SR)
        suck[p:p+L] += bp(rng.standard_normal(L), 250, 1600) * env(L, 0.01, 0.12) * U(0.5, 1.0)
    bub = wet_bubbles(n, 55, 200, 700, 0.45) * env(n, 0.05, 0.8)
    thud = np.sin(2*np.pi*(55 + 30*np.exp(-t*12))*t) * np.exp(-t*9) * 0.5
    return reverb(slide*0.8 + suck + bub + thud, 0.25, 0.08)


def drip():
    """Une goutte épaisse qui tombe dans une flaque."""
    sec = 0.25; n = int(sec*SR); t = t_axis(sec)
    f = U(700, 1300)
    plop = np.sin(2*np.pi*(f + f*1.5*t)*t) * np.exp(-t*45)
    tick = bp(rng.standard_normal(n), 2000, 6000) * np.exp(-t*300) * 0.3
    return reverb(plop + tick, 0.12, 0.05)


def crush():
    """Crâne écrasé par un gros coup : fracture, chair écrasée, liquide."""
    sec = 0.7; n = int(sec*SR)
    return mix(bone_crack()*1.0, squelch(1.4)*0.9, splat()*0.5)


for i in range(4):
    save(f'combat/gore_squelch_{i}', squelch(U(0.8, 1.3)))
    save(f'combat/gore_bone_{i}', bone_crack())
    save(f'combat/gore_spurt_{i}', spurt())
    save(f'combat/gore_splat_{i}', splat())
for i in range(3):
    save(f'combat/gore_guts_{i}', guts())
    save(f'combat/gore_crush_{i}', crush())
    save(f'combat/gore_drip_{i}', drip())
