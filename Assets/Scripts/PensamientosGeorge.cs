using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guia suave del jugador: frases cortas de George en la parte baja de la pantalla en momentos clave (ver la luz de la mesa, llegar a ella,
/// leer mapa/bitacora, llegar a la roca, leer la nota, ver un poste). Mantiene la FASE de la ruta (0 = ir a la mesa, 1 = ir a la roca,
/// 2 = girar los postes) que tambien usa el faro (FaroBaliza) para señalar el siguiente sitio. Se crea sola al empezar.
/// </summary>
public class PensamientosGeorge : MonoBehaviour
{
    public static int Fase { get; private set; }
    public static PensamientosGeorge Instancia { get; private set; }
    /// <summary>la frase que se esta mostrando (null si no hay ninguna); sirve para comprobar el sistema</summary>
    public static string EnPantalla => Instancia != null ? Instancia.actual : null;

    /// <summary>los objetos legibles avisan aqui (por el nombre del objeto): Mapa_Costa, Bitacora_Farero, Hoja_Nota_Roca</summary>
    public static void Leido(string nombre)
    {
        if (Instancia == null) return;
        Instancia.AlLeer(nombre);
    }

    // ---- flujo del Acto II -> III: candado -> volver a la bitacora -> niebla cerrada -> faro de nuevo ----
    static bool recordatorioCandado;
    public static bool CandadoExaminado, NieblaEnCurso, NieblaHecha, NotaInversaLeida;

    /// <summary>El candado llama aqui al interactuar: hasta que pase la niebla solo despierta el recuerdo de la bitacora.</summary>
    public static bool PermitirCandado()
    {
        if (NieblaHecha) return true;
        if (NieblaEnCurso) return false;
        if (!CandadoExaminado)
        {
            CandadoExaminado = true;
            Mensaje("Cuatro ruedas numeradas… Creo que leí algo sobre esto en el libro, junto a la estela.", 0.2f);
        }
        else if (!recordatorioCandado) { recordatorioCandado = true; Mensaje("Tengo que volver al libro. Allí había algo sobre la marea.", 0.2f); }
        return false;
    }

    /// <summary>Se dispara al hundirse la roca (el puzle 2 resuelto): la camara gira para mostrar el camino abierto.</summary>
    public static void CaminoAbierto()
    {
        if (Fase < 3) Fase = 3;
        Mensaje("La roca se hunde… El camino hacia el faro está abierto.", 2.0f);
    }

    /// <summary>
    /// Dice una frase. Si habla de un LUGAR, pasar sigueAqui: si el jugador ya se fue cuando le toca salir (o se va mientras
    /// esta en pantalla) se retira, y se avisa con siSePierde para poder repetirla cuando vuelva.
    /// </summary>
    public static void Mensaje(string texto, float espera = 0f, System.Func<bool> sigueAqui = null, System.Action siSePierde = null)
    {
        if (Instancia != null) Instancia.Decir(texto, espera, sigueAqui, siSePierde);
    }

    static int girosFallidos;
    /// <summary>un poste se giro sin acertar en su turno: al tercer intento sin haber leido la nota, George sugiere buscar informacion</summary>
    public static void GiroFallido()
    {
        girosFallidos++;
        if (Instancia != null && girosFallidos == 3 && !Instancia.leidoNota)
            Instancia.Decir("No sé qué estoy haciendo… Debería buscar información sobre cómo funciona esto.", 1.5f);
    }

    static int ordenFallos;
    /// <summary>Se alineo un poste fuera de orden (o se giro uno ya fijado): todo se apaga y hay que repetir. George lo comenta y manda a revisar la hoja.</summary>
    public static void OrdenEquivocado()
    {
        if (Instancia == null) return;
        ordenFallos++;
        string[] frases =
        {
            "Todo se ha apagado… Me he equivocado en algo. Debería revisar la hoja y volver a empezar.",
            "Otra vez mal. El orden importa: la hoja de la roca lo dice.",
            "Tengo que fijarme mejor en la hoja. Hay que empezar de nuevo."
        };
        Instancia.Decir(frases[Mathf.Min(ordenFallos, frases.Length) - 1 + (ordenFallos > frases.Length ? (ordenFallos % frases.Length) : 0) % frases.Length], 0.8f);
    }

    sealed class Pensamiento
    {
        public string id, texto;
        public System.Func<bool> condicion;
        public System.Func<bool> sigueAqui;     // null = no depende de donde este el jugador
        public float espera;        // segundos entre cumplirse la condicion y decirlo
        public float desde = -1f;
        public bool dicho;
    }

    readonly List<Pensamiento> lista = new List<Pensamiento>();
    /// <summary>Pone la frase en pantalla en este momento, quitando la que hubiera. Tambien se ve durante una escena.</summary>
    public static void Ya(string texto)
    {
        var yo = Instancia;
        if (yo == null) return;
        yo.cola.RemoveAll(a => a.texto == texto);
        yo.pendientes.RemoveAll(a => a.texto == texto);
        yo.aviso = new Aviso { texto = texto, inmediato = true };
        yo.actual = texto;
        yo.inicio = Time.time;
        yo.fin = Time.time + Duracion;
        yo.fueraDesde = -1f;
    }

    sealed class Aviso
    {
        public bool inmediato;
        public string texto;
        public float cuando;
        public System.Func<bool> sigueAqui;
        public System.Action siSePierde;
    }
    readonly List<Aviso> cola = new List<Aviso>();
    Aviso aviso;                                // el que esta en pantalla
    float fin, fueraDesde = -1f;
    const float LecturaMinima = 3f;             // si se retira antes de esto, no cuenta como leido
    Transform jugador, mesa, roca;
    readonly List<Transform> postes = new List<Transform>();
    JugadorControl control;
    string actual; float inicio; const float Duracion = 5.5f, Fundido = 0.8f;
    float proximoPermitido;
    GUIStyle estilo;
    bool leidoMesa, leidoNota;
    float horaInicio;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        Fase = 0; girosFallidos = 0; recordatorioCandado = false; CandadoExaminado = NieblaEnCurso = NieblaHecha = NotaInversaLeida = false;
        if (FindFirstObjectByType<JugadorControl>() == null || FindFirstObjectByType<PensamientosGeorge>() != null) return;
        new GameObject("Pensamientos_George").AddComponent<PensamientosGeorge>();
    }

    void Awake() { Instancia = this; }
    void OnDestroy() { if (Instancia == this) Instancia = null; }

    void Start()
    {
        control = FindFirstObjectByType<JugadorControl>();
        jugador = control != null ? control.transform : null;
        mesa = Buscar("Mesa_Navegacion");
        roca = Buscar("Roca_Bloqueo_Sendero");
        foreach (var n in new[] { "Poste_1_Reflejo_Cabeza", "Poste_2_Origen_Cabeza", "Poste_3_Fin_Cabeza" })
        { var t = Buscar(n); if (t != null) postes.Add(t); }
        horaInicio = Time.time;
        calamar = Buscar("Calamar_Rocas"); tiburon = Buscar("Tiburon");
        calamarComp = calamar != null ? calamar.GetComponent<CalamarRocas>() : null;
        Añadir("calamar", "¿Eso se movió? Algo enorme entre las rocas, hacia el abismo… No quiero acercarme.", 0.8f, () => (calamarComp == null || calamarComp.fase == CalamarRocas.Fase.Oculto) && Visible(calamar, 110f));
        Añadir("calamarSurge2", "¡Otra vez! ¡Esa cosa sigue ahí fuera!", 0.2f, () => NieblaEnCurso && calamarComp != null && calamarComp.fase != CalamarRocas.Fase.Oculto && calamarComp.fase != CalamarRocas.Fase.Hundiendo && Cerca(postes.Count > 1 ? postes[1] : null, 30f) && Time.time > horaFase2 + 5f);
        Añadir("rocaFase2", "La roca ha vuelto a cerrar el camino… y la hoja sigue clavada. Pero algo no cuadra.", 0.5f, () => NieblaEnCurso && Cerca(roca, 10f), () => NieblaEnCurso && Cerca(roca, 15f));
        Añadir("calamarSurge", "¡Algo sale del agua! ¡Es enorme… y viene hacia mí!", 0.2f, () => calamarComp != null && calamarComp.fase != CalamarRocas.Fase.Oculto && calamarComp.fase != CalamarRocas.Fase.Hundiendo);

        Añadir("luz", "Una luz cálida junto a la estela, al oeste del camino… ¿quién la dejó encendida?", 6f,
            () => Time.time - horaInicio > 8f && Fase == 0 && Cerca(mesa, 120f) && !Cerca(mesa, 22f),
            () => Fase == 0 && Cerca(mesa, 130f) && !Cerca(mesa, 12f));
        Añadir("mesa", "Una mesa, un mapa, un libro. Alguien estudió esta isla antes que yo.", 0.5f,
            () => Fase == 0 && Cerca(mesa, 9f), () => Fase == 0 && Cerca(mesa, 14f));
        Añadir("roca", "La roca cierra el sendero. Hay algo clavado en ella…", 0.5f,
            () => Fase >= 1 && Cerca(roca, 9f), () => Cerca(roca, 14f));
        Añadir("poste", "Este símbolo late como una brasa. Parece pedir que lo gire.", 0.5f,
            () => AlgunPosteCerca(11f), () => AlgunPosteCerca(16f));
    }

    static Transform Buscar(string nombre)
    {
        var go = GameObject.Find(nombre);
        return go != null ? go.transform : null;
    }

    void Añadir(string id, string texto, float espera, System.Func<bool> cond, System.Func<bool> sigueAqui = null)
    {
        lista.Add(new Pensamiento { id = id, texto = texto, espera = espera, condicion = cond, sigueAqui = sigueAqui });
    }

    Transform calamar, tiburon;
    bool tiburonVisto, vistaEnCurso;
    float tiburonMirando;

    /// <summary>true si la criatura esta cerca del centro de la pantalla (se la mira "fijamente")</summary>
    bool EnCentro(Transform t, float max, float margen)
    {
        var cam = Camera.main;
        if (t == null || cam == null) return false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible) continue;
            Vector3 c = r.bounds.center;
            if (Vector3.Distance(cam.transform.position, c) > max) continue;
            Vector3 v = cam.WorldToViewportPoint(c);
            if (v.z > 0f && Mathf.Abs(v.x - 0.5f) < margen && Mathf.Abs(v.y - 0.5f) < margen && LineaLibre(cam.transform.position, c, t)) return true;
        }
        return false;
    }

    /// <summary>true si no hay terreno ni paredes entre la camara y el punto (el mar y el propio bicho no cuentan)</summary>
    static bool LineaLibre(Vector3 desde, Vector3 hasta, Transform criatura)
    {
        Vector3 d = hasta - desde; float dist = d.magnitude;
        foreach (var h in Physics.RaycastAll(desde, d / dist, dist, ~0, QueryTriggerInteraction.Ignore))
        {
            var c = h.collider;
            if (c.transform.IsChildOf(criatura)) continue;
            var raiz = c.transform.root;
            if (raiz.name == "Jugador" || raiz.name == "Oceano" || c.name.StartsWith("Oceano")) continue;
            return false;
        }
        return true;
    }

    /// <summary>Primera vez que George mira fijamente al tiburon: la camara se acerca (giro + zoom) y SIGUE su movimiento mientras nada; luego vuelve.</summary>
    IEnumerator VerTiburon()
    {
        vistaEnCurso = true;
        var cam = Camera.main; var ct = cam.transform;
        control.controlBloqueado = true;
        if (control.brazos != null) control.brazos.gameObject.SetActive(false);
        var rel = FindFirstObjectByType<Relampagos>(); if (rel != null) rel.Probar();     // un relampago lo ilumina
        Decir("Una sombra enorme bajo el agua… Mejor mantenerme lejos de la orilla.", 0.5f);
        if (AudiosTerror.Instancia != null) AudiosTerror.Sonar2D(AudiosTerror.Instancia.criatura, 0.6f);
        Quaternion r0 = ct.rotation;
        const float zoom = 0.32f;
        // fase 1: gira y hace zoom hacia donde esta AHORA el tiburon (se recalcula cada fotograma: se mueve)
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            Quaternion r1 = Quaternion.LookRotation(CentroCriatura() - ct.position, Vector3.up);
            ct.rotation = Quaternion.Slerp(r0, r1, e); TensionJugador.FactorFov = Mathf.Lerp(1f, zoom, e);
            yield return null;
        }
        // fase 2: lo sigue con un pequeño retardo, como un ojo que lo persigue
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            Quaternion r1 = Quaternion.LookRotation(CentroCriatura() - ct.position, Vector3.up);
            ct.rotation = Quaternion.Slerp(ct.rotation, r1, 1f - Mathf.Exp(-5f * Time.deltaTime));
            TensionJugador.FactorFov = zoom;
            yield return null;
        }
        // fase 3: vuelve a la mirada original
        Quaternion rf = ct.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t);
            ct.rotation = Quaternion.Slerp(rf, r0, e); TensionJugador.FactorFov = Mathf.Lerp(zoom, 1f, e);
            yield return null;
        }
        ct.rotation = r0; TensionJugador.FactorFov = 1f;
        if (control.brazos != null) control.brazos.gameObject.SetActive(true);
        control.controlBloqueado = false;
        vistaEnCurso = false;
    }

    Vector3 CentroCriatura()
    {
        Bounds b = default; bool ini = false;
        foreach (var r in tiburon.GetComponentsInChildren<Renderer>()) { if (!ini) { b = r.bounds; ini = true; } else b.Encapsulate(r.bounds); }
        return ini ? b.center : tiburon.position;
    }
    float horaFase2 = float.MaxValue;
    public static void MarcarFase2() { if (Instancia != null) Instancia.horaFase2 = Time.time; }
    CalamarRocas calamarComp;

    /// <summary>true si alguna parte visible de la criatura esta en pantalla, a menos de 'max' metros y sin pared de por medio</summary>
    bool Visible(Transform t, float max)
    {
        var cam = Camera.main;
        if (t == null || cam == null) return false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || !r.isVisible) continue;
            Vector3 c = r.bounds.center;
            float d = Vector3.Distance(cam.transform.position, c);
            if (d > max) continue;
            Vector3 v = cam.WorldToViewportPoint(c);
            if (v.z <= 0f || v.x < 0.1f || v.x > 0.9f || v.y < 0.1f || v.y > 0.9f) continue;
            if (Physics.Linecast(cam.transform.position, c, out var h, ~0, QueryTriggerInteraction.Ignore) && !h.collider.transform.IsChildOf(t) && Vector3.Distance(h.point, c) > r.bounds.extents.magnitude + 1f) continue;
            return true;
        }
        return false;
    }

    bool Cerca(Transform t, float radio)
    {
        if (t == null || jugador == null) return false;
        Vector3 d = t.position - jugador.position; d.y = 0f;
        return d.sqrMagnitude < radio * radio;
    }

    bool AlgunPosteCerca(float r)
    {
        foreach (var p in postes) if (Cerca(p, r)) return true;
        return false;
    }

    void AlLeer(string nombre)
    {
        Debug.Log($"[Guion] Leido {nombre}: candadoExaminado={CandadoExaminado} niebla={NieblaEnCurso}/{NieblaHecha}");
        if (nombre == "Bitacora_Farero" && CandadoExaminado && !NieblaHecha && !NieblaEnCurso) { NieblaCerrada.Iniciar(); return; }
        if (nombre == "Nota_Instrucciones_Vapor")
        {
            Decir("Aceite, fuego y presión. William dejó escrito cómo despertar la máquina.", 0.5f);
            return;
        }
        if ((nombre == "Mapa_Costa" || nombre == "Bitacora_Farero") && !leidoMesa)
        {
            leidoMesa = true;
            if (Fase < 1) Fase = 1;
            Decir("Tres mojones con símbolos… y una roca que corta el camino al faro. Tengo que volver al sendero.", 3.5f);
        }
        else if (nombre == "Hoja_Nota_Roca" && NieblaEnCurso && !NotaInversaLeida)
        {
            NotaInversaLeida = true;
            Decir("Está al revés… como si el camino tuviera que deshacerse.", 3.5f);
        }
        else if (nombre == "Hoja_Nota_Roca" && !leidoNota)
        {
            leidoNota = true;
            Fase = 2;
            Decir("Reflejo, origen, fin. En ese orden. Si me equivoco, empiezo de nuevo.", 3.5f);
        }
    }

    readonly List<Aviso> pendientes = new List<Aviso>();
    void Decir(string texto, float espera, System.Func<bool> sigueAqui = null, System.Action siSePierde = null)
    {
        if (texto == actual || cola.Exists(a => a.texto == texto) || pendientes.Exists(a => a.texto == texto)) return;      // sin repetir el mismo mensaje
        pendientes.Add(new Aviso { texto = texto, cuando = Time.time + espera, sigueAqui = sigueAqui, siSePierde = siSePierde });
    }

    static bool Vigente(Aviso a) => a.sigueAqui == null || a.sigueAqui();

    static void Perder(Aviso a) { if (a.siSePierde != null) a.siSePierde(); }

    /// <summary>Pone y quita las frases de pantalla. Las que hablan de un lugar solo salen (y solo se quedan) mientras el jugador siga alli.</summary>
    void Mostrar()
    {
        for (int i = cola.Count - 1; i >= 0; i--)
            if (!Vigente(cola[i])) { var viejo = cola[i]; cola.RemoveAt(i); Perder(viejo); }

        if (aviso != null && !control.InterfazModal)
        {
            // margen de un segundo: rozar el borde de la zona no la corta
            if (Vigente(aviso)) fueraDesde = -1f;
            else if (fueraDesde < 0f) fueraDesde = Time.time;
            bool seFue = fueraDesde >= 0f && Time.time - fueraDesde > 1f;
            // la respuesta a algo que el jugador acaba de hacer pasa por delante de una frase de lugar
            bool hayRespuesta = aviso.sigueAqui != null && Time.time - inicio > 1.5f && cola.Exists(a => a.sigueAqui == null);
            if ((seFue || hayRespuesta) && fin > Time.time + Fundido)
            {
                fin = Time.time + Fundido;
                if (Time.time - inicio < LecturaMinima) Perder(aviso);
            }
        }

        if (aviso != null && Time.time >= fin) { aviso = null; actual = null; proximoPermitido = Time.time + 1f; }

        if (aviso == null && cola.Count > 0 && Time.time >= proximoPermitido && !control.InterfazModal)
        {
            int i = Mathf.Max(0, cola.FindIndex(a => a.sigueAqui == null));
            aviso = cola[i]; cola.RemoveAt(i);
            actual = aviso.texto; inicio = Time.time; fin = inicio + Duracion; fueraDesde = -1f;
        }
    }

    void Update()
    {
        if (control == null) return;
        if (!tiburonVisto && !vistaEnCurso && tiburon != null && !control.InterfazModal && !control.controlBloqueado)
        {
            tiburonMirando = EnCentro(tiburon, 60f, 0.2f) ? tiburonMirando + Time.deltaTime : 0f;
            if (tiburonMirando > 0.7f) { tiburonVisto = true; StartCoroutine(VerTiburon()); }
        }
        bool modal = control.InterfazModal;
        if (!modal)
            for (int i = 0; i < pendientes.Count; i++)
                if (Time.time >= pendientes[i].cuando) { cola.Add(pendientes[i]); pendientes.RemoveAt(i--); }
        if (!modal)
            foreach (var p in lista)
            {
                if (p.dicho) continue;
                if (!p.condicion()) { p.desde = -1f; continue; }
                if (p.desde < 0f) p.desde = Time.time;
                if (Time.time - p.desde >= p.espera)
                {
                    p.dicho = true;
                    var q = p;
                    cola.Add(new Aviso { texto = p.texto, sigueAqui = p.sigueAqui, siSePierde = () => { q.dicho = false; q.desde = -1f; } });
                }
            }
        Mostrar();
    }

    void OnGUI()
    {
        if (actual == null || control == null) return;
        // con una hoja o el candado abiertos no se escribe encima; en una escena solo lo que esa escena dice
        if (control.InterfazModal && !(control.EnEscena && aviso != null && aviso.inmediato)) return;
        if (estilo == null)
        {
            estilo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontStyle = FontStyle.Italic };
        }
        estilo.fontSize = Mathf.Clamp(Screen.height / 38, 18, 30);
        float t = Time.time - inicio;
        float a = Mathf.Clamp01(Mathf.Min(t / Fundido, (fin - Time.time) / Fundido));
        var rect = new Rect(Screen.width * 0.15f, Screen.height * 0.80f, Screen.width * 0.7f, Screen.height * 0.12f);
        var antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.95f * a);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), actual, estilo);
        GUI.color = new Color(0.93f, 0.9f, 0.8f, a);
        GUI.Label(rect, actual, estilo);
        GUI.color = antes;
    }
}
