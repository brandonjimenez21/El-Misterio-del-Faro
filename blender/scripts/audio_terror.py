"""
Genera por codigo los sonidos de terror del juego (WAV 44.1 kHz estereo) en Assets/Audio/Terror/.
Sin voces ni musica: solo ruido filtrado, tonos y reverberacion. Semilla fija = siempre el mismo resultado.
Uso: python blender/scripts/audio_terror.py
"""
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Audio", "Terror")
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)


def t_(seg): return np.arange(int(seg * SR)) / SR
def banda(x, lo, hi, orden=2):
    if lo is None: sos = butter(orden, hi, "lp", fs=SR, output="sos")
    elif hi is None: sos = butter(orden, lo, "hp", fs=SR, output="sos")
    else: sos = butter(orden, [lo, hi], "bp", fs=SR, output="sos")
    return sosfilt(sos, x)
def ruido(seg): return rng.standard_normal(int(seg * SR))
def suave(x, hz):  # modulador lento aleatorio 0..1
    m = banda(rng.standard_normal(len(x)), None, hz, 1)
    m = (m - m.min()) / (m.max() - m.min() + 1e-9); return m

def reverb(x, seg=2.6, mezcla=0.35, brillo=3500):
    n = int(seg * SR); ir = ruido(seg) * np.exp(-np.arange(n) / SR * (6.9 / seg))
    ir = banda(ir, None, brillo, 1); ir /= np.abs(ir).sum() + 1e-9
    h = fftconvolve(x, ir)[: len(x)]
    return x * (1 - mezcla) + h * mezcla * 6

def estereo(x, ancho=0.0015):
    # pequeno retardo entre canales para que no sea mono
    d = int(ancho * SR); r = np.concatenate([np.zeros(d), x[:-d]]) if d else x
    return np.stack([x, r], axis=1)

def bucle(x, seg_xf=2.0):
    xf = int(seg_xf * SR); n = len(x) - xf
    y = x[:n].copy(); a = np.linspace(0, 1, xf)
    y[:xf] = x[:xf] * a + x[n:n + xf] * (1 - a)
    return y

