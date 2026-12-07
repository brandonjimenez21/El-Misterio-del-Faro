using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fase 2 del Puzle 2 ("deshacer el camino"). Al releer la bitacora tras examinar el candado:
///  - Una niebla densisima cubre la isla (niebla de la escena + volumetrica) y el faro desaparece de golpe.
///  - La roca vuelve a subir y cierra el camino; su hoja ahora esta AL REVES (numeros invertidos). Los postes se desalinean.
///  - Cada poste (y la roca, hasta leer la hoja) lleva una luz que parpadea con un haz vertical, visible desde lejos.
///  - El jugador debe fijar los postes en orden inverso: Fin, Origen, Reflejo. Un poste fijado deja de parpadear y queda en azul.
///  - El farol de mano aclara algo la niebla. Los sustos bajan de frecuencia.
///  - Al resolverlo: la roca se hunde otra vez, el faro reaparece y la niebla se retira. El candado queda usable.
/// Lo lanza PensamientosGeorge (NieblaCerrada.Iniciar()).
/// </summary>
public class NieblaCerrada : MonoBehaviour
{
    public static void Iniciar()
    {
        if (FindFirstObjectByType<NieblaCerrada>() != null) return;
        new GameObject("Niebla_Cerrada").AddComponent<NieblaCerrada>();
    }

    public float densidadEscena = 0.12f;
    public Color colorNiebla = new Color(0.34f, 0.36f, 0.38f);
    public float segundosSubida = 7f, segundosBajada = 9f;
    [Range(0.2f, 1f), Tooltip("Cuanto queda de niebla cerca del jugador con el farol encendido")] public float nieblaConFarol = 0.5f;

    sealed class Baliza
    {
        public Transform ancla; public PosteNavegacion poste; public bool esRoca;
        public Light luz; public GameObject haz; public float fase; public bool cerca;
    }

    JugadorControl control;
    PuzzlePostesNavegacion puzzle;
    Vector3 centroFaro;
    readonly List<Renderer> ocultados = new List<Renderer>();
    readonly List<Baliza> balizas = new List<Baliza>();
    FaroBaliza baliza; FaroBaliza.Estado estadoBaliza;
    float kActual, farolSuave = 1f, d0; Color c0;
    bool activo, bloqueoCamara;

