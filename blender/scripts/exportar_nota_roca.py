# Exporta la coleccion Nota_Roca a Assets/Models/Faro/Nota_Roca.fbx (aparte del FBX del puzle 2). No guarda el .blend.
# Uso: blender -b el_misterio_del_faro.blend --python scripts/exportar_nota_roca.py
import bpy, os
RAIZ = os.path.dirname(os.path.dirname(os.path.abspath(bpy.data.filepath)))
objs = list(bpy.data.collections["Nota_Roca"].objects)
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(RAIZ, "Assets", "Models", "Faro", "Nota_Roca.fbx"), use_selection=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_anim=False, add_leaf_bones=False, object_types={'MESH'},
                         path_mode='STRIP', use_tspace=True, axis_forward='-Z', axis_up='Y')
print("EXPORTADO", [o.name for o in objs])
