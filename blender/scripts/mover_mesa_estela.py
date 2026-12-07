# Acerca la mesa de navegacion (con mapa, bitacora y su luz) al obelisco Estela_Mareas: desplazamiento Blender (+5.4, +1.76, +0.03)
# = a 4.5 m del pivote de la estela, en suelo llano (desnivel 7 cm) y sin pisar el camino oculto del puente. Repetible: no lo hace dos veces.
# Uso: blender -b el_misterio_del_faro.blend --python scripts/mover_mesa_estela.py -- [--save]
import bpy, sys
from mathutils import Vector
O = bpy.data.objects
mesa = O["Mesa_Navegacion"]
if mesa.get("acercada_estela"):
    print("YA_ACERCADA"); sys.exit(0)
d = Vector((5.4, 1.76, 0.03))
for n in ["Mesa_Navegacion", "Mapa_Costa", "Bitacora_Farero", "Luz_Mesa_Estela"]:
    O[n].location += d
    L = O[n].location
    print("MOVIDO", n, tuple(round(v, 3) for v in L), "unity", (round(-L.x, 3), round(L.z, 3), round(-L.y, 3)))
mesa["acercada_estela"] = True
if "--save" in sys.argv:
    bpy.ops.wm.save_mainfile()
