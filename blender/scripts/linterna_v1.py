# Sala de la linterna v1:
#  - descansillo mas ancho (la escala de la trampilla quedaba medio fuera)
#  - muro de la linterna rebajado a 80 cm (llegaba a 2,7 m, por encima de los ojos: parecia una sala cerrada)
#  - vidrios nuevos hasta el techo con montantes de hierro y alfeizar
#  - lente de Fresnel sobre pedestal (en lugar de la caja opaca), llama y palanca para encender el faro
# Las piezas nuevas van en la coleccion Linterna_Faro (FBX propio).
# Uso:  blender -b el_misterio_del_faro.blend --python scripts/linterna_v1.py     (guarda el .blend y exporta Linterna_Faro.fbx)
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

S = bpy.context.scene
O = bpy.data.objects
RAIZ_PROYECTO = os.path.dirname(os.path.dirname(os.path.abspath(bpy.data.filepath)))
TC = Vector((-6.64, 89.52))            # eje de la torre
CL = Vector((-6.77, 89.20))            # eje de la linterna (donde esta la luz del faro)
PISO = 46.56
CORTE = 47.35                          # hasta aqui llega ahora el muro
VIDRIO_ALTO = 52.9


def caja(bm, centro, ejex, ejey, ejez):
    """paralelepipedo: los tres vectores son los medios lados"""
    v = [bm.verts.new(centro + ejex * a + ejey * b + ejez * c) for a in (-1, 1) for b in (-1, 1) for c in (-1, 1)]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        bm.faces.new([v[i] for i in f])


def barra(bm, p0, p1, g, g2=None):
    z = p1 - p0
    largo = z.length
    z.normalize()
    ref = Vector((0, 0, 1)) if abs(z.z) < 0.9 else Vector((1, 0, 0))
    x = z.cross(ref).normalized()
    y = z.cross(x).normalized()
    caja(bm, (p0 + p1) / 2, x * g, y * (g2 or g), z * (largo / 2))


