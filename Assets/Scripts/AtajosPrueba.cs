#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Atajos para probar sin repetir el recorrido. SOLO existen en el editor de Unity (no van en el juego compilado). En Play:
///   F5  = planta la figura del cuidador delante de ti y la deja quieta (F5 otra vez la quita).
///   F6  = sube directamente a la sala de la linterna (para probar la palanca del faro).
///   F7  = al pie de la escala de la trampilla, ya destrabada (para probar la subida).
///   F8  = dentro del faro, frente a la caldera (para probar el puzle 3).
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
        if (teclado.f5Key.wasPressedThisFrame) VerLaFigura();
        if (teclado.f6Key.wasPressedThisFrame) IrALaLinterna();
        if (teclado.f7Key.wasPressedThisFrame) IrALaTrampilla();
        if (teclado.f8Key.wasPressedThisFrame) IrDentroDelFaro();
        if (teclado.f9Key.wasPressedThisFrame) IrAlCandado(true);
        if (teclado.f10Key.wasPressedThisFrame) IrAlCandado(false);
    }

    void VerLaFigura()
    {
        var jugador = FindFirstObjectByType<JugadorControl>();
        var sombra = FindFirstObjectByType<FiguraDistante>(FindObjectsInactive.Include);
        if (jugador == null || sombra == null || sombra.figura == null) return;
        if (!sombra.enabled)                      // ya estaba puesta: se quita y vuelve a comportarse como siempre
        {
            sombra.OcultarYa();
            sombra.enabled = true;
            return;
        }
        sombra.enabled = false;                   // sin esto se desvanece al mirarla o al acercarse
        var ojos = Camera.main != null ? Camera.main.transform : jugador.transform;
        Vector3 frente = Vector3.ProjectOnPlane(ojos.forward, Vector3.up).normalized;
        Vector3 sitio = jugador.transform.position + frente * 8f;
        if (Physics.Raycast(sitio + Vector3.up * 4f, Vector3.down, out var suelo, 20f, ~(1 << 2), QueryTriggerInteraction.Ignore)) sitio = suelo.point;
        sombra.figura.transform.SetPositionAndRotation(sitio, Quaternion.LookRotation(-frente) * Quaternion.Euler(0f, 180f, 0f));
        sombra.figura.SetActive(true);
        Debug.Log("[Atajo] La figura, a 8 m delante");
    }

    void IrALaLinterna()
    {
        var jugador = FindFirstObjectByType<JugadorControl>();
        if (jugador == null || jugador.InterfazModal || jugador.controlBloqueado || SubidaTrampilla.Arriba) return;
        IrALaTrampilla();
        foreach (var puerta in FindObjectsByType<PuertaInteractuable>(FindObjectsSortMode.None))
            if (puerta.name.StartsWith("Trampilla")) puerta.Interactuar(jugador);      // la misma subida que con E
    }

    void IrALaTrampilla()
    {
        var jugador = FindFirstObjectByType<JugadorControl>();
        if (jugador == null || jugador.InterfazModal || jugador.controlBloqueado || SubidaTrampilla.Arriba) return;
        IrDentroDelFaro();
        foreach (var puerta in FindObjectsByType<PuertaInteractuable>(FindObjectsSortMode.None))
            if (puerta.name.StartsWith("Trampilla")) puerta.Desbloquear();
        // en el descansillo, mirando la escala
        var pies = new Vector3(7.79f, 43.52f, -92.61f) - SubidaTrampilla.Fuera * 1.9f;
        jugador.Teletransportar(pies, SubidaTrampilla.Fuera);
        Debug.Log("[Atajo] Al pie de la trampilla");
    }

    void IrDentroDelFaro()
    {
        var jugador = FindFirstObjectByType<JugadorControl>();
        if (jugador == null || jugador.InterfazModal || jugador.controlBloqueado) return;
        // mismo estado que despues de entrar por el candado
        var roca = FindFirstObjectByType<BloqueoSendero>();
        if (roca != null && !roca.Abierto) { roca.Abrir(); PensamientosGeorge.CaminoAbierto(); }
        PensamientosGeorge.CandadoExaminado = PensamientosGeorge.NieblaHecha = true;

        var pies = new Vector3(-1.9f, 9f, -96.2f);
        if (Physics.Raycast(pies, Vector3.down, out var suelo, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)) pies.y = suelo.point.y + 0.05f;
        jugador.Teletransportar(pies, new Vector3(-0.6f, 0f, 0.8f));
        Debug.Log("[Atajo] Dentro del faro, frente a la caldera");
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
