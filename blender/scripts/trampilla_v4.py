# Trampilla v4: la escala queda entera DENTRO del hueco (antes los largueros atravesaban el piso por fuera), el hueco se forra con
# chapa (antes se veia el interior hueco del suelo) y un brocal ancho en el piso de arriba tapa el reborde que mordia la placa.
# La placa y los herrajes suben para asentar en el brocal. Las piezas nuevas van en la coleccion Trampilla_Faro (FBX propio).
# Uso:  blender -b el_misterio_del_faro.blend --python scripts/trampilla_v4.py      (guarda el .blend y exporta Trampilla_Faro.fbx)
import bpy, bmesh, math, os
from mathutils import Vector

S = bpy.context.scene
O = bpy.data.objects
RAIZ_PROYECTO = os.path.dirname(os.path.dirname(os.path.abspath(bpy.data.filepath)))

TC = Vector((-6.64, 89.52))
HC = Vector((-7.79, 92.61))                       # centro de la trampilla
rad2 = (HC - TC).normalized()
RAD = Vector((rad2.x, rad2.y, 0))                 # hacia fuera de la torre
TAN = Vector((-rad2.y, rad2.x, 0))
C = Vector((HC.x, HC.y, 0))

DESCANSILLO = 43.46
PLACA_ARRIBA_NUEVA = 46.67                        # el reborde del piso llega a 46,61: la placa queda por encima


def mundo(u, v, z):
    """u = hacia fuera, v = de lado (metros desde el centro de la trampilla), z = altura"""
    return C + RAD * u + TAN * v + Vector((0, 0, z))


def barra(bm, p0, p1, g):
    z = (p1 - p0).normalized()
    ref = Vector((0, 0, 1)) if abs(z.z) < 0.9 else Vector((1, 0, 0))
    x = z.cross(ref).normalized() * g
    y = z.cross(x).normalized() * g
    a = [bm.verts.new(p0 + x * sx + y * sy) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    b = [bm.verts.new(p1 + x * sx + y * sy) for sx, sy in ((1, 1), (-1, 1), (-1, -1), (1, -1))]
    for k in range(4):
        bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(a[::-1])
    bm.faces.new(b)


def anillo(bm, dentro, fuera, z0, z1):
    """marco cuadrado macizo (4 caras interiores, 4 exteriores, tapa y fondo)"""
    esquinas = ((1, 1), (-1, 1), (-1, -1), (1, -1))
    i0 = [bm.verts.new(mundo(dentro * a, dentro * b, z0)) for a, b in esquinas]
    i1 = [bm.verts.new(mundo(dentro * a, dentro * b, z1)) for a, b in esquinas]
    e0 = [bm.verts.new(mundo(fuera * a, fuera * b, z0)) for a, b in esquinas]
    e1 = [bm.verts.new(mundo(fuera * a, fuera * b, z1)) for a, b in esquinas]
    for k in range(4):
        j = (k + 1) % 4
        bm.faces.new((i0[k], i1[k], i1[j], i0[j]))
        bm.faces.new((e0[k], e0[j], e1[j], e1[k]))
        bm.faces.new((i1[k], e1[k], e1[j], i1[j]))
        bm.faces.new((i0[k], i0[j], e0[j], e0[k]))


def uv_cubica(me):
    """una unidad de textura por metro, proyectada segun la cara"""
    capa = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = p.normal
        eje = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            capa.data[li].uv = (co.y, co.z) if eje == 0 else (co.x, co.z) if eje == 1 else (co.x, co.y)


def nuevo(nombre, bm, col):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(nombre)
    bm.to_mesh(me)
    bm.free()
    uv_cubica(me)
    me.materials.append(bpy.data.materials["Escalera_Hierro"] if "Escalera_Hierro" in bpy.data.materials else bpy.data.materials.new("Escalera_Hierro"))
    o = bpy.data.objects.new(nombre, me)
    col.objects.link(o)
    return o


if not S.get("trampilla_v4"):
    bpy.context.view_layer.update()
    col = bpy.data.collections.get("Trampilla_Faro")
    if col is None:
        col = bpy.data.collections.new("Trampilla_Faro")
        S.collection.children.link(col)

    # la placa (y sus herrajes) suben hasta el brocal
    placa = O["Trampilla_Placa"]
    arriba = max((placa.matrix_world @ Vector(c)).z for c in placa.bound_box)
    sube = PLACA_ARRIBA_NUEVA - arriba
    for n in ("Trampilla_Placa", "Trampilla_Herrajes"):
        m = O[n].matrix_world.copy()
        m.translation.z += sube
        O[n].matrix_world = m

    for n in ("Trampilla_Marco", "Escalera_Torre_Escala"):
        if n in O:
            me = O[n].data
            bpy.data.objects.remove(O[n], do_unlink=True)
            bpy.data.meshes.remove(me)

    # forro del hueco (la placa descansa sobre el) y brocal en el piso de arriba
    bm = bmesh.new()
    anillo(bm, 0.70, 0.765, 45.91, PLACA_ARRIBA_NUEVA - 0.05)
    anillo(bm, 0.748, 0.93, 46.54, PLACA_ARRIBA_NUEVA)
    # remaches del brocal
    for u in (-0.84, -0.42, 0.0, 0.42, 0.84):
        for a, b in ((u, 0.84), (u, -0.84), (0.84, u), (-0.84, u)):
            barra(bm, mundo(a, b, PLACA_ARRIBA_NUEVA - 0.01), mundo(a, b, PLACA_ARRIBA_NUEVA + 0.012), 0.025)
    nuevo("Trampilla_Brocal", bm, col)

    # escala de mano: del descansillo hasta justo debajo de la placa, toda dentro del hueco
    bm = bmesh.new()
    U_BASE, U_ALTO, Z_ALTO = -1.10, -0.58, 46.45
    for lado in (-0.28, 0.28):
        barra(bm, mundo(U_BASE, lado, DESCANSILLO), mundo(U_ALTO, lado, Z_ALTO), 0.03)
        # gancho que la sujeta al forro del hueco
        barra(bm, mundo(U_ALTO - 0.02, lado, Z_ALTO - 0.12), mundo(-0.71, lado, Z_ALTO - 0.12), 0.015)
    pasos = 9
    for i in range(1, pasos + 1):
        t = i / (pasos + 0.4)
        z = DESCANSILLO + (Z_ALTO - DESCANSILLO) * t
        u = U_BASE + (U_ALTO - U_BASE) * t
        barra(bm, mundo(u, -0.28, z), mundo(u, 0.28, z), 0.022)
    nuevo("Escalera_Mano_Trampilla", bm, col)

    S["trampilla_v4"] = 1
    bpy.ops.wm.save_mainfile()
    print("TRAMPILLA V4 OK  placa sube", round(sube, 3))

# exportar la coleccion nueva (sin hornear)
col = bpy.data.collections["Trampilla_Faro"]
objs = list(col.objects)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(RAIZ_PROYECTO, "Assets", "Models", "Faro", "Trampilla_Faro.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_anim=False, add_leaf_bones=False,
                         object_types={'MESH'}, path_mode='STRIP', use_tspace=False)
print("EXPORTADO Trampilla_Faro", [o.name for o in objs])
