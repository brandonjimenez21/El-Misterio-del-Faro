# Poste_3_Fin flotaba: su base (8 x 8.6 m) quedaba 0.25-0.6 m por encima del terreno. Se baja 0.55 m (base, cabeza y luz) para que se hunda
# en la tierra. En Unity el puzle 2 esta horneado (NO re-exportar): se aplica el mismo desplazamiento a los objetos Poste_3_Fin* de la escena.
# Uso: blender -b archivo.blend --python hundir_poste3.py -- [--save]
import bpy, sys
DZ = -0.55
for o in bpy.data.objects:
    if o.name.startswith("Poste_3_Fin_") or o.name == "Luz_Poste_3_Fin":
        if o.get("hundido"):
            print("YA", o.name); continue
        mw = o.matrix_world.copy()
        mw.translation.z += DZ
        o.matrix_world = mw
        o["hundido"] = True
        print("MOVIDO", o.name, round(o.matrix_world.translation.z, 2))
if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
