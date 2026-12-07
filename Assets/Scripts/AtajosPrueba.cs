#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Atajos para probar sin repetir el recorrido. SOLO existen en el editor de Unity (no van en el juego compilado). En Play:
///   F9  = frente al candado, ya listo para abrirse con 2004 (niebla y fase inversa dadas por hechas).
///   F10 = frente al candado, antes de la niebla (para probar: examinar candado, releer la bitacora, fase inversa).
/// Conviene darle a Play de nuevo antes de usar otro atajo: no deshacen lo que ya haya pasado.
/// </summary>
public class AtajosPrueba : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        if (FindFirstObjectByType<JugadorControl>() != null) new GameObject("Atajos_Prueba").AddComponent<AtajosPrueba>();
    }

    void Update()
    {
        var teclado = Keyboard.current;
        if (teclado == null) return;
        if (teclado.f9Key.wasPressedThisFrame) IrAlCandado(true);
        if (teclado.f10Key.wasPressedThisFrame) IrAlCandado(false);
    }

    void IrAlCandado(bool listoParaAbrir)
    {
        var jugador = FindFirstObjectByType<JugadorControl>();
        var candado = FindFirstObjectByType<PuzzleCandadoCombinacion>();
        var cabana = GameObject.Find("Faro_Cabana");
        if (jugador == null || candado == null || cabana == null || jugador.InterfazModal || jugador.controlBloqueado) return;
        if (PensamientosGeorge.NieblaEnCurso) { Debug.LogWarning("[Atajo] La niebla esta en marcha: dale a Play de nuevo."); return; }

        // el camino queda abierto, como al resolver el puzle 2 por primera vez
        var roca = FindFirstObjectByType<BloqueoSendero>();
        if (roca != null && !roca.Abierto) { roca.Abrir(); PensamientosGeorge.CaminoAbierto(); }
        PensamientosGeorge.CandadoExaminado = listoParaAbrir;
        PensamientosGeorge.NieblaHecha = listoParaAbrir;

        // delante del candado, por fuera de la cabana y mirandolo
        Vector3 centroCandado = candado.GetComponentInChildren<Renderer>().bounds.center;
        Vector3 centroCabana = centroCandado;
        foreach (var r in cabana.GetComponentsInChildren<Renderer>(true))
            if (r.name == "Cube.061") centroCabana = r.bounds.center;
        Vector3 fuera = Vector3.ProjectOnPlane(centroCandado - centroCabana, Vector3.up).normalized;
        Vector3 pies = centroCandado + fuera * 1.7f;
        if (Physics.Raycast(pies + Vector3.up * 0.5f, Vector3.down, out var suelo, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore))
            pies.y = suelo.point.y + 0.05f;
        jugador.Teletransportar(pies, -fuera);
        Debug.Log("[Atajo] Frente al candado " + (listoParaAbrir ? "(listo para abrir: 2004)" : "(antes de la niebla)"));
    }
}
#endif
