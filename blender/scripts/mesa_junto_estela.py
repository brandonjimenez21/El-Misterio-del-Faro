# Mueve la mesa de navegacion (con el mapa y la bitacora) junto a la Estela_Mareas: asi todas las pistas del candado (bitacora, mapa y
# marcas de marea) quedan en un mismo sitio ANTES de la roca que bloquea el sendero. Pone en la estela una copia de la luz de la puerta.
# Elige el punto del anillo alrededor de la estela con el suelo mas plano, mirando hacia el muelle (de donde llega el jugador).
# Uso: blender -b el_misterio_del_faro.blend --python scripts/mesa_junto_estela.py -- [--save]
# Ajuste posterior (a peticion: mas pegada al obelisco): se acerco 4.9 m a lo largo de la misma direccion, a 4.5 m del pivote de la estela
# (a 2.5 m hay un camino oculto); desplazamiento Blender (+5.4, +1.76, +0.03). Ver mover_mesa_estela.py.
# Imprime las posiciones nuevas (Blender y Unity: Unity = (-x, z, -y)) para llevarlas a la escena de Unity.
import bpy, math, sys
from mathutils import Vector, Matrix

O = bpy.data.objects
I = O["IslandModel"]
bpy.context.view_layer.update()
inv = I.matrix_world.inverted()
dl = (inv.to_3x3() @ Vector((0, 0, -1))).normalized()


def suelo(x, y):
    h, l, n, i = I.ray_cast(inv @ Vector((x, y, 500.0)), dl)
    return (I.matrix_world @ l).z if h else None


mesa = O["Mesa_Navegacion"]
sobre = [O["Mapa_Costa"], O["Bitacora_Farero"]]
estela = O["Estela_Mareas"]
if mesa.get("junto_estela"):
    print("YA_MOVIDA, nada que hacer")
    sys.exit(0)

# huella horizontal de la estela (vertices en el mundo)
mw = estela.matrix_world
pts = [mw @ v.co for v in estela.data.vertices]
cx = sum(p.x for p in pts) / len(pts)
cy = sum(p.y for p in pts) / len(pts)
radio_estela = max(math.hypot(p.x - cx, p.y - cy) for p in pts)
print("ESTELA centro", round(cx, 2), round(cy, 2), "radio horizontal", round(radio_estela, 2), "alto", round(max(p.z for p in pts) - min(p.z for p in pts), 2))

muelle = Vector((0.0, -53.0))                      # donde empieza el jugador (Unity z=53 -> Blender y=-53)
hacia = (muelle - Vector((cx, cy))).normalized()
ang_hacia = math.atan2(hacia.y, hacia.x)
larga_x = mesa.dimensions.x >= mesa.dimensions.y
largo, ancho = max(mesa.dimensions.x, mesa.dimensions.y), min(mesa.dimensions.x, mesa.dimensions.y)

# otros objetos grandes cerca (rocas, estructuras) para no pisarlos
estorbos = [o for o in bpy.data.objects if o.type == 'MESH' and o.name not in (mesa.name, estela.name) and (o.name.startswith("Roca_") or o.name.startswith("Vik_") or o.name.startswith("Poste") or o.name.startswith("Placa"))]


def libre(x, y, margen):
    for o in estorbos:
        c = o.matrix_world.translation
        d = o.dimensions
        if abs(c.x - x) < d.x / 2 + margen and abs(c.y - y) < d.y / 2 + margen and o.name.startswith(("Poste", "Placa", "Vik_")):
            return False
    return True


mejor = None
for r in (radio_estela + 2.2, radio_estela + 3.2, radio_estela + 4.2):
    for k in range(-12, 13):                       # +-180 grados alrededor de la direccion al muelle, de 15 en 15
        a = ang_hacia + math.radians(15 * k)
        x, y = cx + r * math.cos(a), cy + r * math.sin(a)
        # la mesa queda con su eje largo tangente al anillo: 5 puntos del suelo a lo largo
        tang = Vector((-math.sin(a), math.cos(a)))
        radial = Vector((math.cos(a), math.sin(a)))
        zs = []
        for du in (-largo / 2, 0, largo / 2):
            for dv in (-ancho / 2, ancho / 2):
                p = Vector((x, y)) + tang * du + radial * dv
                g = suelo(p.x, p.y)
                if g is None:
                    zs = None
                    break
                zs.append(g)
            if zs is None:
                break
        if zs is None or not libre(x, y, 1.5):
            continue
        plano = max(zs) - min(zs)
        # preferimos suelo plano, y despues el lado que mira al muelle (y poco alejado de la estela)
        puntuacion = plano * 6.0 + abs(math.degrees(a - ang_hacia)) / 60.0 + (r - radio_estela) * 0.15
        if mejor is None or puntuacion < mejor[0]:
            mejor = (puntuacion, x, y, a, sum(zs) / len(zs), plano)
if mejor is None:
    print("SIN_SITIO")
    sys.exit(1)
_, nx, ny, a, g, plano = mejor
print("ELEGIDO x %.2f y %.2f angulo %.1f suelo %.2f desnivel %.2f" % (nx, ny, math.degrees(a), g, plano))

# eje largo tangente al anillo (perpendicular a la direccion radial)
tangente = a + math.pi / 2
destino = tangente if larga_x else tangente - math.pi / 2
alt = {o.name: o.location.z - mesa.location.z for o in sobre}
rels = [(f, Vector((f.location.x - mesa.location.x, f.location.y - mesa.location.y))) for f in sobre]
dd = destino - mesa.rotation_euler.z
alto_suelo_mesa = mesa.location.z - (suelo(mesa.location.x, mesa.location.y) or mesa.location.z)    # cuanto levanta la pata
mesa.rotation_euler.z = destino
mesa.location = (nx, ny, g + alto_suelo_mesa)
R = Matrix.Rotation(dd, 2)
for f, rel in rels:
    r2 = R @ rel
    f.location = (nx + r2.x, ny + r2.y, mesa.location.z + alt[f.name])
    f.rotation_euler.z += dd
mesa["junto_estela"] = True

# luz de la puerta copiada a la estela: misma luz calida, encima de la mesa
lp = O["Luz_Puerta"]
# (no confundir con "Luz_Estela", la luz azul de la propia estela, que ya existe y no se toca)
for viejo in [x for x in O if x.name.startswith("Luz_Mesa_Estela")]:
    bpy.data.objects.remove(viejo, do_unlink=True)
nueva = bpy.data.objects.new("Luz_Mesa_Estela", lp.data.copy())
nueva.location = (nx, ny, mesa.location.z + 2.4)
for col in lp.users_collection:
    col.objects.link(nueva)

for o in [mesa] + sobre + [nueva]:
    L = o.location
    print("NUEVA", o.name, "blender", tuple(round(v, 3) for v in L), "rotZ", round(math.degrees(o.rotation_euler.z), 1), "unity", (round(-L.x, 3), round(L.z, 3), round(-L.y, 3)))
print("DELTA_GIRO_GRADOS", round(math.degrees(dd), 2))

if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
