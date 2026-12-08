# William para la escena final: copia de la figura del anciano ("Anciano", ver figura_anciano.py) con cara.
#  - Las texturas originales del modelo nunca llegaron al repositorio, asi que se pintan aqui.
#  - Subdivide la cabeza y esculpe cuencas, cejas, nariz, boca, bigote y barba.
#  - UV nuevas (la cabeza con mas resolucion) y textura pintada segun la posicion 3D de cada texel.
#  - Exporta Assets/Models/Faro/William_Final.fbx y Assets/Textures/Personajes/William_c.png
# La figura negra de los sustos no cambia. La mitad en sombra la pone el sombreador en Unity (Faro/WilliamMitad).
# Uso: blender -b el_misterio_del_faro.blend --python scripts/william_final.py -- --save [--render carpeta]
import bpy, bmesh, os, sys, math
import numpy as np
from mathutils import Vector, noise

RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(bpy.data.filepath)))
args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
TAM = 2048

# medidas de la cara (m), con los pies en el origen y mirando a -Y
OJO_X, OJO_Z = 0.034, 1.600
CEJA_Z = 1.619
NARIZ_Z = 1.563
BOCA_Z = 1.527
GORRA_Z = 1.632

col = bpy.data.collections.get("William_Final") or bpy.data.collections.new("William_Final")
if col.name not in bpy.context.scene.collection.children:
    bpy.context.scene.collection.children.link(col)
for o in list(col.objects):
    me = o.data
    bpy.data.objects.remove(o, do_unlink=True)
    if me and me.users == 0:
        bpy.data.meshes.remove(me)

me = bpy.data.objects["Anciano"].data.copy()
me.name = "William_Final"
ob = bpy.data.objects.new("William_Final", me)
col.objects.link(ob)


def es_cabeza(p):
    return p.z > 1.44 and abs(p.x) < 0.14


# --- subdividir la cabeza
bm = bmesh.new()
bm.from_mesh(me)
aristas = [e for e in bm.edges if all(es_cabeza(v.co) for v in e.verts)]
bmesh.ops.subdivide_edges(bm, edges=aristas, cuts=4, use_grid_fill=True, smooth=0.6)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
bm.normal_update()


def g(x, z, cx, cz, sx, sz):
    return math.exp(-(((x - cx) / sx) ** 2 + ((z - cz) / sz) ** 2))


# --- esculpir (solo lo que mira al frente). +Y hunde, -Y saca
mueve = []
for v in bm.verts:
    p = v.co
    if not es_cabeza(p) or p.z > GORRA_Z - 0.004 or p.y > -0.02:
        continue
    frente = max(0.0, min(1.0, -v.normal.y * 1.6))
    x, z = p.x, p.z
    d = 0.0
    for s in (-1, 1):
        d += 0.013 * g(x, z, s * OJO_X, OJO_Z, 0.017, 0.011)          # cuenca
        d -= 0.0055 * g(x, z, s * OJO_X, OJO_Z - 0.001, 0.010, 0.0055)  # globo del ojo
        d -= 0.008 * g(x, z, s * 0.036, CEJA_Z, 0.024, 0.0055)         # ceja
        d -= 0.004 * g(x, z, s * 0.052, 1.570, 0.018, 0.014)           # pomulo
        d += 0.004 * g(x, z, s * 0.045, 1.546, 0.012, 0.016)           # mejilla hundida
        d -= 0.007 * g(x, z, s * 0.019, 1.539, 0.017, 0.0065)          # bigote
    d -= 0.004 * g(x, z, 0.0, NARIZ_Z, 0.010, 0.008)                   # punta de la nariz
    d += 0.007 * g(x, z, 0.0, BOCA_Z, 0.020, 0.0028)                   # boca
    d -= 0.004 * g(x, z, 0.0, BOCA_Z - 0.008, 0.017, 0.004)            # labio de abajo
    if z < BOCA_Z - 0.012:                                             # barba: mechones
        d -= 0.006 + 0.006 * noise.noise(Vector((x * 160, z * 40, 0.0)))
    mueve.append((v, d * frente))
for v, d in mueve:
    v.co.y += d
bm.to_mesh(me)
bm.free()
for p in me.polygons:
    p.use_smooth = True

# --- UV nuevas: la cabeza se agranda mientras se despliega, para que le toque mas textura
while me.uv_layers:
    me.uv_layers.remove(me.uv_layers[0])
me.uv_layers.new(name="UVMap")
originales = [v.co.copy() for v in me.vertices]
centro_cabeza = Vector((0, 0, 1.58))
for v in me.vertices:
    if es_cabeza(v.co):
        v.co = centro_cabeza + (v.co - centro_cabeza) * 3.0
