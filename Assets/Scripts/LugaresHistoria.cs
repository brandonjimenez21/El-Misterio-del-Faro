using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pensamientos de George al acercarse a los lugares con historia (el barco de piedras, las runas, los restos del naufragio...).
/// Cada lugar habla UNA vez, con una o dos frases, y entre un lugar y otro pasa un tiempo para no saturar. Se crea solo.
/// Si el jugador se va antes de poder leerlas, se retiran y el lugar vuelve a hablar cuando regrese.
/// </summary>
public class LugaresHistoria : MonoBehaviour
{
    class Lugar
    {
        public string objeto; public float radio; public string[] frases; public bool dicho; public Transform t; public Vector3 centro;
        public Lugar(string o, float r, params string[] f) { objeto = o; radio = r; frases = f; }
    }

    // El hilo: algo muy antiguo habita la marea, los vikingos lo vigilaban, y William lo vio con sus ojos.
    readonly List<Lugar> lugares = new List<Lugar>
    {
        new Lugar("Marcas_Conteo", 4f, "Rayas talladas en el muelle, de cinco en cinco… ¿Cuántos días llevaba contando el tío William?"),
        new Lugar("Farol_Roto", 4f, "Un farol hecho añicos. El cristal está hacia fuera: lo rompieron desde dentro."),
        new Lugar("Bote_Volcado", 7f, "Un bote volcado y una linterna aún encendida. Aquí hubo alguien hace muy poco.", "Lo dejó todo y se fue… O no pudo irse."),
        new Lugar("Vik_Piedra_Sendero", 6f, "Una piedra con runas junto al camino, como un aviso para quien llega a la isla."),
        new Lugar("Vik_Barco_Piedras", 11f, "Piedras colocadas en forma de barco… Es una tumba. Enterraron aquí a su gente, mirando al mar.", "Pero las proas apuntan hacia dentro, hacia la isla. Como si no quisieran que algo saliera."),
        new Lugar("Vik_Mojon", 5f, "Una espada oxidada, clavada en la tierra. ¿De qué se defendían?"),
        new Lugar("Vik_Roca_Grabados", 7f, "Olas… y algo enorme con la boca abierta. Se parece a lo que contaba el tío William.", "Esto es mucho más viejo que el faro."),
        new Lugar("Vik_Cuadernas", 7f, "Las cuadernas de un barco enorme, a medio enterrar. Nadie arrastraría esto hasta aquí.", "La marea tuvo que llegar mucho más lejos algún día."),
        new Lugar("Vik_Proa_Dragon", 8f, "Una proa de dragón tallada. Un barco vikingo de verdad, en mitad de la isla."),
        new Lugar("Naufragio_Costillar", 13f, "El costillar de un barco naufragado. Parecen costillas… como si algo se lo hubiera comido.", "El tío me habló de su flota. De lo que quedó de ella."),
        new Lugar("Restos_Naufragio", 12f, "Más restos de barcos. Aquí han naufragado muchos, y no solo hace diez años."),
        new Lugar("Tendedero_Postes", 8f, "Ropa tendida, empapada por la lluvia. Es de William… ¿cuánto hace que no la recoge?"),
        new Lugar("Vik_Altar", 7f, "Un altar de piedra. Dejaban ofrendas aquí. ¿A quién?", "¿Y qué pasó cuando dejaron de hacerlo?"),
        new Lugar("Vik_Piedra_Caida", 6f, "Una piedra rúnica caída. ¿La derribó la tormenta… o alguien que no quería que se leyera?"),
        new Lugar("Vik_Piedra_Faro", 7f, "Otra piedra con runas, justo frente al faro. Antes de la torre, ya había alguien vigilando este lugar."),
    };

    float proximo, ultimoDicho = -999f;
    JugadorControl jugador;
    const float pausaEntreLugares = 25f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        if (FindFirstObjectByType<JugadorControl>() == null || FindFirstObjectByType<LugaresHistoria>() != null) return;
        new GameObject("Lugares_Historia").AddComponent<LugaresHistoria>();
    }

    void Start()
    {
        jugador = FindFirstObjectByType<JugadorControl>();
        foreach (var l in lugares)
        {
            var go = GameObject.Find(l.objeto);
            l.t = go != null ? go.transform : null;
            if (l.t != null) l.centro = Centro(l.t);
        }
        proximo = Time.time + 20f;                       // el principio de la partida ya tiene sus propios mensajes
    }

    static Vector3 Centro(Transform t)
    {
        Bounds b = default; bool ini = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (!ini) { b = r.bounds; ini = true; } else b.Encapsulate(r.bounds); }
        return ini ? b.center : t.position;
    }

    void Update()
    {
        if (jugador == null || Time.time < proximo || jugador.InterfazModal || jugador.controlBloqueado) return;
        if (PensamientosGeorge.NieblaEnCurso && !PensamientosGeorge.NieblaHecha) return;        // en la niebla ya hay bastante
        proximo = Time.time + 0.5f;
        if (Time.time - ultimoDicho < pausaEntreLugares) return;
        Vector3 p = jugador.transform.position;
        Lugar mejor = null; float dMejor = float.MaxValue;
        foreach (var l in lugares)
        {
            if (l.dicho || l.t == null) continue;
            float d = Distancia(l);
            if (d < l.radio && d < dMejor) { dMejor = d; mejor = l; }
        }
        if (mejor == null) return;
        mejor.dicho = true; ultimoDicho = Time.time;
        var lugar = mejor;
        for (int i = 0; i < lugar.frases.Length; i++)
            PensamientosGeorge.Mensaje(lugar.frases[i], 0.6f + i * 5.5f,
                () => Distancia(lugar) < lugar.radio * 1.4f + 2f,
                () => { lugar.dicho = false; ultimoDicho = -999f; });
    }

    float Distancia(Lugar l)
    {
        Vector3 p = jugador.transform.position;
        Vector3 c = l.centro; c.y = p.y;
        return Vector3.Distance(p, c);
    }
}