def torno(bm, centro, perfil, seg=32, cerrar=False):
    """superficie de revolucion alrededor del eje vertical: perfil = [(radio, z), ...]"""
    anillos = []
    for r, z in perfil:
        anillos.append([bm.verts.new((centro.x + r * math.cos(2 * math.pi * i / seg), centro.y + r * math.sin(2 * math.pi * i / seg), z)) for i in range(seg)])
    for a, b in zip(anillos, anillos[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if cerrar:
        bm.faces.new(anillos[0][::-1])
        bm.faces.new(anillos[-1])


def uv_cubica(me):
    capa = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        eje = max(range(3), key=lambda i: abs(p.normal[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            capa.data[li].uv = (co.y, co.z) if eje == 0 else (co.x, co.z) if eje == 1 else (co.x, co.y)


def nuevo(nombre, bm, col, material, origen=None, uv=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if origen is not None:
        bmesh.ops.translate(bm, verts=bm.verts[:], vec=-origen)
    me = bpy.data.meshes.new(nombre)
    bm.to_mesh(me)
    bm.free()
    if uv:
        uv_cubica(me)
    me.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    o = bpy.data.objects.new(nombre, me)
    if origen is not None:
        o.location = origen
    col.objects.link(o)
    return o


def paneles():
    """caras grandes del vidrio antiguo: [(esquina_izq, esquina_der)] en planta"""
    o = O["Cylinder.058"]
    res = []
    for p in o.data.polygons:
        vs = [o.matrix_world @ o.data.vertices[i].co for i in p.vertices]
        c = sum(vs, Vector()) / len(vs)
        n = (o.matrix_world.to_3x3() @ p.normal).normalized()
        radial = Vector((c.x - CL.x, c.y - CL.y, 0)).normalized()
        bajos = sorted({(round(v.x, 3), round(v.y, 3)) for v in vs})
        if len(vs) == 4 and n.dot(radial) > 0.9 and len(bajos) >= 2:
            a, b = Vector((*bajos[0], 0)), Vector((*bajos[-1], 0))
            if (b - a).length > 1.0:
                res.append((a, b))
    return res


def rebajar_muro():
    """corta a la altura CORTE los panos de muro de la linterna (los postes, que llegan al techo, no se tocan)"""
    o = O["Cube.010"]
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(o.matrix_world)
    bm.verts.ensure_lookup_table()
    vistos = set()
    elegidas = []
    for v0 in bm.verts:
        if v0 in vistos:
            continue
        pila, isla = [v0], []
        vistos.add(v0)
        while pila:
            v = pila.pop()
            isla.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in vistos:
                    vistos.add(w)
                    pila.append(w)
        radios = [math.hypot(v.co.x - TC.x, v.co.y - TC.y) for v in isla]
        zs = [v.co.z for v in isla]
        if min(radios) > 4.3 and max(radios) < 5.7 and min(zs) > 46.4 and 48.5 < max(zs) < 49.5:
            elegidas.append(isla)
    verts = [v for isla in elegidas for v in isla]
    aristas = list({e for v in verts for e in v.link_edges})
    caras = list({f for v in verts for f in v.link_faces})
    bmesh.ops.bisect_plane(bm, geom=verts + aristas + caras, plane_co=Vector((0, 0, CORTE)), plane_no=Vector((0, 0, 1)),
                           clear_outer=True, clear_inner=False)
    bm.transform(o.matrix_world.inverted())
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    return len(elegidas)


if not S.get("linterna_v1"):
    bpy.context.view_layer.update()
    col = bpy.data.collections.get("Linterna_Faro")
    if col is None:
        col = bpy.data.collections.new("Linterna_Faro")
        S.collection.children.link(col)
    lados = paneles()
    print("PANELES", len(lados))

    # ---------------- vidrios, montantes y alfeizar
    vidrio = bmesh.new()
    marco = bmesh.new()
    uvs = []
    arriba = Vector((0, 0, 1))
    for a, b in lados:
        ancho = (b - a).length
        t = (b - a) / ancho
        medio = (a + b) / 2
        radial = Vector((medio.x - CL.x, medio.y - CL.y, 0))
        radial = (radial - t * radial.dot(t)).normalized()
        z0 = CORTE + 0.08
        centro = medio + Vector((0, 0, (z0 + VIDRIO_ALTO) / 2))
        caja(vidrio, centro, t * (ancho / 2 + 0.04), radial * 0.008, arriba * ((VIDRIO_ALTO - z0) / 2))
        for k in (0.0, 0.5, 1.0):
            p = a.lerp(b, k)
            g = 0.025 if k == 0.5 else 0.05
            barra(marco, p + Vector((0, 0, CORTE)), p + Vector((0, 0, VIDRIO_ALTO)), g)
        for z, g in ((49.0, 0.028), (50.9, 0.028), (VIDRIO_ALTO - 0.03, 0.06)):
            barra(marco, a - t * 0.03 + Vector((0, 0, z)), b + t * 0.03 + Vector((0, 0, z)), g)
        # alfeizar ancho: tapa el canto del muro cortado
        caja(marco, medio - radial * 0.03 + Vector((0, 0, CORTE + 0.03)), t * (ancho / 2 + 0.14), radial * 0.30, arriba * 0.065)
    # montante grueso donde se juntan los panos de dos en dos (el vidrio antiguo traia ahi sus propios montantes)
    extremos = [e for par in lados for e in par]
    for i, p in enumerate(extremos):
        for q in extremos[i + 1:]:
            hueco = (q - p).length
            if 0.04 < hueco < 0.45:
                m = (p + q) / 2
                barra(marco, m + Vector((0, 0, CORTE)), m + Vector((0, 0, VIDRIO_ALTO)), hueco / 2 + 0.03)
                print("MONTANTE", round(hueco, 2))
    nuevo("Linterna_Vidrio", vidrio, col, "M_Linterna_Vidrio")
    nuevo("Linterna_Marco", marco, col, "Escalera_Hierro")
    # la textura del vidrio se repite cada 2 m y cubre toda la altura
    me = O["Linterna_Vidrio"].data
    capa = me.uv_layers[0]
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            ang = math.atan2(co.y - CL.y, co.x - CL.x)
            capa.data[li].uv = (ang * 5.0 / 2.0, (co.z - CORTE) / (VIDRIO_ALTO - CORTE))

    # ---------------- pedestal, engranaje y llama
    c = Vector((CL.x, CL.y, 0))
    bm = bmesh.new()
    torno(bm, c, [(1.05, PISO), (1.05, PISO + 0.16), (0.55, PISO + 0.34), (0.38, PISO + 0.55), (0.38, 48.55),
                  (0.55, 48.80), (1.12, 48.92), (1.12, 49.06)], 24, cerrar=True)
    for i in range(36):
        a = 2 * math.pi * i / 36
        d = Vector((math.cos(a), math.sin(a), 0))
        caja(bm, c + d * 1.15 + Vector((0, 0, 48.99)), d * 0.055, Vector((-d.y, d.x, 0)) * 0.045, arriba * 0.055)
    barra(bm, c + Vector((0, 0, 49.06)), c + Vector((0, 0, 50.42)), 0.05)           # quemador
    torno(bm, c, [(0.06, 50.36), (0.2, 50.42), (0.2, 50.47), (0.07, 50.5)], 16, cerrar=True)
    nuevo("Lente_Pedestal", bm, col, "Escalera_Hierro")

    eje = Vector((CL.x, CL.y, 50.6))
    bm = bmesh.new()
    torno(bm, c, [(0.001, 50.47), (0.10, 50.55), (0.12, 50.68), (0.07, 50.86), (0.001, 51.0)], 12)
    nuevo("Lente_Llama", bm, col, "M_Lente_Llama", origen=eje)

    # ---------------- lente de Fresnel: aros prismaticos en forma de barril
    def radio(z):
        return 0.98 * math.sqrt(max(0.0, 1 - 0.42 * ((z - 50.6) / 1.45) ** 2))

    bm = bmesh.new()
    z = 49.22
    while z < 51.98:
        paso = 0.46 if abs(z + 0.23 - 50.6) < 0.2 else 0.17
        if paso > 0.3:                       # banda central abombada
            torno(bm, c, [(radio(z), z), (radio(z + paso / 2) + 0.12, z + paso / 2), (radio(z + paso), z + paso)])
        else:                                # prisma en diente de sierra
            torno(bm, c, [(radio(z) - 0.02, z), (radio(z) + 0.075, z + 0.045), (radio(z + paso) - 0.02, z + paso - 0.012)])
        z += paso
    nuevo("Lente_Cristal", bm, col, "M_Lente_Cristal", origen=eje)

    bm = bmesh.new()
    abajo, alto = 49.14, 52.06
    for z0, z1, r in ((abajo - 0.08, abajo + 0.08, radio(abajo) + 0.1), (alto - 0.06, alto + 0.1, radio(alto) + 0.1)):
        torno(bm, c, [(r - 0.14, z0), (r, z0), (r, z1), (r - 0.14, z1), (r - 0.14, z0)])
    for i in range(8):
        a = 2 * math.pi * (i + 0.5) / 8
        d = Vector((math.cos(a), math.sin(a), 0))
        zs = [abajo + (alto - abajo) * k / 8 for k in range(9)]
        for za, zb in zip(zs, zs[1:]):
            barra(bm, c + d * (radio(za) + 0.095) + Vector((0, 0, za)), c + d * (radio(zb) + 0.095) + Vector((0, 0, zb)), 0.018)
    torno(bm, c, [(radio(alto) + 0.06, alto + 0.08), (0.5, alto + 0.32), (0.16, alto + 0.46), (0.12, alto + 0.66), (0.001, alto + 0.72)], 16)
    nuevo("Lente_Aros", bm, col, "M_Linterna_Laton", origen=eje)

    # ---------------- consola con palanca, junto al sitio por donde se llega
    llegada = Vector((-7.25, 91.16, 0))                     # donde aparece George (coordenadas de Blender)
    d = Vector((llegada.x - CL.x, llegada.y - CL.y, 0)).normalized()
    d = Matrix.Rotation(math.radians(48), 4, 'Z') @ d
    lado = Vector((-d.y, d.x, 0))
    base = c + d * 2.15
    bm = bmesh.new()
    caja(bm, base + Vector((0, 0, PISO + 0.05)), d * 0.30, lado * 0.36, arriba * 0.05)
    caja(bm, base + Vector((0, 0, PISO + 0.52)), d * 0.17, lado * 0.24, arriba * 0.45)
    for s_ in (-0.09, 0.09):                                # horquilla de la palanca
        caja(bm, base + lado * s_ + Vector((0, 0, PISO + 1.07)), d * 0.07, lado * 0.025, arriba * 0.11)
    nuevo("Palanca_Consola", bm, col, "Escalera_Hierro")
    pivote = base + Vector((0, 0, PISO + 1.10))
    bm = bmesh.new()
    punta = pivote + d * 0.30 + Vector((0, 0, 0.52))        # arriba: apagado (inclinada hacia quien la usa)
    barra(bm, pivote, punta, 0.026)
    barra(bm, punta - lado * 0.09, punta + lado * 0.09, 0.036)
    barra(bm, pivote - lado * 0.13, pivote + lado * 0.13, 0.024)
    nuevo("Palanca_Faro", bm, col, "M_Linterna_Laton", origen=pivote)

    # ---------------- descansillo ancho
    bm = bmesh.new()
    a0, a1 = math.radians(54.4), math.radians(142.0)
    seg = 14
    filas = []
    for k in range(seg + 1):
        a = a0 + (a1 - a0) * k / seg
        filas.append([bm.verts.new((TC.x + r * math.cos(a), TC.y + r * math.sin(a), z)) for r, z in ((0.55, 43.46), (5.2, 43.46), (5.2, 43.34), (0.55, 43.34))])
    for f, g in zip(filas, filas[1:]):
        for i in range(4):
            bm.faces.new((f[i], f[(i + 1) % 4], g[(i + 1) % 4], g[i]))
    bm.faces.new(filas[0][::-1])
    bm.faces.new(filas[-1])
    nuevo("Linterna_Descansillo", bm, col, "Escalera_Hierro")

    print("MURO REBAJADO islas", rebajar_muro())
    d_viejo = O.get("Escalera_Torre_Descansillo")
    if d_viejo:
        me = d_viejo.data
        bpy.data.objects.remove(d_viejo, do_unlink=True)
        bpy.data.meshes.remove(me)
    for n in ("Cylinder.056", "Cylinder.058"):             # vidrios antiguos (opacos): quedan ocultos
        O[n].hide_render = True
        O[n].hide_set(True)

    S["linterna_v1"] = 1
    bpy.ops.wm.save_mainfile()
    print("LINTERNA V1 OK")

col = bpy.data.collections["Linterna_Faro"]
objs = list(col.objects)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(RAIZ_PROYECTO, "Assets", "Models", "Faro", "Linterna_Faro.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_anim=False, add_leaf_bones=False,
                         object_types={'MESH'}, path_mode='STRIP', use_tspace=False)
print("EXPORTADO Linterna_Faro", [o.name for o in objs])