def guardar(nombre, x, pico_db=-3.0):
    x = np.asarray(x, dtype=np.float64)
    if x.ndim == 1: x = estereo(x)
    x = x / (np.abs(x).max() + 1e-9) * 10 ** (pico_db / 20)
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2")
    with wave.open(os.path.join(OUT, nombre + ".wav"), "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())
    print("OK", nombre, round(len(x) / SR, 1), "s")


def semilla(n):
    global rng
    rng = np.random.default_rng(n)

def sumar(x, s, i):
    i = int(i)
    if i < 0 or i >= len(x): return
    m = min(len(s), len(x) - i); x[i:i + m] += s[:m]

def gota_agua(f0=None):
    """Gota real: un 'tic' seco al romper la superficie + 'bloop' cuyo tono SUBE rapido (resonancia de la burbuja)."""
    f0 = f0 or rng.uniform(380, 780)
    tt = np.arange(int(0.22 * SR)) / SR
    bloop = np.sin(2 * np.pi * np.cumsum(f0 * (1 + 2.6 * (1 - np.exp(-tt * 55)))) / SR) * np.exp(-tt * 20)
    tic = banda(ruido(0.012), 2500, 9000) * np.exp(-np.arange(int(0.012 * SR)) / SR * 400)
    g = bloop * 0.7; g[:len(tic)] += tic * 1.2
    return g

def crujido(d, grave=1.0):
    """Madera/hierro que cede: friccion a tirones (stick-slip) con pulsos irregulares pasados por resonancias."""
    n = int(d * SR); tt = np.arange(n) / SR
    tasa = rng.uniform(28, 85) * grave * (1 + 0.55 * np.sin(tt * rng.uniform(1.2, 3.0) + rng.uniform(0, 6)) + 0.25 * tt / d)
    fase = np.cumsum(tasa) / SR
    idx = np.where(np.diff(np.floor(fase)) > 0)[0]
    imp = np.zeros(n)
    imp[idx] = rng.uniform(0.35, 1.0, len(idx)) * (rng.random(len(idx)) > 0.12)
    base = rng.uniform(380, 700) * grave
    y = banda(imp, base * 0.92, base * 1.12) * 1.0 + banda(imp, base * 2.1, base * 2.5) * 0.7 + banda(imp, base * 3.9, base * 4.6) * 0.35
    y = banda(y, 120, 4500, 1)
    env = np.sin(np.pi * tt / d) ** 1.4 * (0.55 + 0.45 * suave(tt, 6.0))
    return y * env * 8

# ---------- 1. Interior del faro: torre de piedra hueca, goteo con eco, crujidos, viento por las grietas ----------
def torre_interior(dur=40.0):
    semilla(11)
    n = dur + 2; t = t_(n)
    viento = banda(ruido(n), 120, 420, 1) * (0.15 + 0.85 * suave(t, 0.1)) * 0.40           # soplo suave y lento, sin siseo
    viento += banda(ruido(n), 420, 1100, 1) * suave(t, 0.2) ** 3 * 0.04
    hueco = np.sin(2 * np.pi * 46 * t) * 0.05 + np.sin(2 * np.pi * 69.3 * t) * 0.03
    x = viento + hueco
    x += banda(ruido(n), 70, 220) * (0.3 + 0.7 * suave(t, 0.08)) * 0.14          # aire grave moviendose por la escalera
    x = reverb(x, 3.2, 0.45)
    return bucle(x)


# ---------- 3. Aparicion: golpe sordo + chirrido disonante que se corta de golpe ----------
def aparicion(dur=3.2):
    t = t_(dur); x = np.zeros_like(t)
    imp = np.sin(2 * np.pi * (55 * np.exp(-t * 3) + 28) * t) * np.exp(-t * 4.5) * 1.0
    x += imp
    fs = np.array([932, 987, 1397, 1480, 2217])                               # cluster disonante
    sw = np.clip(t / 1.4, 0, 1) ** 2.2 * (t < 1.4)                           # crece y se corta en seco
    for f in fs: x += np.sin(2 * np.pi * f * t * (1 + 0.004 * np.sin(t * 7))) * sw * 0.13
    x += banda(ruido(dur), 2500, 8000) * sw * 0.12
    x += banda(ruido(dur), 60, 220) * np.exp(-t * 2.2) * 0.35
    return reverb(x, 2.2, 0.3)


# ---------- 4. Temblor: tierra que se sacude, roca que rechina y escombros que caen ----------
def temblor(dur=5.6):
    semilla(23)
    t = t_(dur)
    env = np.clip(t / 0.7, 0, 1) ** 1.3 * np.where(t < 3.7, 1.0, np.exp(-(t - 3.7) * 1.5))
    agit = banda(rng.standard_normal(len(t)), 3, 13, 2); agit = 0.55 + 0.45 * np.abs(agit) / (np.abs(agit).max() + 1e-9) * 2   # sacudida irregular
    x = banda(ruido(dur), 20, 130, 3) * env * agit * 3.0
    x += banda(ruido(dur), 120, 520, 2) * env * agit * 1.2
    for _ in range(11):                                                   # golpes sordos de piedra contra piedra
        i = rng.uniform(0.2, dur - 1.6) * SR; tt = np.arange(int(0.3 * SR)) / SR
        sumar(x, np.sin(2 * np.pi * (52 * np.exp(-tt * 7) + 26) * tt) * np.exp(-tt * 12) * rng.uniform(0.6, 1.4) * env[min(int(i), len(env) - 1)], i)
    for _ in range(190):                                                  # escombros y gravilla
        i = rng.uniform(0.5, dur - 1.0) * SR; d = rng.uniform(0.01, 0.07)
        k = banda(ruido(d), rng.uniform(300, 1500), rng.uniform(2500, 7000)) * np.exp(-np.arange(int(d * SR)) / SR / d * 5)
        sumar(x, k * rng.uniform(0.08, 0.5) * env[min(int(i), len(env) - 1)] ** 1.2, i)
    sumar(x, crujido(2.4, 0.5) * 0.5 * 1.0, 0.3 * SR)                      # la roca cede
    sumar(x, crujido(1.6, 0.8) * 0.35, 2.2 * SR)
    return reverb(x, 1.8, 0.22, 2800)


# ---------- 5. Criatura marina (pulpo gigante): agua desplazada, ventosas, baba arrastrada y burbujas grandes ----------
def criatura(dur=8.0):
    semilla(37)
    t = t_(dur); sw = np.sin(np.pi * np.clip(t / dur, 0, 1)) ** 1.4
    x = banda(ruido(dur), 25, 380, 2) * sw * (0.6 + 0.4 * np.sin(2 * np.pi * 0.35 * t)) * 2.4      # masa de agua que se mueve
    x += banda(ruido(dur), 60, 500, 2) * np.exp(-((t - 3.6) / 1.4) ** 2) * 0.9      # una ola grande que se levanta y cae
    x += banda(ruido(dur), 400, 1600, 2) * np.exp(-((t - 4.3) / 0.9) ** 2) * 0.28   # chapoteo suave al final
    x = banda(x, None, 3200, 2)
    return reverb(x, 3.0, 0.35, 1800)


# ---------- 6. Presion: pitido agudo, latido amortiguado y silencio brusco ----------
def presion(dur=12.0):
    t = t_(dur); x = np.sin(2 * np.pi * 7200 * t) * 0.035 * np.clip(t / 2, 0, 1)
    x += np.sin(2 * np.pi * 4300 * t) * 0.012
    lat = np.zeros_like(t)
    for k in np.arange(0.8, dur - 2, 0.95):
        for off, a in [(0, 1.0), (0.2, 0.6)]:
            i = int((k + off) * SR); tt = np.arange(int(0.18 * SR)) / SR
            lat[i:i + len(tt)] += np.sin(2 * np.pi * 52 * tt) * np.exp(-tt * 22) * a
    x += lat * 0.9 * np.clip(t / 5, 0, 1)
    x *= np.where((t > dur - 2.2) & (t < dur - 0.9), 0.0, 1.0)                   # corte a silencio total
    x = reverb(x, 1.4, 0.12)
    return x


# ---------- 7. Viento de tormenta (exterior): rachas naturales sin tonos, para mezclar con lluvia y truenos ----------
def viento_tormenta(dur=50.0):
    semilla(51)
    n = dur + 2; t = t_(n)
    racha = lambda hz, pot: suave(t, hz) ** pot
    x = banda(ruido(n), 60, 220, 2) * (0.25 + 0.75 * racha(0.07, 1.5)) * 1.0           # cuerpo grave del viento
    x += banda(ruido(n), 220, 650, 2) * (0.1 + 0.9 * racha(0.11, 2.2)) * 0.8           # racha media que sube y baja
    x += banda(ruido(n), 650, 1500, 2) * (0.05 + 0.95 * racha(0.09, 3.0)) * 0.35       # silbido solo en las rachas fuertes
    x += banda(ruido(n), 1500, 3500, 1) * racha(0.13, 4.0) * 0.07
    x *= 0.8 + 0.2 * np.sin(2 * np.pi * 0.31 * t + np.cumsum(banda(ruido(n), None, 0.5, 1)) / SR * 40)
    return bucle(reverb(x, 1.2, 0.12, 3000), 3.0)


if __name__ == "__main__":
    # Aparicion_Stinger y Presion_Silencio ya estan aprobados y su resultado depende del orden del rng: no se regeneran.
    guardar("Torre_Interior_Loop", torre_interior(), pico_db=-9.0)
    guardar("Temblor_Retumbo", temblor())
    guardar("Criatura_Agua", criatura())
    guardar("Viento_Tormenta_Loop", viento_tormenta(), pico_db=-6.0)
