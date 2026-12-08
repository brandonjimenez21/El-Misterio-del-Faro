# Sonidos del Puzle 3 (caldera). Uso: python blender/scripts/audio_caldera.py   (escribe en Assets/Resources/Caldera/)
import os, wave
import numpy as np

RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(RAIZ, "Assets", "Resources", "Caldera")
os.makedirs(OUT, exist_ok=True)
FS = 44100
rng = np.random.default_rng(12)


def t_(seg):
    return np.arange(int(seg * FS)) / FS


def banda(x, bajo, alto):
    """filtro paso banda suave en frecuencia"""
    X = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / FS)
    g = 1 / (1 + (bajo / np.maximum(f, 1e-3)) ** 4) / (1 + (f / alto) ** 4)
    return np.fft.irfft(X * g, len(x))


def ruido(seg, bajo, alto):
    y = banda(rng.standard_normal(int(seg * FS)), bajo, alto)
    return y / (np.abs(y).max() + 1e-9)


def poner(destino, sonido, en, vol=1.0):
    i = int(en * FS)
    n = min(len(sonido), len(destino) - i)
    if n > 0:
        destino[i:i + n] += sonido[:n] * vol


def golpe_metal(base, seg=0.7, caida=9.0):
    """campanazo sordo de hierro: parciales no armonicos + el choque"""
    t = t_(seg)
    y = np.zeros_like(t)
    for mult, amp, c in ((1.0, 1.0, 1.0), (2.32, 0.55, 1.5), (3.89, 0.3, 2.2), (5.4, 0.16, 3.0)):
        y += amp * np.sin(2 * np.pi * base * mult * t + rng.uniform(0, 6.28)) * np.exp(-t * caida * c)
    y += ruido(seg, 300, 3500) * np.exp(-t * 70) * 0.9
    return y * np.clip(t * 2000, 0, 1)


def burbuja(f0, seg=0.09):
    t = t_(seg)
    f = f0 * (1 + 1.4 * t / seg)
    return np.sin(2 * np.pi * np.cumsum(f) / FS) * np.sin(np.pi * t / seg) ** 2


def guardar(nombre, y, pico=0.8, fundido=0.01):
    y = y / (np.abs(y).max() + 1e-9) * pico
    n = int(fundido * FS)
    if n:
        r = np.linspace(0, 1, n)
        y[:n] *= r
        y[-n:] *= r[::-1]
    with wave.open(os.path.join(OUT, nombre + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(FS)
        w.writeframes((y * 32767).astype(np.int16).tobytes())
    print(nombre, round(len(y) / FS, 2), "s")


# ---- aceite: gorgoteo al verter y las ruedas que ceden con tres chasquidos de hierro
y = np.zeros(int(2.8 * FS))
t = 0.05
while t < 0.85:
    poner(y, burbuja(rng.uniform(190, 330), rng.uniform(0.06, 0.11)), t, rng.uniform(0.5, 0.9))
    t += rng.uniform(0.07, 0.12)
poner(y, ruido(0.9, 500, 2200) * np.sin(np.pi * t_(0.9) / 0.9), 0.02, 0.08)
for en, f, v in ((1.05, 210, 0.7), (1.55, 175, 0.55), (2.05, 240, 0.8)):
    poner(y, golpe_metal(f, 0.6, 11), en, v)
crujido = ruido(1.3, 90, 420) * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * 17 * t_(1.3)))) * np.sin(np.pi * t_(1.3) / 1.3)
poner(y, crujido, 1.1, 0.35)
guardar("Aceite_Engranajes", y, 0.75)

# ---- cerilla: raspado seco, chispazo y la llamarada grave
y = np.zeros(int(2.0 * FS))
t = t_(0.2)
granos = (rng.random(len(t)) > 0.985).astype(float) * rng.uniform(-1, 1, len(t))
poner(y, (banda(granos, 1500, 7000) * 3 + ruido(0.2, 2000, 8000) * 0.35) * np.sin(np.pi * t / 0.2) ** 0.7, 0.02, 0.6)
t = t_(0.35)
poner(y, ruido(0.35, 900, 5000) * np.exp(-t * 11) * np.clip(t * 90, 0, 1), 0.24, 0.45)
t = t_(1.4)
llama = ruido(1.4, 50, 500) * np.clip(t / 0.35, 0, 1) ** 2 * np.exp(-np.clip(t - 0.35, 0, None) * 3.2)
poner(y, llama, 0.5, 1.0)
guardar("Cerilla", y, 0.7)

# ---- fuego en bucle: rumor grave que respira + chasquidos sueltos de lena
L = 6.0
t = t_(L)
rumor = ruido(L, 40, 260) * (0.75 + 0.25 * np.sin(2 * np.pi * 3 * t / L) * np.sin(2 * np.pi * 7 * t / L))
y = rumor * 0.55 + ruido(L, 700, 2500) * 0.035
for _ in range(46):
    d = rng.uniform(0.004, 0.018)
    tt = t_(d)
    clic = ruido(d, rng.uniform(700, 1500), rng.uniform(3000, 6000)) * np.exp(-tt * 5 / d)
    poner(y, clic, rng.uniform(0.05, L - 0.1), rng.uniform(0.15, 0.7))
# union sin salto: el final se mezcla con el principio
n = int(0.4 * FS)
r = np.linspace(0, 1, n)
y[:n] = y[:n] * r + y[-n:] * (1 - r)
guardar("Fuego_Loop", y[:-n], 0.6, 0)

