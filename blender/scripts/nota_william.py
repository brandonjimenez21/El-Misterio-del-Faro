# La nota del tio William, clavada en la columna NORTE de la sala de la linterna (la que mira al muelle).
# Uso (desde blender/):  blender -b el_misterio_del_faro.blend --python scripts/nota_william.py
# Posicion medida en Unity sobre la cara plana de la columna; Unity(x, y, z) = Blender(-x, z, -y).
import bpy, bmesh, math, os
from mathutils import Vector

RAIZ = os.path.dirname(bpy.data.filepath)
RAIZ_PROYECTO = os.path.dirname(RAIZ)
CENTRO = Vector((-6.694, 84.513, 48.2))
NORMAL = Vector((0.016, 1.0, 0.0)).normalized()       # hacia el centro de la sala
ARRIBA = Vector((0, 0, 1))
DERECHA = ARRIBA.cross(NORMAL).normalized()              # derecha de quien la lee
ANCHO, ALTO = 0.30, 0.40
TORCIDA = math.radians(-2.5)

col = bpy.data.collections.get("Nota_William")
if col is None:
    col = bpy.data.collections.new("Nota_William")
    bpy.context.scene.collection.children.link(col)
for o in list(col.objects):
    bpy.data.objects.remove(o)

def material(nombre, color):
    m = bpy.data.materials.get(nombre) or bpy.data.materials.new(nombre)
    m.diffuse_color = color
    return m

def objeto(nombre, bm, mat):
    me = bpy.data.meshes.new(nombre)
    bm.to_mesh(me); bm.free()
    me.materials.append(mat)
    o = bpy.data.objects.new(nombre, me)
    o.location = CENTRO
    col.objects.link(o)
    return o

# hoja: rejilla con las esquinas de abajo un poco levantadas
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
N, M = 6, 8
d = DERECHA * math.cos(TORCIDA) + ARRIBA * math.sin(TORCIDA)
a = ARRIBA * math.cos(TORCIDA) - DERECHA * math.sin(TORCIDA)
v = []
for j in range(M + 1):
    for i in range(N + 1):
        s, t = i / N, j / M
        curva = 0.014 * (1 - t) ** 3 * abs(2 * s - 1) ** 2
        v.append(bm.verts.new(d * ((s - 0.5) * ANCHO) + a * ((t - 0.5) * ALTO) + NORMAL * curva))
for j in range(M):
    for i in range(N):
        k = j * (N + 1) + i
        cara = bm.faces.new((v[k], v[k + 1], v[k + N + 2], v[k + N + 1]))
        for loop, (di, dj) in zip(cara.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            loop[uv].uv = ((i + di) / N, (j + dj) / M)
        cara.normal_update()
        assert cara.normal.dot(NORMAL) > 0.5, "la hoja mira al reves"
objeto("Nota_William", bm, material("M_Nota_William", (0.75, 0.65, 0.45, 1)))

# clavo: cabeza corta cerca del borde superior
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.012, radius2=0.009, depth=0.016)
giro = Vector((0, 0, 1)).rotation_difference(NORMAL).to_matrix()
for vert in bm.verts:
    vert.co = giro @ vert.co + a * (ALTO / 2 - 0.028) + NORMAL * 0.008
objeto("Nota_William_Clavo", bm, material("M_Clavo", (0.1, 0.08, 0.06, 1)))

bpy.ops.wm.save_mainfile()
bpy.ops.object.select_all(action='DESELECT')
for o in col.objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(RAIZ_PROYECTO, "Assets", "Models", "Faro", "Nota_William.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_anim=False, add_leaf_bones=False,
                         object_types={'MESH'}, path_mode='STRIP', use_tspace=False)
print("EXPORTADO Nota_William", [o.name for o in col.objects])
