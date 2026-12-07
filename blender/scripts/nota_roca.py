# Crea la nota del Puzle 2: una hoja clavada con un cuchillo en la cara de la Roca_Bloqueo_Sendero que mira al muelle (por donde llega el jugador),
# a la altura de los ojos y centrada en el camino. Coleccion propia "Nota_Roca" (Hoja_Nota_Roca + Cuchillo_Nota); se exporta aparte
# (exportar_nota_roca.py) para no tocar el FBX horneado del puzle 2. La imagen de la hoja es Assets/Textures/Pistas/Nota_Roca.png (texturas_pistas.py).
# Uso: blender -b el_misterio_del_faro.blend --python scripts/nota_roca.py -- [--save]
# Imprime la posicion y giro en Unity (Unity = (-x, z, -y)).
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix

D = bpy.data
roca = D.objects["Roca_Bloqueo_Sendero"]
isla = D.objects["IslandModel"]
bpy.context.view_layer.update()

ALTO_OJOS = 1.75
X_CAMINO = -1.6         # eje del camino (Blender); el muro esta en x=-2.0

# ---- punto de la cara delantera de la roca (el jugador llega desde y=-53 hacia +y)
mi = roca.matrix_world.inverted()
dir_l = (mi.to_3x3() @ Vector((0, 1, 0))).normalized()
ii = isla.matrix_world.inverted()
h, l, n, i = isla.ray_cast(ii @ Vector((X_CAMINO, roca.location.y - 4.5, 500.0)), (ii.to_3x3() @ Vector((0, 0, -1))).normalized())
suelo = (isla.matrix_world @ l).z if h else roca.location.z - roca.dimensions.z / 2
z_nota = suelo + ALTO_OJOS
ok, loc, nor, idx = roca.ray_cast(mi @ Vector((X_CAMINO, roca.location.y - 12.0, z_nota)), dir_l)
if not ok:
    print("SIN_IMPACTO"); sys.exit(1)
p = roca.matrix_world @ loc
nm = (roca.matrix_world.to_3x3() @ nor).normalized()
if nm.dot(Vector((0, -1, 0))) < 0:
    nm = -nm
nh = Vector((nm.x, nm.y, 0)).normalized()          # la hoja se queda vertical: solo se orienta en horizontal
print("IMPACTO", tuple(round(v, 3) for v in p), "normal", tuple(round(v, 3) for v in nm), "suelo", round(suelo, 2))

# ---- coleccion
for c in [c for c in D.collections if c.name == "Nota_Roca"]:
    for o in list(c.objects):
        D.objects.remove(o, do_unlink=True)
    D.collections.remove(c)
col = D.collections.new("Nota_Roca"); bpy.context.scene.collection.children.link(col)
# ejes locales: X derecha, Y hacia fuera (normal), Z arriba
yaw = math.atan2(nh.y, nh.x) - math.pi / 2          # gira el eje +Y local hasta la normal
rot = Matrix.Rotation(yaw, 4, 'Z')
base = Matrix.Translation(p) @ rot


def mat(nombre, color, rug=0.8, metal=0.0):
    m = D.materials.get(nombre) or D.materials.new(nombre)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = color
    b.inputs["Roughness"].default_value = rug
    b.inputs["Metallic"].default_value = metal
    return m


def objeto(nombre, bm, material, origen):
    me = D.meshes.new(nombre); bm.to_mesh(me); bm.free()
    me.materials.append(material)
    o = D.objects.new(nombre, me); col.objects.link(o)
    o.matrix_world = origen
    return o


# ---- hoja: plano 0.63 x 0.88 m, con curvatura suave y esquinas levantadas; pegada a la roca (y>=0.012 para no hundirse)
ancho, alto = 0.63, 0.88
nx, nz = 14, 16
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
verts = []
for j in range(nz + 1):
    fila = []
    for k in range(nx + 1):
        u, v = k / nx, j / nz
        x = (0.5 - u) * ancho          # visto desde fuera (+Y) la derecha del lector es -X: asi el texto no sale en espejo
        z = (v - 0.5) * alto
        comba = 0.018 * math.sin(u * math.pi) * (0.6 + 0.4 * math.sin(v * 3.1)) + 0.012 * (abs(u - 0.5) * 2) ** 3 * (1 - v)
        esq = 0.02 * max(0.0, (v - 0.82) / 0.18) * (abs(u - 0.5) * 2)       # esquinas de arriba despegadas
        # la hoja se amolda a la roca: se busca la superficie en cada vertice (en el espacio local, hacia -Y) y se queda 1 cm por delante
        o_w = base @ Vector((x, 1.0, z)); d_w = base.to_3x3() @ Vector((0, -1, 0))
        ok2, l2, n2, i2 = roca.ray_cast(mi @ o_w, (mi.to_3x3() @ d_w).normalized())
        sup = (base.inverted() @ (roca.matrix_world @ l2)).y if ok2 else 0.0
        y = max(sup, -0.05) + 0.010 + 0.35 * comba + esq
        fila.append(bm.verts.new((x, y, z)))
    verts.append(fila)