# ---- llave: tres dientes de carraca y un roce de hierro
y = np.zeros(int(0.55 * FS))
for i, en in enumerate((0.03, 0.13, 0.23)):
    poner(y, golpe_metal(520 + 40 * i, 0.16, 40), en, 0.6)
poner(y, ruido(0.4, 250, 1100) * np.sin(np.pi * t_(0.4) / 0.4), 0.02, 0.2)
guardar("Llave", y, 0.65)

# ---- vapor que escapa (la caldera "escupe")
t = t_(2.4)
y = ruido(2.4, 1200, 9000) * np.clip(t / 0.03, 0, 1) * np.exp(-t * 1.5) + ruido(2.4, 200, 900) * np.exp(-t * 3) * 0.5
poner(y, golpe_metal(95, 0.9, 6), 0.0, 1.1)
guardar("Vapor_Escape", y, 0.85)

# ---- presion lista: golpe seco de vapor, piston y la cadena que corre
y = np.zeros(int(3.2 * FS))
poner(y, golpe_metal(70, 1.4, 3.5), 0.0, 1.4)
t = t_(1.6)
poner(y, ruido(1.6, 900, 8000) * np.exp(-t * 2.6), 0.05, 0.6)
en = 0.7
while en < 2.1:
    poner(y, golpe_metal(rng.uniform(300, 520), 0.14, 38), en, rng.uniform(0.25, 0.45))
    en += rng.uniform(0.07, 0.11)
poner(y, golpe_metal(120, 1.0, 5), 2.15, 1.0)
guardar("Vapor_Golpe", y, 0.9)

# ---- subir la escala: manos y botas en los barrotes de hierro, uno tras otro
y = np.zeros(int(2.3 * FS))
for i in range(6):
    en = 0.05 + i * 0.34 + rng.uniform(-0.03, 0.03)
    poner(y, golpe_metal(230 + 25 * i + rng.uniform(-15, 15), 0.3, 20), en, rng.uniform(0.5, 0.8))
    poner(y, ruido(0.16, 90, 600) * np.exp(-t_(0.16) * 30), en, 0.8)          # el peso de la bota
    poner(y, ruido(0.18, 700, 2600) * np.sin(np.pi * t_(0.18) / 0.18), en + 0.17, 0.08)   # roce de la ropa
guardar("Subida_Escala", y, 0.75)

# ---- la trampilla se cierra: bisagra que chirria y golpe pesado
y = np.zeros(int(2.0 * FS))
t = t_(0.55)
f = 430 + 190 * t / 0.55 + 25 * np.sin(2 * np.pi * 13 * t)
poner(y, np.sign(np.sin(2 * np.pi * np.cumsum(f) / FS)) * np.sin(np.pi * t / 0.55) ** 0.5 * (0.6 + 0.4 * ruido(0.55, 5, 40)), 0.0, 0.09)
poner(y, golpe_metal(85, 1.4, 3.8), 0.55, 1.3)
poner(y, golpe_metal(310, 0.5, 14), 0.57, 0.5)
poner(y, golpe_metal(300, 0.2, 30), 0.82, 0.18)                               # rebote
guardar("Trampilla_Cierre", y, 0.9)

# ---- palanca del faro: carraca pesada, golpe y el gas que prende
y = np.zeros(int(3.0 * FS))
for i in range(7):
    poner(y, golpe_metal(380 + 18 * i, 0.12, 45), 0.04 + i * 0.07, 0.4)
poner(y, golpe_metal(80, 1.3, 4), 0.55, 1.3)
t = t_(1.7)
poner(y, ruido(1.7, 120, 1400) * np.clip(t / 0.12, 0, 1) * np.exp(-t * 2.4), 1.15, 0.9)
poner(y, ruido(1.7, 1800, 7000) * np.exp(-t * 4.0), 1.12, 0.25)
guardar("Palanca_Faro", y, 0.9)

# ---- mecanismo que gira la lente (bucle): zumbido grave y un diente cada medio segundo
seg = 4.0
t = t_(seg)
y = 0.35 * np.sin(2 * np.pi * 55 * t) + 0.18 * np.sin(2 * np.pi * 110 * t + 1.3) + ruido(seg, 60, 500) * 0.25
for i in range(8):
    poner(y, golpe_metal(260 if i % 2 else 310, 0.2, 30), 0.1 + i * 0.5, 0.35)
n = int(0.3 * FS)
r = np.linspace(0, 1, n)
y[:n] = y[:n] * r + y[-n:] * (1 - r)
guardar("Faro_Motor", y[:-n], 0.55, 0)

# ---- la trampilla se abre: cerrojo, bisagra oxidada que cede a tirones y tope
y = np.zeros(int(2.2 * FS))
poner(y, golpe_metal(240, 0.4, 14), 0.02, 0.8)
t = t_(1.35)
f = 300 + 260 * t / 1.35 + 40 * np.sin(2 * np.pi * 9 * t)
tirones = 0.55 + 0.45 * np.sign(np.sin(2 * np.pi * 3.2 * t))
poner(y, np.sign(np.sin(2 * np.pi * np.cumsum(f) / FS)) * np.sin(np.pi * t / 1.35) ** 0.5 * tirones * (0.7 + 0.3 * ruido(1.35, 5, 40)), 0.2, 0.12)
poner(y, ruido(1.35, 150, 900) * np.sin(np.pi * t / 1.35), 0.2, 0.25)
poner(y, golpe_metal(110, 0.7, 7), 1.55, 0.8)
guardar("Trampilla_Abre", y, 0.85)
