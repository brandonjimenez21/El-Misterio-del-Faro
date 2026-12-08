# El sendero a la mesa de la estela deja de ser una cinta de barro pegada encima y pasa a pintarse EN EL TERRENO, igual que el camino
# principal: UV "Camino" de IslandModel (tierra, hierba pisada y charcos del shader Faro/IslaDetalle) y las matas de hierba que
# quedaban encima se quitan. No mueve ningun vertice del terreno. Hay que volver a ejecutarlo despues de relieve_terreno.py.
# Uso (desde blender/):  blender -b el_misterio_del_faro.blend --python scripts/sendero_como_camino.py
# Despues: exportar_isla.py y exportar_vegetacion.py
import bpy, bmesh, math, os, sys, random
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import camino_lib
from camino_lib import suave

ESTRECHO = 0.2          # el ramal es un poco mas angosto que el camino principal (m)

# ---- eje del ramal: el de la cinta antigua (filas de 4 vertices) y un ultimo tramo hasta el pie de la mesa
cinta = bpy.data.objects["Sendero_Mesa"]
vs = [cinta.matrix_world @ v.co for v in cinta.data.vertices]
eje = [sum(vs[i:i + 4], Vector()) / 4 for i in range(0, len(vs), 4)]
eje = [Vector((p.x, p.y)) for p in eje]
mesa = bpy.data.objects["Mesa_Navegacion"].matrix_world.translation
M = Vector((mesa.x, mesa.y))
eje.append(M + (eje[-1] - M).normalized() * 1.2)


def distancia(x, y):
    p = Vector((x, y)); m = 1e9
    for a, b in zip(eje[:-1], eje[1:]):
        d = b - a
        t = max(0.0, min(1.0, (p - a).dot(d) / max(d.dot(d), 1e-9)))
        m = min(m, (p - a - d * t).length)
    return m


def dist_borde(x, y):
    d = distancia(x, y)
    if d >= camino_lib.ALCANCE + 1.0:
        return d
    return max(0.0, d + ESTRECHO + camino_lib.ondulacion(x, y))


xs = [p.x for p in eje]; ys = [p.y for p in eje]
LIM = camino_lib.ALCANCE + 1.0
CAJA = (min(xs) - LIM, max(xs) + LIM, min(ys) - LIM, max(ys) + LIM)

# ---- terreno: sumar el ramal a la UV "Camino"
isla = bpy.data.objects["IslandModel"]
me = isla.data
mw = isla.matrix_world
camino = me.uv_layers["Camino"].data
datos = me.uv_layers["Datos"].data
valores = {}
cambiados = 0
for poli in me.polygons:
    for li in poli.loop_indices:
        vi = me.loops[li].vertex_index
        if vi not in valores:
            p = mw @ me.vertices[vi].co
            valores[vi] = None
            if CAJA[0] < p.x < CAJA[1] and CAJA[2] < p.y < CAJA[3] and p.z > 0.3 and datos[li].uv.x > 0.5:
                db = dist_borde(p.x, p.y)
                u = max(0.0, 1.0 - db / camino_lib.ALCANCE)
                if u > 0:
                    v = camino_lib.cuenca(p.x, p.y) * (1.0 - suave(0.7, 1.25, db)) * suave(0.90, 0.965, datos[li].uv.x)
                    valores[vi] = (u, v)
        n = valores[vi]
        if n and n[0] > camino[li].uv.x:
            camino[li].uv = n
            cambiados += 1
print("RAMAL terreno: %d esquinas pintadas" % cambiados)

# ---- hierba: fuera las matas que pisan la tierra; ralean hacia el borde
azar = random.Random(9)
quitadas = 0
for o in bpy.data.collections["Vegetacion_Isla"].objects:
    if o.type != 'MESH' or not o.name.startswith("Pasto_"):
        continue
    bm = bmesh.new(); bm.from_mesh(o.data)
    visto = set(); borrar = []
    for v0 in bm.verts:
        if v0 in visto:
            continue
        mata = [v0]; visto.add(v0); pila = [v0]
        while pila:
            v = pila.pop()
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in visto:
                    visto.add(w); mata.append(w); pila.append(w)
        base = min(mata, key=lambda q: (o.matrix_world @ q.co).z)
        c = sum((o.matrix_world @ q.co for q in mata), Vector()) / len(mata)
        if not (CAJA[0] < c.x < CAJA[1] and CAJA[2] < c.y < CAJA[3]):
            continue
        db = dist_borde(c.x, c.y)
        if db < camino_lib.BORDE_TIERRA or (db < 2.6 and azar.random() > suave(camino_lib.BORDE_TIERRA, 2.6, db) * 0.7 + 0.3):
            borrar += mata; quitadas += 1
    if borrar:
        bmesh.ops.delete(bm, geom=borrar, context='VERTS')
        bm.to_mesh(o.data)
    bm.free()
print("RAMAL hierba: %d matas quitadas" % quitadas)

cinta.hide_render = True
cinta.hide_set(True)
bpy.ops.wm.save_mainfile()
print("RAMAL OK")