for j in range(nz):
    for k in range(nx):
        f = bm.faces.new((verts[j][k], verts[j][k + 1], verts[j + 1][k + 1], verts[j + 1][k]))
        for lo, (a, b) in zip(f.loops, ((k, j), (k + 1, j), (k + 1, j + 1), (k, j + 1))):
            lo[uv].uv = (a / nx, b / nz)
# (sin recalcular normales: el orden de los vertices ya da la normal hacia +Y, hacia fuera de la roca)
for f in bm.faces:
    f.normal_update()
bm.faces.ensure_lookup_table(); print('NORMAL_HOJA_LOCAL', tuple(round(c, 2) for c in bm.faces[0].normal))
hoja = objeto("Hoja_Nota_Roca", bm, mat("M_Hoja_Nota", (0.80, 0.70, 0.52, 1), 0.95), base @ Matrix.Translation((0, 0, 0)))
# el cuchillo atraviesa la hoja en su centro-arriba
pc = Vector((-0.255, 0.0, alto * 0.455))      # clavado por la esquina de arriba, donde el papel esta en blanco

# ---- cuchillo: hoja de metal que entra en la roca + guarda + mango inclinado hacia fuera y abajo
acero = mat("M_Cuchillo_Acero", (0.34, 0.34, 0.36, 1), 0.45, 0.9)
madera = mat("M_Cuchillo_Mango", (0.12, 0.07, 0.04, 1), 0.85)
bm = bmesh.new()
inc = math.radians(16)                                           # el mango cae un poco por su peso
def punto(x, y, z):
    # (y: profundidad local; z hacia arriba) inclinado alrededor de X
    yy = y * math.cos(inc) - z * math.sin(inc) * 0
    return Vector((x, y, z))
def caja(bm, c, s, m):
    r = bmesh.ops.create_cube(bm, size=1.0)
    for v in r["verts"]:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2])) 
        v.co = m @ v.co
    return r
Rx = Matrix.Rotation(inc, 4, 'X')
T = Matrix.Translation(pc)
# hoja metalica: va de dentro de la roca (y=-0.10) a la hoja de papel (y=0.05), con filo biselado
caja(bm, None, (0.03, 0.19, 0.15), T @ Matrix.Translation((0, -0.05, 0)))
# guarda y mango: salen hacia fuera
caja(bm, None, (0.085, 0.022, 0.032), T @ Matrix.Translation((0, 0.06, 0)) @ Rx)
cuchillo_metal = objeto("Cuchillo_Nota_Hoja", bm, acero, base)
bm = bmesh.new()
caja(bm, None, (0.026, 0.15, 0.026), T @ Matrix.Translation((0, 0.06, 0)) @ Rx @ Matrix.Translation((0, 0.095, 0)))
cuchillo_mango = objeto("Cuchillo_Nota_Mango", bm, madera, base)
# se unen en un solo objeto "Cuchillo_Nota"
bpy.ops.object.select_all(action='DESELECT')
cuchillo_metal.select_set(True); cuchillo_mango.select_set(True)
bpy.context.view_layer.objects.active = cuchillo_metal
bpy.ops.object.join()
cuchillo_metal.name = "Cuchillo_Nota"

for o in (hoja, cuchillo_metal):
    L = o.matrix_world.translation
    print("NOTA", o.name, "blender", tuple(round(v, 3) for v in L), "rotZ", round(math.degrees(o.matrix_world.to_euler().z), 2),
          "unity", (round(-L.x, 3), round(L.z, 3), round(-L.y, 3)))
print("NORMAL_UNITY", (round(-nh.x, 3), 0, round(-nh.y, 3)))
if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