bpy.ops.object.select_all(action='DESELECT')
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
bpy.ops.object.mode_set(mode='OBJECT')
for v, co in zip(me.vertices, originales):
    v.co = co
me.update()

# --- posicion 3D y normal de cada texel
pos = np.zeros((TAM, TAM, 3), np.float32)
nor = np.zeros((TAM, TAM, 3), np.float32)
lleno = np.zeros((TAM, TAM), bool)
uvs = me.uv_layers[0].data
normales = [Vector(v.normal) for v in me.vertices]
for p in me.polygons:
    li = list(p.loop_indices)
    t = np.array([[uvs[i].uv.x * TAM - 0.5, uvs[i].uv.y * TAM - 0.5] for i in li])
    P = np.array([me.vertices[me.loops[i].vertex_index].co for i in li])
    N = np.array([normales[me.loops[i].vertex_index] for i in li])
    x0, y0 = np.maximum(np.floor(t.min(0)).astype(int) - 1, 0)
    x1, y1 = np.minimum(np.ceil(t.max(0)).astype(int) + 1, TAM - 1)
    det = (t[1, 1] - t[2, 1]) * (t[0, 0] - t[2, 0]) + (t[2, 0] - t[1, 0]) * (t[0, 1] - t[2, 1])
    if abs(det) < 1e-9 or x1 < x0 or y1 < y0:
        continue
    X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
    a = ((t[1, 1] - t[2, 1]) * (X - t[2, 0]) + (t[2, 0] - t[1, 0]) * (Y - t[2, 1])) / det
    b = ((t[2, 1] - t[0, 1]) * (X - t[2, 0]) + (t[0, 0] - t[2, 0]) * (Y - t[2, 1])) / det
    c = 1 - a - b
    m = (a >= -0.02) & (b >= -0.02) & (c >= -0.02)
    if not m.any():
        continue
    w = np.stack([a[m], b[m], c[m]], 1)
    pos[Y[m], X[m]] = w @ P
    nor[Y[m], X[m]] = w @ N
    lleno[Y[m], X[m]] = True

# --- pintar
Q = pos[lleno]
Nn = nor[lleno]
x, y, z = Q[:, 0], Q[:, 1], Q[:, 2]
ax = np.abs(x)


