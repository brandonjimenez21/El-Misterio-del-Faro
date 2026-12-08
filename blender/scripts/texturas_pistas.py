# Genera las imagenes de las pistas del Puzle 2 (Pillow): la nota clavada en la roca y el mapa con la brujula.
# Los simbolos copian los tallados en las cabezas de los postes: Reflejo = dos triangulos enfrentados con una linea ondulada,
# Origen = sol (dos circulos y 8 rayos), Fin = triangulo invertido sobre tres olas.
# Uso: python blender/scripts/texturas_pistas.py     (escribe en Assets/Textures/Pistas/)
import math, os, random
from PIL import Image, ImageDraw, ImageFont, ImageFilter

RAIZ = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
OUT = os.path.join(RAIZ, "Assets", "Textures", "Pistas")
os.makedirs(OUT, exist_ok=True)
FUENTE = "C:/Windows/Fonts/Inkfree.ttf"
TINTA = (58, 36, 24, 255)
ROJO = (140, 38, 28, 255)       # el rojo apagado de las tallas
random.seed(7)


def papel(w, h, base=(214, 198, 164)):
    im = Image.new("RGBA", (w, h), base + (255,))
    px = im.load()
    for y in range(h):
        for x in range(w):
            r = random.randint(-9, 9)
            px[x, y] = (base[0] + r, base[1] + r, base[2] + r - 2, 255)
    im = im.filter(ImageFilter.GaussianBlur(1.2))
    # manchas y bordes oscurecidos
    ov = Image.new("RGBA", (w, h), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
    for _ in range(26):
        cx, cy, r = random.randint(0, w), random.randint(0, h), random.randint(30, 120)
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(120, 80, 30, random.randint(8, 22)))
    ov = ov.filter(ImageFilter.GaussianBlur(35))
    im = Image.alpha_composite(im, ov)
    v = Image.new("L", (w, h), 0); dv = ImageDraw.Draw(v)
    dv.rectangle((0, 0, w, h), fill=0)
    m = 38
    for i in range(m):
        dv.rectangle((i, i, w - i, h - i), outline=int(150 * (1 - i / m) ** 2))
    v = v.filter(ImageFilter.GaussianBlur(10))
    borde = Image.new("RGBA", (w, h), (70, 40, 15, 255)); borde.putalpha(v)
    return Image.alpha_composite(im, borde)


import numpy as np