    IEnumerator Start()
    {
        PensamientosGeorge.NieblaEnCurso = true;
        control = FindFirstObjectByType<JugadorControl>();
        puzzle = FindFirstObjectByType<PuzzlePostesNavegacion>();
        var cab = GameObject.Find("Faro_Cabana");
        centroFaro = cab != null ? cab.transform.position : Vector3.zero;
        baliza = FindFirstObjectByType<FaroBaliza>();
        d0 = RenderSettings.fogDensity; c0 = RenderSettings.fogColor;
        var plantillaHaz = GameObject.Find("Haz_Guia_Mesa");

        while (control.InterfazModal) yield return null;                      // espera a que cierre el libro (E o ESC)
        activo = true;

        // 0) al cerrar el libro TIEMBLA YA: la camara queda fija durante el temblor y luego se suelta
        const float duracionTemblor = 4.5f;
        control.controlBloqueado = true; bloqueoCamara = true;
        var retumbo = (AudiosTerror.Instancia != null && AudiosTerror.Instancia.temblor != null) ? AudiosTerror.Instancia.temblor : CrearRetumbo();
        bool presionLista = false;
        TemblorCamara.Temblar(duracionTemblor, 0.07f);
        AudioSource.PlayClipAtPoint(retumbo, Camera.main != null ? Camera.main.transform.position : Vector3.zero, 1f);
        if (puzzle != null) puzzle.IniciarFaseInversa(retumbo);               // la roca vuelve a subir y los postes se desalinean
        var hoja = GameObject.Find("Hoja_Nota_Roca");
        var lectura = hoja != null ? hoja.GetComponent<LecturaInteractuable>() : null;
        if (lectura != null) lectura.ActivarInversa();
        PensamientosGeorge.MarcarFase2();
        PensamientosGeorge.Mensaje("¡La tierra tiembla! ¿Qué está pasando?", 0.2f);
        PensamientosGeorge.Mensaje("El viento se ha parado de golpe… Algo ha cambiado por ahí.", 3.6f);
        if (ReaccionViento.Instancia != null) ReaccionViento.Instancia.Calmar(segundosSubida + 8f);

        // 1) sube la niebla (a la vez que el temblor) y el faro desaparece
        bool oculto = false;
        for (float t = 0f; t < Mathf.Max(segundosSubida, duracionTemblor); t += Time.deltaTime)
        {
            kActual = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / segundosSubida));
            if (bloqueoCamara && t >= duracionTemblor) { control.controlBloqueado = false; bloqueoCamara = false; }
            if (!presionLista && t >= duracionTemblor - 1.5f)                  // cuando el temblor casi acaba: pitido, latido, silencio y aturdimiento
            {
                presionLista = true;
                if (AudiosTerror.Instancia != null && AudiosTerror.Instancia.presion != null)
                {
                    SonidoAmbiente.AgacharLluvia(AudiosTerror.Instancia.presion.length - 1f);
                    AudiosTerror.Sonar2D(AudiosTerror.Instancia.presion, 1f);
                    TemblorCamara.Aturdir(AudiosTerror.Instancia.presion.length - 1f);
                }
            }
            if (!oculto && kActual > 0.7f) { oculto = true; OcultarFaro(); PensamientosGeorge.Mensaje("¿Dónde está el faro? Estaba justo ahí… no puede haberse ido.", 0.8f); }
            yield return null;
        }
        kActual = 1f;
        if (!oculto) OcultarFaro();

        // 2) luces que parpadean sobre los postes y la roca
        if (puzzle != null)
            foreach (var p in puzzle.Postes) if (p != null && p.Cabeza != null) balizas.Add(CrearBaliza(p.Cabeza, p, false, plantillaHaz));
        if (puzzle != null && puzzle.Roca != null) balizas.Add(CrearBaliza(puzzle.Roca, null, true, plantillaHaz));
        PensamientosGeorge.Mensaje("Hay luces parpadeando a lo lejos… sobre los postes. Y otra junto a la roca.", 4f);

        // sirena grave, de ambiente (viene de donde estaba el faro)
        var go = new GameObject("Sirena_Faro"); go.transform.position = centroFaro + Vector3.up * 8f;
        var src = go.AddComponent<AudioSource>();
        src.clip = CrearSirena(); src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 12f; src.maxDistance = 260f; src.dopplerLevel = 0f; src.volume = 0.6f;

        float tIni = Time.time, proxSirena = Time.time + 6f, proxSusto = Time.time + Random.Range(45f, 70f); bool figura = true, pistaDicha = false;
        while (puzzle != null && !puzzle.Resuelto)
        {
            if (Time.time >= proxSirena) { src.Play(); proxSirena = Time.time + 12f; }
            if (Time.time >= proxSusto && !control.InterfazModal) { SustosDirector.Forzar(figura); figura = !figura; proxSusto = Time.time + Random.Range(45f, 70f); }
            if (!pistaDicha && Time.time - tIni > 90f && !PensamientosGeorge.NotaInversaLeida)
            { pistaDicha = true; PensamientosGeorge.Mensaje("Tengo que volver a mirar la hoja de la roca. Algo no cuadraba.", 0f); }
            yield return null;
        }

        // 3) resuelto: la roca se hunde (lo hace el puzle), vuelve el faro y se retira la niebla
        foreach (var b in balizas) QuitarBaliza(b);
        balizas.Clear();
        yield return new WaitForSeconds(5.5f);
        MostrarFaro();
        PensamientosGeorge.Mensaje("El faro… ha vuelto, como si nunca se hubiera ido. Esa niebla no era natural.", 1.0f);
        for (float t = 0f; t < segundosBajada; t += Time.deltaTime)
        {
            kActual = 1f - Mathf.SmoothStep(0f, 1f, t / segundosBajada);
            yield return null;
        }
        kActual = 0f;
        yield return null;
        Destroy(go);
        PensamientosGeorge.NieblaEnCurso = false;
        PensamientosGeorge.NieblaHecha = true;
        activo = false;
        RenderSettings.fogDensity = d0; RenderSettings.fogColor = c0;
        Destroy(gameObject);
    }

    void Update()
    {
        if (!activo) return;
        // el farol de mano aclara la niebla (suavizado)
        float meta = control != null && control.linternaEncendida ? nieblaConFarol : 1f;
        farolSuave = Mathf.MoveTowards(farolSuave, meta, Time.deltaTime * 1.5f);
        RenderSettings.fogDensity = Mathf.Lerp(d0, densidadEscena * farolSuave, kActual);
        RenderSettings.fogColor = Color.Lerp(c0, colorNiebla, kActual);
        NieblaVolumetricaFeature.Intensificar = kActual * Mathf.Lerp(0.5f, 1f, farolSuave);

        foreach (var b in balizas) ActualizarBaliza(b);
    }

    // ---------- balizas parpadeantes ----------
    Baliza CrearBaliza(Transform ancla, PosteNavegacion poste, bool roca, GameObject plantillaHaz)
    {
        var b = new Baliza { ancla = ancla, poste = poste, esRoca = roca, fase = Random.value * 2f };
        var go = new GameObject("Baliza_Fase2");
        b.luz = go.AddComponent<Light>();
        b.luz.type = LightType.Point; b.luz.range = 20f; b.luz.shadows = LightShadows.None; b.luz.color = new Color(1f, 0.78f, 0.45f); b.luz.intensity = 0f;
        if (plantillaHaz != null)
        {
            b.haz = Instantiate(plantillaHaz);
            b.haz.name = "Haz_Baliza";
            b.haz.transform.localScale = new Vector3(0.45f, 0.75f, 0.45f);
        }
        b.luz.transform.SetParent(transform, false);
        if (b.haz != null) b.haz.transform.SetParent(transform, true);
        PosicionBaliza(b);
        return b;
    }

    static Vector3 Cima(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t.position + Vector3.up * 2f;
        Bounds bb = rs[0].bounds;
        foreach (var r in rs) bb.Encapsulate(r.bounds);
        return new Vector3(bb.center.x, bb.max.y, bb.center.z);
    }

    void PosicionBaliza(Baliza b)
    {
        Vector3 c = Cima(b.ancla) + Vector3.up * 0.8f;
        b.luz.transform.position = c;
        if (b.haz != null) b.haz.transform.position = c - Vector3.up * 0.3f;
    }

    void ActualizarBaliza(Baliza b)
    {
        if (b.ancla == null) return;
        PosicionBaliza(b);
        // si el jugador ya esta junto al punto a interactuar, la luz guia se apaga (histeresis para que no titile al borde)
        if (control != null)
        {
            Vector3 d = b.ancla.position - control.transform.position; d.y = 0f;
            Vector3 dc = Cima(b.ancla) - control.transform.position; dc.y = 0f;
            float dist = Mathf.Min(d.magnitude, dc.magnitude);
            if (!b.cerca && dist < 8f) b.cerca = true; else if (b.cerca && dist > 11f) b.cerca = false;
        }
        if (b.cerca && !(b.poste != null && b.poste.Bloqueado)) { b.luz.intensity = 0f; if (b.haz != null) b.haz.SetActive(false); return; }
        if (b.esRoca && PensamientosGeorge.NotaInversaLeida) { b.luz.intensity = 0f; if (b.haz != null) b.haz.SetActive(false); return; }
        if (b.poste != null && b.poste.Bloqueado)
        {
            // fijado: azul fijo y suave, sin haz
            b.luz.color = new Color(0.3f, 0.7f, 0.9f); b.luz.intensity = 7f;
            if (b.haz != null) b.haz.SetActive(false);
            return;
        }
        b.luz.color = new Color(1f, 0.78f, 0.45f);
        float c = (Time.time + b.fase) % 2.2f;
        bool on = c < 0.2f || (c > 0.5f && c < 0.65f);              // doble destello
        b.luz.intensity = on ? 40f : 1.5f;
        if (b.haz != null) b.haz.SetActive(on);
    }

    void QuitarBaliza(Baliza b)
    {
        if (b.luz != null) Destroy(b.luz.gameObject);
        if (b.haz != null) Destroy(b.haz);
    }

    // ---------- faro ----------
    readonly List<Light> luces = new List<Light>();

    void Ocultar(Renderer r) { if (r != null && r.enabled) { r.enabled = false; ocultados.Add(r); } }

    /// <summary>
    /// Oculta SOLO el faro (no el suelo, las pistas ni la mesa): la torre y su cabaña, el interior de maquinas, el candado, las llamas de las lamparas,
    /// los aranazos de la puerta, el polvo de la torre y las luces del interior. Faro_Objetos tambien contiene la isla y la vegetacion: no se toca.
    /// </summary>
    void OcultarFaro()
    {
        var raiz = GameObject.Find("Faro_Objetos");
        if (raiz != null)
        {
            foreach (var n in new[] { "Faro_Cabana", "Puzle3_InteriorFaro" })
            {
                var t = raiz.transform.Find(n);
                if (t != null) foreach (var r in t.GetComponentsInChildren<Renderer>()) Ocultar(r);
            }
        }
        var faro2 = new Vector2(centroFaro.x, centroFaro.z);
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled) continue;
            Vector3 c = r.bounds.center;
            bool cerca = Vector2.Distance(new Vector2(c.x, c.z), faro2) < 30f;
            string n = r.name, p = r.transform.parent != null ? r.transform.parent.name : "";
            if (n.StartsWith("Candado_")) Ocultar(r);
            else if (cerca && n == "Llama" && (p.StartsWith("Lampara_") || p.StartsWith("Luz_"))) Ocultar(r);
            else if (n.StartsWith("Aranazos_Puerta") || n == "Polvo_Torre" || n == "Faro_Haz") Ocultar(r);
        }
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!l.enabled || l.type == LightType.Directional || l.transform.IsChildOf(control.transform)) continue;
            Vector3 c = l.transform.position;
            if (Vector2.Distance(new Vector2(c.x, c.z), faro2) < 25f) { l.enabled = false; luces.Add(l); }
        }
        if (baliza != null) { estadoBaliza = baliza.estado; baliza.Apagar(); }
    }

    void MostrarFaro()
    {
        foreach (var r in ocultados) if (r != null) r.enabled = true;
        ocultados.Clear();
        foreach (var l in luces) if (l != null) l.enabled = true;
        luces.Clear();
        if (baliza != null) baliza.estado = estadoBaliza;
    }

    void OnDestroy()
    {
        if (bloqueoCamara && control != null) control.controlBloqueado = false;
        MostrarFaro();                                   // por si se destruye a mitad: no dejar el mundo roto
        NieblaVolumetricaFeature.Intensificar = 0f;
        foreach (var b in balizas) QuitarBaliza(b);
    }

    // ---------- sonidos generados ----------
    static AudioClip CrearSirena()
    {
        const int hz = 22050; int n = hz * 5;
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)hz;
            float env = Mathf.Clamp01(t / 1.0f) * Mathf.Clamp01((4.6f - t) / 1.6f);
            float f = 58f - 3f * t;
            float v = Mathf.Sin(2 * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * f * 2f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * f * 3.01f * t) * 0.1f;
            d[i] = v * env * 0.9f;
        }
        var c = AudioClip.Create("SirenaFaro", n, 1, hz, false);
        c.SetData(d, 0);
        return c;
    }

    static AudioClip CrearRetumbo()
    {
        const int hz = 22050; int n = hz * 3;
        var d = new float[n]; var rnd = new System.Random(5); float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)hz;
            lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.03f);
            float env = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((2.9f - t) / 1.2f);
            d[i] = (lp * 3f + Mathf.Sin(2 * Mathf.PI * 38f * t) * 0.6f) * env * 0.9f;
        }
        var c = AudioClip.Create("RetumboRoca", n, 1, hz, false);
        c.SetData(d, 0);
        return c;
    }
}
