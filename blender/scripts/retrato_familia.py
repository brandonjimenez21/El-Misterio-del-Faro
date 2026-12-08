# Retrato al oleo de la familia (William, la madre de George y George de nino) para el cuadro torcido de la cabana.
# Cada figura se "esculpe" como un relieve (elipsoides) que despues se ilumina desde arriba a la izquierda, y al final se envejece.
# Uso: python blender/scripts/retrato_familia.py     (escribe Assets/Textures/Pistas/Retrato_Familia.png)
import os
import numpy as np
from PIL import Image, ImageFilter

RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(RAIZ, "Assets", "Textures", "Pistas", "Retrato_Familia.png")
W, H = 1040, 940
rng = np.random.default_rng(4)
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
LUZ = np.array([-0.55, -0.55, 0.62], np.float32); LUZ /= np.linalg.norm(LUZ)


def ruido(escala):
    gw, gh = int(W / escala) + 2, int(H / escala) + 2
    a = (rng.random((gh, gw)) * 255).astype(np.uint8)
    return np.asarray(Image.fromarray(a).resize((W, H), Image.BICUBIC), np.float32) / 255.0


def suave(m, r):
    return np.asarray(Image.fromarray((np.clip(m, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(r)), np.float32) / 255.0


def desenfocar(a, sigma):
    """desenfoque gaussiano de un mapa de alturas (Pillow no lo hace con numeros decimales)"""
    k = np.exp(-np.arange(-int(3 * sigma), int(3 * sigma) + 1) ** 2 / (2 * sigma * sigma)).astype(np.float32)
    k /= k.sum()
    r = len(k) // 2
    for eje in (0, 1):
        p = np.pad(a, [(r, r) if e == eje else (0, 0) for e in (0, 1)], mode="edge")
        a = sum(w * np.take(p, np.arange(i, i + a.shape[eje]), axis=eje) for i, w in enumerate(k))
    return a


def elipse(cx, cy, rx, ry, giro=0.0):
    """distancia normalizada (1 = borde) a una elipse girada"""
    c, s = np.cos(giro), np.sin(giro)
    dx, dy = xx - cx, yy - cy
    u, v = dx * c + dy * s, -dx * s + dy * c
    return np.sqrt((u / rx) ** 2 + (v / ry) ** 2)


def bulto(cx, cy, rx, ry, alto, giro=0.0):
    d = elipse(cx, cy, rx, ry, giro)
    return alto * np.sqrt(np.clip(1 - d * d, 0, 1)), np.clip((1 - d) * min(rx, ry) / 1.5 + 0.5, 0, 1)


def pintar(lienzo, altura, mascara, color, brillo=0.9, ambiente=0.28, borde=1.6):
    h = desenfocar(altura, 3.0)
    gy, gx = np.gradient(h)
    n = np.dstack([-gx, -gy, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    luz = ambiente + brillo * np.clip(n @ LUZ, 0, 1)
    c = np.array(color, np.float32)[None, None, :] * luz[..., None]
    c *= (0.9 + 0.2 * ruido(7))[..., None]                       # pincelada
    a = suave(mascara, borde)[..., None]
    return lienzo * (1 - a) + c * a


def mancha(lienzo, cx, cy, rx, ry, color, fuerza, giro=0.0, blur=4):
    m = suave((elipse(cx, cy, rx, ry, giro) < 1).astype(np.float32), blur)[..., None] * fuerza
    return lienzo * (1 - m) + np.array(color, np.float32)[None, None, :] * m


def hombros(lienzo, cx, cy, ancho, color, cuello_y):
    """busto: hombros caidos desde el cuello y el torso que sigue hasta salir del lienzo"""
    arriba = cy - 30
    dx = np.abs(xx - cx) / (ancho * 0.92)
    perfil = arriba + 175 * np.clip(dx, 0, 1.2) ** 2.6                       # linea de los hombros
    lado = ancho * (0.92 - 0.06 * np.clip((yy - arriba - 200) / 300, 0, 1))
    dentro = np.minimum(yy - perfil, lado - np.abs(xx - cx))
    m = np.clip(dentro / 2 + 0.5, 0, 1)
    h = 85 * np.sqrt(np.clip(dentro / 110, 0, 1) * (2 - np.clip(dentro / 110, 0, 1)))
    h = h + 22 * ruido(70) * (dentro > 0)                                    # pliegues de la tela
    return pintar(lienzo, h, m, color, 0.85, 0.22, 2.5)


def cara(lienzo, cx, cy, rx, ry, piel, vieja=0.0):
    # cuello
    h, m = bulto(cx, cy + ry * 0.95, rx * 0.5, ry * 0.55, rx * 0.4)
    lienzo = pintar(lienzo, h, m, [c * 0.8 for c in piel])
    h, m = bulto(cx, cy, rx, ry, rx * 0.8)
    mx, mm = bulto(cx, cy + ry * 0.42, rx * 0.74, ry * 0.58, rx * 0.62)      # mandibula
    h, m = np.maximum(h, mx), np.maximum(m, mm)
    for lado in (-1, 1):
        cuenca, _ = bulto(cx + lado * rx * 0.38, cy - ry * 0.07, rx * 0.30, ry * 0.15, rx * 0.17)
        h = h - cuenca
        pomulo, _ = bulto(cx + lado * rx * 0.46, cy + ry * 0.18, rx * 0.34, ry * 0.22, rx * 0.10)
        h = h + pomulo
        ceja, _ = bulto(cx + lado * rx * 0.36, cy - ry * 0.22, rx * 0.36, ry * 0.09, rx * 0.11)
        h = h + ceja
    nariz, _ = bulto(cx, cy + ry * 0.08, rx * 0.14, ry * 0.30, rx * 0.30)
    punta, _ = bulto(cx, cy + ry * 0.27, rx * 0.19, ry * 0.12, rx * 0.34)
    h = h + np.maximum(nariz, punta)
    lienzo = pintar(lienzo, h, m, piel, 0.82, 0.34)
    for lado in (-1, 1):                                                    # ojos, cejas y mejillas
        ex, ey = cx + lado * rx * 0.37, cy - ry * 0.07
        lienzo = mancha(lienzo, ex, ey, rx * 0.19, ry * 0.060, (150, 128, 112), 0.75, 0, 1.5)
        lienzo = mancha(lienzo, ex + 1, ey, rx * 0.085, ry * 0.058, (34, 24, 20), 0.95, 0, 1)
        lienzo = mancha(lienzo, ex - 2, ey - 2, 3, 3, (225, 210, 190), 0.8, 0, 0.7)
        lienzo = mancha(lienzo, ex, ey - ry * 0.062, rx * 0.22, ry * 0.022, (50, 32, 24), 0.85, lado * 0.05, 1.5)
        lienzo = mancha(lienzo, ex, ey - ry * 0.17, rx * 0.25, ry * 0.030, (70, 50, 36), 0.75, lado * 0.1, 3)
        lienzo = mancha(lienzo, cx + lado * rx * 0.5, cy + ry * 0.24, rx * 0.2, ry * 0.12, (150, 74, 56), 0.18, 0, 12)
        if vieja:
            lienzo = mancha(lienzo, ex, ey + ry * 0.11, rx * 0.2, ry * 0.018, (80, 52, 40), 0.4 * vieja, lado * 0.12, 2)
            lienzo = mancha(lienzo, cx + lado * rx * 0.34, cy + ry * 0.36, rx * 0.03, ry * 0.14, (80, 52, 40), 0.35 * vieja, lado * 0.5, 3)
    for lado in (-1, 1):
        lienzo = mancha(lienzo, cx + lado * rx * 0.10, cy + ry * 0.33, rx * 0.045, ry * 0.022, (60, 36, 28), 0.7, 0, 1.5)
    lienzo = mancha(lienzo, cx, cy + ry * 0.52, rx * 0.27, ry * 0.038, (112, 56, 48), 0.85, 0, 2)
    lienzo = mancha(lienzo, cx, cy + ry * 0.515, rx * 0.28, ry * 0.010, (55, 28, 24), 0.9, 0, 1)
    return lienzo


def mechones(lienzo, partes, color, brillo=0.8):
    h = np.zeros((H, W), np.float32); m = np.zeros((H, W), np.float32)
    for p in partes:
        a, b = bulto(*p[:4], p[4], p[5] if len(p) > 5 else 0.0)
        h, m = np.maximum(h, a), np.maximum(m, b)
    veta = np.asarray(Image.fromarray((rng.random((H // 22, W // 3)) * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC), np.float32) / 255.0
    return pintar(lienzo, h + (veta - 0.5) * 14 * (m > 0), m, color, brillo, 0.25, 2.2)


# ---------------------------------------------------------------- fondo: pared parda con un halo calido
fondo = np.zeros((H, W, 3), np.float32) + np.array([46, 36, 28], np.float32)
halo = np.exp(-(elipse(430, 300, 520, 430) ** 2))[..., None]
fondo += halo * np.array([58, 46, 30], np.float32)
fondo *= (0.75 + 0.5 * ruido(90))[..., None]
fondo *= (0.9 + 0.2 * ruido(14))[..., None]
im = fondo

# ---------------------------------------------------------------- madre (derecha, detras)
im = mechones(im, [(742, 330, 135, 165, 80), (742, 232, 82, 62, 60)], (70, 44, 26))
im = hombros(im, 750, 500, 215, (96, 44, 40), 470)
im = cara(im, 735, 352, 86, 112, (212, 170, 138))
im = mechones(im, [(692, 268, 78, 38, 36, -0.5), (782, 270, 72, 36, 36, 0.55), (650, 342, 24, 86, 28, 0.10), (822, 346, 22, 86, 28, -0.10)], (76, 48, 28))
h, m = bulto(742, 520, 60, 30, 18); im = pintar(im, h, m, (205, 192, 166))
h, m = bulto(742, 534, 13, 17, 14); im = pintar(im, h, m, (170, 134, 70), 1.2)

# ---------------------------------------------------------------- William (izquierda, el mas alto)
im = hombros(im, 305, 500, 255, (34, 44, 62), 450)
im = mechones(im, [(318, 282, 118, 122, 70)], (150, 142, 132))
im = cara(im, 318, 300, 98, 124, (196, 146, 112), vieja=1.0)
# barba y bigote canosos
im = mechones(im, [(318, 436, 92, 82, 62), (262, 392, 34, 70, 30, -0.35), (374, 392, 34, 70, 30, 0.35), (318, 484, 54, 50, 36)], (172, 164, 152))
im = mechones(im, [(290, 372, 44, 17, 20, -0.28), (346, 372, 44, 17, 20, 0.28)], (186, 178, 166))
im = mancha(im, 318, 389, 25, 5, (70, 40, 34), 0.8, 0, 1.5)
# gorra de marino
h, m = bulto(318, 192, 122, 60, 52); im = pintar(im, h, m, (28, 34, 48))
h, m = bulto(318, 226, 112, 20, 20); im = pintar(im, h, m, (20, 22, 30), 1.1)
h, m = bulto(322, 246, 92, 17, 22, 0.04); im = pintar(im, h, m, (14, 14, 16), 1.4)
h, m = bulto(318, 208, 17, 17, 12); im = pintar(im, h, m, (172, 138, 66), 1.2)
for lado in (-1, 1):
    h, m = bulto(318 + lado * 62, 535, 36, 98, 22, lado * 0.62); im = pintar(im, h, m, (44, 56, 78))
for k in range(3):
    h, m = bulto(352, 590 + k * 82, 13, 13, 12); im = pintar(im, h, m, (160, 128, 62), 1.3)
im = mancha(im, 262, 600, 14, 120, (16, 22, 34), 0.8, 0.45, 5)
im = mancha(im, 372, 578, 12, 100, (16, 22, 34), 0.7, -0.42, 5)

# ---------------------------------------------------------------- George de nino (delante, en el centro)
im = hombros(im, 540, 660, 160, (70, 76, 60), 640)
im = mechones(im, [(540, 536, 90, 96, 60)], (88, 56, 30))
im = cara(im, 540, 560, 72, 86, (220, 178, 146))
im = mechones(im, [(524, 492, 80, 38, 34, -0.18), (588, 508, 40, 32, 26, 0.6), (474, 542, 18, 44, 20, 0.15), (608, 542, 18, 42, 20, -0.15)], (96, 62, 34))
for lado in (-1, 1):
    h, m = bulto(540 + lado * 34, 676, 40, 20, 14, lado * 0.5); im = pintar(im, h, m, (200, 188, 164))

# mano grande de William sobre el hombro del nino
h, m = bulto(447, 700, 46, 30, 24, 0.35)
for k in range(4):
    a, b = bulto(472 + k * 5, 686 + k * 17, 36, 9.5, 12, 0.42); h, m = np.maximum(h, a), np.maximum(m, b)
im = pintar(im, h, m, (180, 130, 100))

# ---------------------------------------------------------------- oleo viejo: calido, craquelado, barniz amarillo y borde oscuro
img = Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(0.8))
im = np.asarray(img, np.float32)
gris = (im @ np.array([0.3, 0.59, 0.11], np.float32))[..., None]
im = im * 0.72 + gris * 0.28
im *= np.array([1.10, 1.0, 0.82], np.float32)
im *= (0.94 + 0.12 * ruido(3))[..., None]
# craquelado: bordes entre celdas
pts = rng.random((900, 2)) * [W, H]
peq_w, peq_h = W // 2, H // 2
py, px = np.mgrid[0:peq_h, 0:peq_w].astype(np.float32) * 2
d1 = np.full((peq_h, peq_w), 1e9, np.float32); d2 = d1.copy()
for x0, y0 in pts:
    d = np.hypot(px - x0, py - y0).astype(np.float32)
    d2 = np.minimum(d2, np.maximum(d1, d)); d1 = np.minimum(d1, d)
grieta = (np.asarray(Image.fromarray(((d2 - d1) < 1.6).astype(np.uint8) * 255).resize((W, H), Image.BILINEAR), np.float32) / 255.0)
grieta *= np.clip((ruido(120) - 0.35) * 2.5, 0, 1)
im *= (1 - 0.2 * grieta)[..., None]
vin = np.clip(1.25 - elipse(W / 2, H / 2, W * 0.66, H * 0.68) ** 2 * 0.75, 0.18, 1.0)
im *= vin[..., None]
Image.fromarray(np.clip(im * 1.08, 0, 255).astype(np.uint8)).save(OUT)
print("OK", OUT)