def ruido(escala_x, escala_y, escala_z, semilla=0):
    """ruido de valor suave en 3D, de 0 a 1"""
    q = Q * np.array([escala_x, escala_y, escala_z], np.float32) + semilla * 17.31
    i = np.floor(q).astype(np.int64)
    f = q - i
    f = f * f * (3 - 2 * f)

    def h(dx, dy, dz):
        n = (i[:, 0] + dx) * 73856093 ^ (i[:, 1] + dy) * 19349663 ^ (i[:, 2] + dz) * 83492791
        return ((n % 10007) / 10006.0).astype(np.float32)
    r = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                r = r + h(dx, dy, dz) * (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
    return r


def paso(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


C = np.zeros((len(Q), 3), np.float32)


def poner(mascara, color):
    m = np.clip(mascara.astype(np.float32), 0, 1)[:, None]
    C[:] = C * (1 - m) + np.array(color, np.float32) * m


def oscurecer(mascara, cuanto):
    C[:] = C * (1 - np.clip(mascara, 0, 1) * cuanto)[:, None]


grano = ruido(260, 260, 260, 1)
manchas = ruido(38, 38, 38, 2)
cabeza = (z > 1.44) & (ax < 0.14)

# ropa
C[:] = (0.105, 0.135, 0.185)                                           # abrigo azul marino
poner(z < 0.66, (0.15, 0.125, 0.10))                                   # pantalon
poner(z < 0.13, (0.07, 0.055, 0.045))                                  # botas
poner((z > 0.925) & (z < 0.992) & (ax < 0.24), (0.20, 0.13, 0.07))     # cinturon
poner((z > 0.935) & (z < 0.985) & (ax < 0.035) & (y < -0.08), (0.55, 0.42, 0.18))  # hebilla
poner((x > 0.14) & (x < 0.30) & (z > 0.64) & (z < 0.95) & (y < -0.10), (0.42, 0.31, 0.12))  # farol
poner((x < -0.09) & (x > -0.25) & (z > 0.86) & (z < 1.00) & (y < -0.11), (0.22, 0.15, 0.09))  # bolsa
for bz in (1.208, 1.135, 1.080):
    for bx in (-0.060, 0.078):
        poner((np.hypot(x - bx, z - bz) < 0.017) & (y < -0.06), (0.60, 0.46, 0.20))
poner((ax > 0.285) & (z > 0.60) & (z < 0.80), (0.55, 0.40, 0.32))      # manos
C *= (0.82 + 0.36 * ruido(90, 90, 90, 3))[:, None]

# piel
# por debajo de la barbilla y a los lados es el cuello del abrigo, no piel
piel = cabeza & (z < GORRA_Z) & (ax < 0.112) & (z > 1.453 + np.clip(ax - 0.030, 0, 1) * 1.05) & ((z > 1.50) | (y < -0.035))
poner(piel, (0.66, 0.50, 0.40))
poner(piel * paso(0.55, 0.85, manchas) * 0.5, (0.55, 0.36, 0.30))
oscurecer(piel * (grano - 0.5) * 2, 0.10)
rojez = g_ = np.exp(-(((x) / 0.016) ** 2 + ((z - NARIZ_Z) / 0.015) ** 2))
poner(piel * rojez * 0.45, (0.66, 0.32, 0.27))
cara = piel & (y < -0.02)

# arrugas de la frente y patas de gallo
for az_ in (1.6265, 1.6320):
    oscurecer(cara * np.exp(-((z - az_ - 0.0015 * np.sin(x * 130)) / 0.0011) ** 2) * (ax < 0.05), 0.35)
for pend in (-0.35, 0.05, 0.45):
    d = z - OJO_Z - (ax - 0.048) * pend
    oscurecer(cara * np.exp(-(d / 0.0010) ** 2) * ((ax > 0.050) & (ax < 0.068)), 0.35)
# surco de la nariz a la boca
d = ax - (0.015 + (NARIZ_Z - z) * 0.55)
oscurecer(cara * np.exp(-(d / 0.0022) ** 2) * ((z < NARIZ_Z) & (z > 1.532)), 0.40)

# ojos: sombra de la cuenca, ojera, blanco, iris palido, pupila y parpado
dx = ax - OJO_X
oscurecer(cara * np.exp(-((dx / 0.020) ** 2 + ((z - OJO_Z) / 0.012) ** 2)), 0.45)
oscurecer(cara * np.exp(-((dx / 0.015) ** 2 + ((z - (OJO_Z - 0.0105)) / 0.0028) ** 2)), 0.30)
e = np.sqrt((dx / 0.0130) ** 2 + ((z - OJO_Z) / 0.0049) ** 2)
poner(cara * (1 - paso(0.85, 1.05, e)), (0.74, 0.71, 0.65))
r = np.hypot(dx, z - OJO_Z)
poner(cara * (1 - paso(0.0052, 0.0060, r)) * (e < 1), (0.33, 0.50, 0.56))
poner(cara * (1 - paso(0.0022, 0.0028, r)) * (e < 1), (0.02, 0.02, 0.02))
brillo = np.hypot((x - np.sign(x) * OJO_X) - 0.0018, z - OJO_Z - 0.0020)
poner(cara * (1 - paso(0.0009, 0.0015, brillo)), (0.95, 0.95, 0.92))
borde = np.exp(-((e - 1.0) / 0.16) ** 2)
poner(cara * borde * np.where(z > OJO_Z, 0.9, 0.45), (0.23, 0.14, 0.12))

# cejas, bigote, barba y pelo canos, con mechones
mechon = ruido(520, 520, 90, 4)
cana = (0.50 + 0.40 * mechon)[:, None] * np.array((0.98, 0.97, 0.93), np.float32)


def poner_cana(m):
    m = np.clip(m, 0, 1)[:, None]
    C[:] = C * (1 - m) + cana * m


ceja = np.exp(-(((ax - 0.036) / 0.025) ** 4 + ((z - CEJA_Z - 0.004 * np.sin((ax - 0.01) * 55) + 0.0035 * (grano - 0.5)) / 0.0052) ** 2))
poner_cana(cara * ceja * 1.8)

barba_alta = 1.522 + np.clip(ax - 0.022, 0, 1) * 1.25 + 0.010 * (ruido(130, 130, 130, 5) - 0.5)
barba = piel & (y < 0.035)
poner_cana(barba * (1 - paso(barba_alta - 0.007, barba_alta + 0.004, z)))
big = np.exp(-(((ax) / 0.043) ** 6 + ((z - (1.5405 - ax * 0.30)) / 0.0062) ** 2))
poner_cana(cara * big * 1.6)
oscurecer(cara * np.exp(-((x / 0.0035) ** 2)) * ((z > 1.534) & (z < 1.550)), 0.25)   # raya del bigote
labio = np.exp(-((x / 0.019) ** 4 + ((z - BOCA_Z + 0.005) / 0.0040) ** 2))
poner(cara * labio, (0.50, 0.28, 0.25))
boca = np.exp(-((x / 0.022) ** 6 + ((z - BOCA_Z) / 0.0022) ** 2))
poner(cara * boca, (0.09, 0.04, 0.04))

pelo = cabeza & (z < GORRA_Z + 0.002) & (z > 1.51) & (y > -0.005 - 0.015 * (ruido(120, 120, 120, 6)))
poner_cana(pelo.astype(np.float32))
oscurecer(pelo.astype(np.float32), 0.15)

# gorra de capitan
gorra = cabeza & ((z >= GORRA_Z + np.clip(y + 0.03, -1, 0) * 0.0) & (z >= 1.628))
gorra = gorra & ~((y < -0.02) & (ax < 0.07) & (z < GORRA_Z + 0.002))
poner(gorra, (0.075, 0.095, 0.155))
oscurecer(gorra * (ruido(200, 200, 200, 7) - 0.5) * 2, 0.18)
poner(gorra & (z < 1.662), (0.03, 0.035, 0.05))                        # banda
poner(gorra & (np.abs(z - 1.662) < 0.0035), (0.55, 0.42, 0.17))        # cordon dorado
escudo = np.hypot(x / 1.0, (z - 1.690) / 1.15)
poner(gorra * (y < -0.05) * (1 - paso(0.014, 0.017, escudo)), (0.62, 0.48, 0.20))
poner(gorra * (y < -0.05) * (1 - paso(0.006, 0.008, escudo)), (0.18, 0.12, 0.05))

# sombra propia en pliegues: lo que mira hacia abajo queda algo mas oscuro
C *= (0.82 + 0.18 * np.clip(Nn[:, 2] + 0.8, 0, 1))[:, None]

img = np.zeros((TAM, TAM, 3), np.float32)
img[lleno] = np.clip(C, 0, 1)
hecho = lleno.copy()
for _ in range(8):                                                     # margen alrededor de las islas
    for ejes in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        vecino = np.roll(hecho, ejes, (0, 1))
        nuevo = vecino & ~hecho
        img[nuevo] = np.roll(img, ejes, (0, 1))[nuevo]
        hecho |= nuevo

ruta_png = os.path.join(RAIZ, "Assets", "Textures", "Personajes", "William_c.png")
bimg = bpy.data.images.get("William_c")
if bimg:
    bpy.data.images.remove(bimg)
bimg = bpy.data.images.new("William_c", TAM, TAM, alpha=True)
rgba = np.ones((TAM, TAM, 4), np.float32)
rgba[:, :, :3] = img
bimg.pixels.foreach_set(rgba.ravel())
bimg.filepath_raw = ruta_png
bimg.file_format = 'PNG'
bimg.save()
bimg.source = 'FILE'
bimg.filepath = bpy.path.relpath(ruta_png)

mat = bpy.data.materials.get("M_William") or bpy.data.materials.new("M_William")
mat.use_nodes = True
nt = mat.node_tree
bsdf = nt.nodes.get("Principled BSDF")
bsdf.inputs["Roughness"].default_value = 0.85
tx = nt.nodes.get("Textura") or nt.nodes.new("ShaderNodeTexImage")
tx.name = "Textura"
tx.image = bimg
nt.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
me.materials.clear()
me.materials.append(mat)

bpy.ops.object.select_all(action='DESELECT')
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
fbx = os.path.join(RAIZ, "Assets", "Models", "Faro", "William_Final.fbx")
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, apply_scale_options='FBX_SCALE_ALL', bake_anim=False,
                         add_leaf_bones=False, object_types={'MESH'}, path_mode='STRIP', use_tspace=True)
print("WILLIAM exportado: %d vertices, %d texeles pintados" % (len(me.vertices), int(lleno.sum())))

if "--render" in args:
    out = args[args.index("--render") + 1]
    sc = bpy.data.scenes.new("rev")
    sc.collection.objects.link(ob)
    cd = bpy.data.cameras.new("c")
    cd.type = 'ORTHO'
    cam = bpy.data.objects.new("c", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.view_settings.view_transform = 'Standard'
    sc.render.resolution_x = sc.render.resolution_y = 800
    for nom, esc, alto, ang in (("cara", 0.34, 1.59, 0), ("cara34", 0.34, 1.59, 35), ("cuerpo", 1.95, 0.89, 0)):
        cd.ortho_scale = esc
        a = math.radians(ang)
        cam.location = (math.sin(a) * 4, -math.cos(a) * 4, alto)
        cam.rotation_euler = (math.radians(90), 0, a)
        sc.render.filepath = os.path.join(out, "will_%s.png" % nom)
        bpy.ops.render.render(write_still=True, scene=sc.name)
    bpy.data.scenes.remove(sc)

col.hide_render = True
col.hide_viewport = True
if "--save" in args:
    bpy.ops.wm.save_mainfile()
