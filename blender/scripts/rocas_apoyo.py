# Asienta las rocas del puzle 2 (la que bloquea el sendero y la Roca_Normal) en el terreno: antes la base quedaba en el aire en las partes
# donde el suelo baja, y se veian flotando. Cada vertice de la parte baja se desplaza hacia abajo hasta tocar el terreno (mas un poco
# enterrado), con una transicion suave hacia arriba para no deformar la silueta. Es repetible: si ya esta asentada no mueve nada.
# Uso: blender -b el_misterio_del_faro.blend --python scripts/rocas_apoyo.py -- [--save]
#   luego: blender -b el_misterio_del_faro.blend --python scripts/exportar_puzle2.py   (sin --save; sustituye materiales en memoria)
import bpy, bmesh, sys
from mathutils import Vector

D = bpy.data
ROCAS = ["Roca_Bloqueo_Sendero", "Roca_Normal"]
FRANJA = 0.55        # fraccion de la altura de la roca que se adapta al suelo (con transicion suave)
ENTERRADO = 0.12     # metros que la base se hunde bajo la superficie del terreno
ALCANCE = 6.0        # distancia maxima hacia abajo a la que se busca suelo

bpy.context.view_layer.update()
ISLA = D.objects["IslandModel"]
inv = ISLA.matrix_world.inverted()
dl = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()


def suelo(p, desde=0.0):
    """z del terreno directamente bajo (o sobre) el punto p del mundo, o None"""
    o = Vector((p.x, p.y, p.z + 40.0))
    h, l, n, i = ISLA.ray_cast(inv @ o, dl)
    return (ISLA.matrix_world @ l).z if h else None


def suave(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


tratadas = set()
for nombre in ROCAS:
    o = D.objects.get(nombre)
    if o is None or o.data in tratadas:
        continue
    tratadas.add(o.data)
    mw, mwi = o.matrix_world, o.matrix_world.inverted()
    me = o.data
    pts = [mw @ v.co for v in me.vertices]
    zmin = min(p.z for p in pts)
    zmax = max(p.z for p in pts)
    franja = max(0.8, (zmax - zmin) * FRANJA)
    huecos = []
    for p in pts:
        if p.z - zmin > franja:
            huecos.append(None)
            continue
        h = suelo(p)
        huecos.append(None if h is None else p.z - h)       # >0: el vertice esta en el aire sobre el terreno
    validos = sorted(g for g in huecos if g is not None and -1.0 < g < ALCANCE)
    mediana = validos[len(validos) // 2] if validos else 0.0
    movidos, maximo = 0, 0.0
    for v, p, g in zip(me.vertices, pts, huecos):
        if p.z - zmin > franja:
            continue
        if g is None or not (-1.0 < g < ALCANCE):
            g = mediana                                       # sin suelo debajo: usa lo habitual de la roca
        bajar = g + ENTERRADO
        if bajar <= 0.0:
            continue                                          # ya esta enterrado de sobra
        w = suave(1.0 - (p.z - zmin) / franja)               # 1 en la base, 0 en lo alto de la franja
        d = bajar * w
        if d < 0.003:
            continue
        q = Vector((p.x, p.y, p.z - d))
        v.co = mwi @ q
        movidos += 1
        maximo = max(maximo, d)
    me.update()
    print("ROCA_APOYO", nombre, "altura %.2f franja %.2f mediana hueco %.2f vertices %d max bajada %.2f" % (zmax - zmin, franja, mediana, movidos, maximo))

if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
