# Guia del jugador hacia la mesa de la estela: SENDERO de tierra pisada (cinta pegada al terreno, con huellas) que sale del camino
# principal y llega a la mesa, mas 4 velas derretidas a los lados del sendero. Coleccion "Guia_Sendero":
#   Sendero_Mesa (UV: u 0..1 a lo ancho, v = metros/4 a lo largo; material M_Sendero_Mesa con alfa en los bordes) y Vela_Guia_1..4 (origen en la base).
# La textura Assets/Textures/Pistas/Sendero_Mesa.png la genera textura_sendero.py (Pillow). Exporta con exportar_guia_sendero.py.
# Uso: blender -b archivo.blend --python guia_sendero.py -- [--save]
import bpy, bmesh, math, sys, os
from mathutils import Vector, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import camino_lib

S = bpy.context.scene
I = bpy.data.objects["IslandModel"]
bpy.context.view_layer.update()
inv = I.matrix_world.inverted()
dl = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()
SOBRE = 0.05
ANCHO = 2.7


def suelo(x, y):
    h, l, n, i = I.ray_cast(inv @ Vector((x, y, 500.0)), dl)
    return (I.matrix_world @ l).z if h else None


mesa = bpy.data.objects["Mesa_Navegacion"].matrix_world.translation
M = Vector((mesa.x, mesa.y))
# punto del camino principal mas cercano a la mesa (se busca sobre los tramos)
mejor = None
for (ax, ay), (bx, by) in zip(camino_lib.CAMINO[:-1], camino_lib.CAMINO[1:]):
    a, b = Vector((ax, ay)), Vector((bx, by))
    d = b - a
    t = max(0.0, min(1.0, (M - a).dot(d) / d.dot(d)))
    p = a + d * t
    if mejor is None or (p - M).length < mejor[0]:
        mejor = ((p - M).length, p)
A = mejor[1]
fin = M + (A - M).normalized() * 2.9           # se detiene a 2.9 m de la mesa, del lado del camino
print("SENDERO desde", tuple(round(v, 2) for v in A), "hasta", tuple(round(v, 2) for v in fin))

# eje con meandro suave (sin paredes: el terreno decide la altura)
N = 90
eje = []
dirv = fin - A
largo = dirv.length
dirv.normalize()
perp = Vector((-dirv.y, dirv.x))
for i in range(N + 1):
    t = i / N
    off = (math.sin(t * math.pi * 3.0) * 1.6 + noise.noise(Vector((t * 6.0, 3.1, 0.0))) * 1.4) * math.sin(t * math.pi) ** 0.6
    eje.append(A + dirv * (largo * t) + perp * off)

col = bpy.data.collections.get("Guia_Sendero")
if col:
    for o in list(col.objects):
        bpy.data.objects.remove(o, do_unlink=True)
else:
    col = bpy.data.collections.new("Guia_Sendero")
    S.collection.children.link(col)


def material(nombre, color, rough=0.95, emis=None):
    m = bpy.data.materials.get(nombre) or bpy.data.materials.new(nombre)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*color, 1)
    return m


M_SEND = material("M_Sendero_Mesa", (0.13, 0.095, 0.06))
M_CERA = material("M_Vela_Cera", (0.72, 0.66, 0.5), 0.6)

bm = bmesh.new()
uvl = bm.loops.layers.uv.new("UVMap")
L = [0.0]
for a, b in zip(eje[:-1], eje[1:]):
    L.append(L[-1] + (b - a).length)
filas = []
for i, p in enumerate(eje):
    t = eje[min(i + 1, N)] - eje[max(i - 1, 0)]
    t.normalize()
    nrm = Vector((-t.y, t.x))
    u = L[i] / L[-1]
    hw = ANCHO / 2 * (0.8 + 0.2 * math.sin(L[i] * 0.7)) * (0.55 + 0.45 * min(1.0, u * 6.0)) * (1.0 + 0.3 * max(0.0, (0.1 - u) * 10)) 
    fila = []
    for s in (-1.0, -0.33, 0.33, 1.0):
        q = p + nrm * s * hw
        g = suelo(q.x, q.y)
        if g is None:
            g = suelo(p.x, p.y) or 0.0
        fila.append(bm.verts.new((q.x, q.y, g + SOBRE)))
    filas.append((fila, L[i] / 4.0))
for (f0, v0), (f1, v1) in zip(filas[:-1], filas[1:]):
    for k in range(3):
        face = bm.faces.new((f0[k], f0[k + 1], f1[k + 1], f1[k]))
        for lp, (uu, vv) in zip(face.loops, ((k / 3, v0), ((k + 1) / 3, v0), ((k + 1) / 3, v1), (k / 3, v1))):
            lp[uvl].uv = (uu, vv)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
me = bpy.data.meshes.new("Sendero_Mesa")
bm.to_mesh(me)
bm.free()
me.materials.append(M_SEND)
ob = bpy.data.objects.new("Sendero_Mesa", me)
col.objects.link(ob)
print("SENDERO longitud", round(L[-1], 1), "tris", len(me.polygons))

# velas a los lados (alternando), a 22/45/70/95 % del recorrido
def vela(nombre, x, y):
    g = suelo(x, y) or 0.0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.075, radius2=0.06, depth=0.24,
                          matrix=__import__("mathutils").Matrix.Translation((0, 0, 0.12)))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.15, radius2=0.1, depth=0.035,
                          matrix=__import__("mathutils").Matrix.Translation((0.0, 0.0, 0.0175)))        # charco de cera
    me = bpy.data.meshes.new(nombre)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(M_CERA)
    o = bpy.data.objects.new(nombre, me)
    o.location = (x, y, g)
    col.objects.link(o)
    return o

for n, (f, lado) in enumerate(((0.22, 1), (0.45, -1), (0.70, 1), (0.95, -1)), 1):
    i = int(f * N)
    t = eje[min(i + 1, N)] - eje[max(i - 1, 0)]
    t.normalize()
    nrm = Vector((-t.y, t.x))
    p = eje[i] + nrm * lado * (ANCHO / 2 + 0.55)
    o = vela("Vela_Guia_%d" % n, p.x, p.y)
    print("VELA", o.name, "blender", tuple(round(v, 3) for v in o.location), "unity", (round(-o.location.x, 3), round(o.location.z, 3), round(-o.location.y, 3)))

if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
