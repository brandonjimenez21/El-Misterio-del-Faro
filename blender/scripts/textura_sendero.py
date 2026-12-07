# Textura de Sendero_Mesa: tierra pisada con borde irregular que se difumina (alfa) y huellas de botas alternadas. Salida: Assets/Textures/Pistas/Sendero_Mesa.png
# Repite cada 4 m a lo largo (v): el ruido es periodico en v para que no se vea la costura.
import numpy as np, os
from PIL import Image, ImageFilter
W, H = 256, 1024
rng = np.random.default_rng(4)
u = np.linspace(0, 1, W)[None, :].repeat(H, 0)
v = np.linspace(0, 1, H, endpoint=False)[:, None].repeat(W, 1)

def ruido_periodico(escala_u, escala_v, semilla):
    r = np.random.default_rng(semilla)
    g = r.random((escala_v + 1, escala_u + 1))
    g[-1] = g[0]
    im = Image.fromarray((g * 255).astype(np.uint8)).resize((W, H), Image.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255.0

n1 = ruido_periodico(6, 8, 1)
n2 = ruido_periodico(18, 24, 2)
centro = np.abs(u - 0.5) * 2                          # 0 en el eje, 1 en el borde
borde = centro + (n1 - 0.5) * 0.45 + (n2 - 0.5) * 0.15
alfa = np.clip((0.98 - borde) / 0.35, 0, 1)
alfa *= 0.78 + 0.22 * n2

base = np.array([0.20, 0.145, 0.09])
tono = 0.75 + 0.5 * n2[..., None]
col = base[None, None, :] * tono
# huellas: ovalo de bota alternando izquierda/derecha cada 1/8 de v
huella = np.zeros((H, W), np.float32)
for k in range(8):
    cv = (k + 0.5) / 8
    cu = 0.34 if k % 2 == 0 else 0.66
    dv = ((v - cv + 0.5) % 1.0) - 0.5
    d = ((u - cu) / 0.085) ** 2 + (dv / 0.036) ** 2
    huella = np.maximum(huella, np.clip(1.15 - d, 0, 1))
    # tacon
    d2 = ((u - cu) / 0.07) ** 2 + ((dv + 0.055) / 0.017) ** 2
    huella = np.maximum(huella, np.clip(1.1 - d2, 0, 1) * 0.9)
col = col * (1 - 0.55 * huella[..., None])
rgba = np.dstack([np.clip(col, 0, 1), alfa])
img = Image.fromarray((rgba * 255).astype(np.uint8), "RGBA")
ruta = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "Assets", "Textures", "Pistas", "Sendero_Mesa.png")
img.save(ruta)
print("OK", ruta)