def ruido(w, h, escala, rng):
    """ruido suave 0..1 (una celda cada 'escala' pixeles)"""
    gw, gh = max(2, int(w / escala) + 2), max(2, int(h / escala) + 2)
    a = rng.random((gh, gw)).astype(np.float32)
    im = Image.fromarray((a * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
    return np.asarray(im, dtype=np.float32) / 255.0


def fbm(w, h, escala, rng, oct=4):
    r = np.zeros((h, w), np.float32); amp, tot = 1.0, 0.0
    for _ in range(oct):
        r += ruido(w, h, escala, rng) * amp; tot += amp; amp *= 0.5; escala = max(2, escala / 2)
    return r / tot


def envejecer(contenido, semilla, base=(196, 170, 120), rotas=("tl", "br"), agujeros=5):
    """Convierte una capa transparente con la tinta (RGBA) en una hoja VIEJA y danada pero legible: papel amarillento con manchas de
    humedad y moho, pliegues, bordes rasgados y quemados, esquinas arrancadas, agujeros y tinta desvaida por zonas. Devuelve RGBA
    (alfa 0 fuera del papel, para recorte en 3D y en la interfaz)."""
    rng = np.random.default_rng(semilla)
    w, h = contenido.size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    # --- forma del papel: borde irregular + esquinas arrancadas + mordisco en un lado
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    n_grande = fbm(w, h, 70, rng, 3); n_fino = fbm(w, h, 9, rng, 2)
    borde = 16 + n_grande * 34 + n_fino * 9
    for c in rotas:                                   # esquina arrancada en diagonal
        cx, cy = (0 if "l" in c else w), (0 if "t" in c else h)
        dist = np.abs(xx - cx) + np.abs(yy - cy)
        borde = np.where(dist < 100 + n_grande * 90 + n_fino * 14, 1e4, borde)
    mordisco = rng.integers(h // 3, h * 2 // 3)
    lado = np.sqrt((xx - (w if rng.random() < 0.5 else 0)) ** 2 + (yy - mordisco) ** 2)
    borde = np.maximum(borde, np.clip(90 - lado, 0, None) * 0.9 + n_fino * 12 * (lado < 90))
    dentro = d - borde
    alfa = np.clip(dentro * 0.7 + 0.5, 0, 1)
    # --- papel: fibra, manchas de te, moho, pintas
    b = np.array(base, np.float32)
    mancha = fbm(w, h, 160, rng, 4)
    papel = np.empty((h, w, 3), np.float32)
    claro, oscuro = b * 1.05, b * 0.74
    t = np.clip((mancha - 0.35) * 2.2, 0, 1)[..., None]
    papel[:] = claro * (1 - t) + oscuro * t
    papel *= (0.93 + 0.14 * fbm(w, h, 3, rng, 2))[..., None]                    # fibra
    for _ in range(2):                                                           # manchas de humedad con aro oscuro
        cx, cy, r = rng.integers(0, w), rng.integers(0, h), rng.integers(90, 230)
        dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2 + (n_grande * 40) ** 2)
        aro = np.exp(-((dist - r) / 9.0) ** 2) * 0.22 + (dist < r) * 0.06
        papel *= (1 - aro)[..., None] * np.array([1.0, 0.96, 0.86])[None, None, :] + aro[..., None] * 0.0
    moho = np.clip((fbm(w, h, 30, rng, 3) - 0.66) * 6, 0, 1) * np.clip(1.0 - d / 260.0, 0, 1)
    papel = papel * (1 - moho[..., None] * 0.7) + np.array([40, 46, 30], np.float32) * moho[..., None] * 0.7
    pintas = (ruido(w, h, 5, rng) > 0.93).astype(np.float32) * 0.45
    papel *= (1 - pintas)[..., None] * np.array([1.0, 0.8, 0.6])[None, None, :] + pintas[..., None] * 0.55
    # --- bordes quemados / oscurecidos
    quemado = np.clip(1.0 - np.clip(dentro, 0, None) / (34 + n_grande * 46), 0, 1) ** 1.8
    papel = papel * (1 - quemado[..., None] * 0.75) + np.array([34, 22, 14], np.float32) * quemado[..., None] * 0.75
    gris = papel.mean(axis=2, keepdims=True)
    papel = papel * 0.72 + gris * 0.28
    # --- pliegues (una doblez horizontal y otra vertical, con luz y sombra)
    for vertical, pos in ((False, int(h * rng.uniform(0.38, 0.52))), (True, int(w * rng.uniform(0.40, 0.58)))):
        dd = (xx - pos) if vertical else (yy - pos)
        dd = dd + n_fino * 3
        sombra = np.exp(-(dd / 3.0) ** 2) * 0.25 + np.exp(-((dd - 6) / 10.0) ** 2) * 0.08
        luz = np.exp(-((dd + 5) / 4.0) ** 2) * 0.14
        papel = papel * (1 - sombra[..., None]) + 255 * luz[..., None] * 0.5
    # --- tinta: desvaida por zonas (siempre >= 0.72 para que se lea) y con salpicaduras
    tin = np.asarray(contenido, np.float32)
    tinta_a = tin[..., 3] / 255.0
    desv = np.clip(0.62 + fbm(w, h, 55, rng, 3) * 0.9, 0, 1)
    desv = 0.86 + 0.14 * desv
    desgaste = (ruido(w, h, 3, rng) > 0.86).astype(np.float32) * 0.28 * (tinta_a > 0.3)     # trazos con falta de tinta
    ia = np.clip(tinta_a * desv - desgaste, 0, 1)
    resultado = papel * (1 - ia[..., None]) + tin[..., :3] * ia[..., None]
    # las manchas de humedad tambien pasan sobre la tinta
    # --- agujeros pequenos, solo donde no hay tinta
    hueco = np.zeros((h, w), np.float32)
    colocados = 0; intentos = 0
    tinta_difusa = np.asarray(Image.fromarray((tinta_a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14)), np.float32) / 255.0
    while colocados < agujeros and intentos < 400:
        intentos += 1
        cx, cy, r = rng.integers(90, w - 90), rng.integers(90, h - 90), rng.integers(8, 22)
        if tinta_difusa[cy - r:cy + r, cx - r:cx + r].max() > 0.02: continue
        dist = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) + (n_fino - 0.5) * 9
        hueco = np.maximum(hueco, (dist < r).astype(np.float32))
        aro = np.exp(-((dist - r) / 5.0) ** 2) * (dist >= r)
        resultado *= (1 - aro * 0.7)[..., None]
        colocados += 1
    alfa = alfa * (1 - hueco)
    out = np.dstack([np.clip(resultado, 0, 255), alfa * 255]).astype(np.uint8)
    return Image.fromarray(out, "RGBA")


def trazo(d, pts, color=TINTA, ancho=7, cerrado=False, temblor=2.2):
    """linea a mano: segmentos con temblor"""
    if cerrado: pts = list(pts) + [pts[0]]
    for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
        n = max(2, int(math.hypot(x1 - x0, y1 - y0) / 14))
        ant = (x0, y0)
        for i in range(1, n + 1):
            t = i / n
            p = (x0 + (x1 - x0) * t + random.uniform(-temblor, temblor), y0 + (y1 - y0) * t + random.uniform(-temblor, temblor))
            d.line([ant, p], fill=color, width=ancho + random.choice((-1, 0, 1)))
            ant = p


def arco(d, c, r, color=TINTA, ancho=7, a0=0, a1=360):
    pts = [(c[0] + r * math.cos(math.radians(a)), c[1] + r * math.sin(math.radians(a))) for a in range(a0, a1 + 1, 12)]
    trazo(d, pts, color, ancho)


def simbolo_reflejo(d, c, s, col=ROJO, w=7):
    x, y = c
    trazo(d, [(x - 0.1 * s, y - 0.55 * s), (x - 0.1 * s, y + 0.55 * s)], col, w)
    trazo(d, [(x - 0.2 * s, y - 0.5 * s), (x - 0.2 * s, y + 0.5 * s)], col, w)
    trazo(d, [(x - 0.22 * s, y - 0.5 * s), (x - 0.85 * s, y), (x - 0.22 * s, y + 0.5 * s)], col, w)
    trazo(d, [(x + 0.2 * s, y - 0.5 * s), (x + 0.85 * s, y), (x + 0.2 * s, y + 0.5 * s)], col, w, cerrado=False)
    trazo(d, [(x + 0.2 * s, y - 0.5 * s), (x + 0.2 * s, y + 0.5 * s)], col, w)
    trazo(d, [(x + 0.1 * s, y - 0.55 * s), (x + 0.1 * s, y + 0.55 * s)], col, w)


def simbolo_origen(d, c, s, col=ROJO, w=7):
    arco(d, c, 0.22 * s, col, w); arco(d, c, 0.45 * s, col, w)
    for k in range(8):
        a = math.radians(k * 45 + 22)
        trazo(d, [(c[0] + 0.62 * s * math.cos(a), c[1] + 0.62 * s * math.sin(a)), (c[0] + 0.92 * s * math.cos(a), c[1] + 0.92 * s * math.sin(a))], col, w)


def simbolo_fin(d, c, s, col=ROJO, w=7):
    x, y = c
    trazo(d, [(x - 0.55 * s, y - 0.7 * s), (x + 0.55 * s, y - 0.7 * s), (x, y + 0.1 * s)], col, w, cerrado=True)
    for k in range(3):
        yy = y + (0.4 + k * 0.28) * s
        pts = [(x - 0.55 * s + i * 0.11 * s, yy + math.sin(i * 1.3) * 0.07 * s) for i in range(11)]
        trazo(d, pts, col, w)


def flecha(d, a, b, col=TINTA, w=7):
    trazo(d, [a, b], col, w)
    ang = math.atan2(b[1] - a[1], b[0] - a[0])
    for da in (2.6, -2.6):
        trazo(d, [b, (b[0] + 34 * math.cos(ang + da), b[1] + 34 * math.sin(ang + da))], col, w)


def tinta_texto(im, xy, txt, size, col=TINTA, anchor="la", fuente=FUENTE):
    ImageDraw.Draw(im).text(xy, txt, font=ImageFont.truetype(fuente, size), fill=col, anchor=anchor)


# ------------------------------------------------------------------ NOTA
W, H = 1000, 1400


def hacer_nota(inversa=False):
    """inversa=True: la hoja de la segunda fase (la roca vuelve): mismos simbolos, numeros al reves (3º, 2º, 1º) y se rota 180 grados."""
    nota = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(nota)
    tinta_texto(nota, (W // 2, 90), "El camino de los ciegos", 74, anchor="mm")
    trazo(d, [(150, 140), (850, 142)], TINTA, 4)
    tinta_texto(nota, (W // 2, 205), "Las piedras no mienten. Cada una lleva su marca.", 42, anchor="mm")
    tinta_texto(nota, (W // 2, 250), "Gíralas en este orden, una tras otra:", 42, anchor="mm")
    tinta_texto(nota, (W // 2, 303), "(si te equivocas, todas se apagan y se empieza de nuevo)", 32, (72, 50, 36, 255), "mm")
    n = ("3º", "2º", "1º") if inversa else ("1º", "2º", "3º")
    filas = [
        (simbolo_reflejo, n[0] + "  REFLEJO", "al OESTE", "a tu derecha, de cara al faro"),
        (simbolo_origen, n[1] + "  ORIGEN", "al NORTE", "de donde viniste: el muelle"),
        (simbolo_fin, n[2] + "  FIN", "al ABISMO", "donde el mar se traga la isla"),
    ]
    for i, (sim, nombre, dire, detalle) in enumerate(filas):
        cy = 480 + i * 330
        sim(d, (190, cy), 150)
        flecha(d, (350, cy), (500, cy))
        tinta_texto(nota, (530, cy - 52), nombre, 46, ROJO, "lm")
        tinta_texto(nota, (530, cy + 6), dire, 66, TINTA, "lm")
        tinta_texto(nota, (530, cy + 66), detalle, 34, (72, 50, 36, 255), "lm")
        if i < 2: trazo(d, [(120, cy + 165), (880, cy + 168)], (120, 96, 70, 255), 2)
    tinta_texto(nota, (W // 2, 1335), "La flecha de la tapa indica hacia dónde mira.", 36, (72, 50, 36, 255), "mm")
    return nota


envejecer(hacer_nota(False), 11, (186, 160, 112), rotas=("tr", "bl"), agujeros=4).save(os.path.join(OUT, "Nota_Roca.png"))
envejecer(hacer_nota(True), 11, (186, 160, 112), rotas=("tr", "bl"), agujeros=4).rotate(180).save(os.path.join(OUT, "Nota_Roca_Inversa.png"))

# ------------------------------------------------------------------ MAPA
# coordenadas de Unity (x este, z norte)
X0, X1, Z0, Z1 = -75.0, 95.0, -112.0, 68.0
MW, MH = 1000, 1060
mapa = Image.new("RGBA", (MW, MH), (0, 0, 0, 0))
d = ImageDraw.Draw(mapa)


def P(x, z):
    return ((x - X0) / (X1 - X0) * (MW - 160) + 80, (Z1 - z) / (Z1 - Z0) * (MH - 220) + 130)


tinta_texto(mapa, (MW // 2, 62), "Costa de la isla", 64, anchor="mm")
trazo(d, [(140, 100), (860, 102)], TINTA, 4)
# camino: muelle -> roca -> faro
ruta = [P(0, 53), P(0, 20), P(-3, -25), P(2, -54), P(6, -89)]
for (a, b) in zip(ruta, ruta[1:]):
    n = int(math.hypot(b[0] - a[0], b[1] - a[1]) / 22)
    for k in range(0, n, 2):
        t0, t1 = k / n, min(1, (k + 1) / n)
        d.line([(a[0] + (b[0] - a[0]) * t0, a[1] + (b[1] - a[1]) * t0), (a[0] + (b[0] - a[0]) * t1, a[1] + (b[1] - a[1]) * t1)], fill=(110, 86, 60, 255), width=5)
# abismo (este): olas
ax, az = P(64, -9)
for k in range(5):
    yy = az - 110 + k * 55
    trazo(d, [(ax - 55 + i * 18, yy + math.sin(i * 1.2) * 10) for i in range(7)], (70, 90, 110, 255), 5)
tinta_texto(mapa, (ax, az - 150), "ABISMO", 42, (60, 76, 96, 255), "mm")
# lugares
mx, mz = P(0, 53); trazo(d, [(mx - 40, mz), (mx + 40, mz)], TINTA, 8); tinta_texto(mapa, (mx, mz + 34), "Muelle", 38, anchor="mm")
fx, fz = P(7, -92)
trazo(d, [(fx - 18, fz + 30), (fx - 10, fz - 26), (fx + 10, fz - 26), (fx + 18, fz + 30)], TINTA, 6, cerrado=True)
trazo(d, [(fx - 14, fz - 26), (fx, fz - 44), (fx + 14, fz - 26)], TINTA, 6)
tinta_texto(mapa, (fx, fz + 58), "Faro", 40, anchor="mm")
ex, ez = P(-36, -16); trazo(d, [(ex - 9, ez + 22), (ex, ez - 26), (ex + 9, ez + 22)], TINTA, 6, cerrado=True); tinta_texto(mapa, (ex, ez + 52), "Estela", 34, anchor="mm")
rx, rz = P(2, -54)
trazo(d, [(rx - 44, rz + 14), (rx - 30, rz - 20), (rx + 10, rz - 28), (rx + 44, rz - 6), (rx + 38, rz + 16)], TINTA, 6, cerrado=True)
tinta_texto(mapa, (rx + 5, rz + 42), "Roca", 34, anchor="mm")
# postes con su simbolo
for sim, (x, z), nom in ((simbolo_reflejo, (-13.4, -30.8), "1º Reflejo"), (simbolo_origen, (24.7, -1.6), "2º Origen"), (simbolo_fin, (41.6, -42.7), "3º Fin")):
    px, pz = P(x, z)
    d.ellipse((px - 52, pz - 52, px + 52, pz + 52), fill=(226, 212, 178, 255), outline=TINTA, width=4)
    sim(d, (px, pz - 2), 48, ROJO, 5)
    tinta_texto(mapa, (px, pz + 74), nom, 34, ROJO, "mm")
# rosa de los vientos
cx, cz, r = MW - 200, MH - 185, 80
arco(d, (cx, cz), r, TINTA, 4)
trazo(d, [(cx, cz - r - 30), (cx, cz + r + 30)], TINTA, 5); trazo(d, [(cx - r - 30, cz), (cx + r + 30, cz)], TINTA, 5)
trazo(d, [(cx - 16, cz - r + 8), (cx, cz - r - 34), (cx + 16, cz - r + 8)], ROJO, 6)
tinta_texto(mapa, (cx, cz - r - 62), "N", 52, ROJO, "mm")
tinta_texto(mapa, (cx, cz + r + 62), "S", 44, anchor="mm")
tinta_texto(mapa, (cx + r + 56, cz), "E", 44, anchor="mm")
tinta_texto(mapa, (cx - r - 56, cz), "O", 44, anchor="mm")
tinta_texto(mapa, (80, MH - 70), "El norte queda hacia el muelle.", 34, (72, 50, 36, 255), "lm")
envejecer(mapa, 23, (190, 164, 114), rotas=("tl", "br"), agujeros=5).save(os.path.join(OUT, "Mapa_Brujula.png"))
print("OK", OUT)


# ------------------------------------------------------------------ BITACORA (el texto es el mismo de BitacoraInteractuable.TextoPista)
TEXTO_BITACORA = ("Hoy, dos horas antes de la medianoche, el mar rugió como nunca. Al dar las cero horas, la marea alcanzó su punto más alto, "
                  "dejando ningún rastro del antiguo muelle. Tuvieron que pasar cuatro horas más para que las aguas volvieran a calmarse.")
BW, BH = 1000, 1250
bit = Image.new("RGBA", (BW, BH), (0, 0, 0, 0))
d = ImageDraw.Draw(bit)
# rayas del cuaderno, muy tenues, y un garabato de marea
for k in range(10):
    yy = 260 + k * 92
    trazo(d, [(100, yy + 40), (900, yy + 42)], (130, 112, 90, 255), 1, temblor=1)
tinta_texto(bit, (BW // 2, 120), "BITÁCORA DEL FARERO", 78, anchor="mm")
trazo(d, [(140, 190), (860, 193)], TINTA, 5)
fuente = ImageFont.truetype(FUENTE, 50)
lineas, linea = [], ""
for pal in TEXTO_BITACORA.split():
    prueba = (linea + " " + pal).strip()
    if d.textlength(prueba, font=fuente) > 760:
        lineas.append(linea); linea = pal
    else:
        linea = prueba
lineas.append(linea)
y0 = 300
for i, l in enumerate(lineas):
    tinta_texto(bit, (120 + random.randint(-4, 4), y0 + i * 92), l, 50, anchor="lm")
envejecer(bit, 5, (192, 166, 118), rotas=("tr", "bl"), agujeros=3).save(os.path.join(OUT, "Bitacora_Pagina.png"))
print("OK bitacora")


# ------------------------------------------------------------------ NOTA DE VAPOR (Puzle 3)
vap = Image.new("RGBA", (W, H), (0, 0, 0, 0))
d = ImageDraw.Draw(vap)
tinta_texto(vap, (W // 2, 105), "Para despertar la máquina", 74, anchor="mm")
trazo(d, [(150, 165), (850, 167)], TINTA, 4)
bloques = [
    ("1.  LOS ENGRANAJES", ["Sin aceite se traban.", "La lata quedó en el almacén."]),
    ("2.  EL FUEGO", ["Sin llama no hay vapor.", "Las cerillas, sobre mi mesa."]),
    ("3.  LA PRESIÓN", ["Tres llaves y una sola aguja.", "Déjala quieta en la franja verde;", "si llega al rojo, la caldera escupe.", "",
                        "La de arriba es brava: dale una vuelta,", "y se pasará un poco del verde.",
                        "La de abajo es el desahogo: quita poco.", "A mí me bastaban dos suspiros."]),
]
y = 235
for titulo, lineas in bloques:
    tinta_texto(vap, (110, y), titulo, 56, ROJO, "lm")
    y += 68
    for l in lineas:
        tinta_texto(vap, (150 + random.randint(-4, 4), y), l, 44, anchor="lm")
        y += 53 if l else 22
    y += 36
trazo(d, [(150, 1200), (850, 1202)], (120, 96, 70, 255), 2)
tinta_texto(vap, (W // 2, 1265), "Sin vapor, la trampilla de arriba no cede.", 42, (72, 50, 36, 255), "mm")
envejecer(vap, 31, (190, 164, 116), rotas=("tl", "br"), agujeros=3).save(os.path.join(OUT, "Nota_Vapor.png"))
print("OK nota de vapor")


# ------------------------------------------------------------------ NOTA DE WILLIAM (sala de la linterna, aparece al encender el faro)
TEXTO_WILLIAM = ["No huí de la culpa ni del mundo.",
                 "La luz no sirve para guiar a los barcos... sirve para mantener a raya lo que habita en las mareas.",
                 "Y si el faro se apaga, ellos recuerdan el camino.",
                 "Lo siento, sobrino; ahora tú sostienes la llama."]
NW, NH = 1000, 1333
wil = Image.new("RGBA", (NW, NH), (0, 0, 0, 0))
d = ImageDraw.Draw(wil)
fuente = ImageFont.truetype(FUENTE, 56)
y = 230
for parrafo in TEXTO_WILLIAM:
    linea = ""
    filas = []
    for pal in parrafo.split():
        prueba = (linea + " " + pal).strip()
        if d.textlength(prueba, font=fuente) > 800:
            filas.append(linea); linea = pal
        else:
            linea = prueba
    filas.append(linea)
    for f in filas:
        tinta_texto(wil, (115 + random.randint(-4, 4), y), f, 56, anchor="lm")
        y += 80
    y += 52
envejecer(wil, 47, (192, 166, 118), rotas=("tr", "bl"), agujeros=3).save(os.path.join(OUT, "Nota_William.png"))
print("OK nota de William")
