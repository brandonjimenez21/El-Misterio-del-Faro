using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Director de tension (no cambia el guion, solo añade presencia). De vez en cuando, con mas frecuencia cuanto mas avanza la ruta
/// (PensamientosGeorge.Fase), elige un suceso:
///  - Figura de reojo: el viento calla, y la figura del cuidador se ve un instante detras del jugador (no lo ve venir).
///  - Pasos: pasos humedos en la hierba detras del jugador; se paran cuando el jugador se para.
///  - Vela apagada: una de las velas del sendero se apaga a su espalda.
///  - La luz de la mesa se apaga un momento si el jugador esta lejos de ella.
/// Ademas, fallar en un poste hace sonar un susurro y deja ver la figura un instante junto a ese poste (FalloPoste).
/// Se crea sola al empezar. Respeta FiguraDistante.activa (interiores) y no actua con una hoja abierta.
/// </summary>
public class SustosDirector : MonoBehaviour
{
    public static SustosDirector Instancia { get; private set; }

    [Header("Ritmo (segundos entre sucesos)")]
    public Vector2 primerSusto = new Vector2(45f, 70f);
    public Vector2 intervaloInicio = new Vector2(70f, 100f);
    public Vector2 intervaloFinal = new Vector2(40f, 65f);

    JugadorControl control;
    Transform jug;
    FiguraDistante figura;
    float proximo, proximoFallo;
    readonly List<GameObject> velas = new List<GameObject>();
    GameObject luzMesa, hazMesa;
    AudioClip[] pasos;
    bool ocupado;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        if (FindFirstObjectByType<JugadorControl>() == null || FindFirstObjectByType<SustosDirector>() != null) return;
        new GameObject("Sustos_Director").AddComponent<SustosDirector>();
    }

    void Awake() { Instancia = this; }
    void OnDestroy() { if (Instancia == this) Instancia = null; }

    void Start()
    {
        control = FindFirstObjectByType<JugadorControl>();
        jug = control != null ? control.transform : null;
        figura = FindFirstObjectByType<FiguraDistante>();
        var guia = GameObject.Find("Guia_Sendero");
        if (guia != null) foreach (Transform t in guia.GetComponentsInChildren<Transform>()) if (t.name.StartsWith("Vela_Guia_")) velas.Add(t.gameObject);
        var lm = GameObject.Find("Luz_Mesa_Estela"); luzMesa = lm != null ? lm : null;
        hazMesa = GameObject.Find("Haz_Guia_Mesa");
        proximo = Time.time + Random.Range(primerSusto.x, primerSusto.y);
    }

    float Intervalo()
    {
        float f = Mathf.Clamp01(PensamientosGeorge.Fase / 2f);
        return Random.Range(Mathf.Lerp(intervaloInicio.x, intervaloFinal.x, f), Mathf.Lerp(intervaloInicio.y, intervaloFinal.y, f));
    }

    bool Libre { get { return control != null && !control.InterfazModal && !control.controlBloqueado && !ocupado && (figura == null || figura.activa); } }

    void Update()
    {
        if (jug == null || Time.time < proximo || !Libre) return;
        proximo = Time.time + Intervalo() * (PensamientosGeorge.NieblaEnCurso ? 2.5f : 1f);
        var opciones = new List<System.Action>();
        if (figura != null) for (int i = 0; i < 4; i++) opciones.Add(() => StartCoroutine(FiguraDeReojo(22f, 40f)));     // la figura es el suceso mas frecuente
        opciones.Add(() => StartCoroutine(PasosDetras()));
        if (velas.Exists(v => v != null && !apagadas.Contains(v))) opciones.Add(ApagarVela);
        if (luzMesa != null) opciones.Add(() => StartCoroutine(ApagonMesa()));
        opciones[Random.Range(0, opciones.Count)]();
    }

    // ---------- suceso: la figura detras del jugador ----------
    IEnumerator FiguraDeReojo(float dMin, float dMax)
    {
        ocupado = true;
        if (ReaccionViento.Instancia != null) ReaccionViento.Instancia.Calmar(7f);
        yield return StartCoroutine(BajarSonido(2.5f));
        yield return new WaitForSeconds(1.2f);
        // se coloca fuera de la vista, a 22-40 m, en un lado: se ve al girarse
        float dist = Random.Range(dMin, dMax);
        for (int i = 0; i < 10 && figura != null; i++)
        {
            float giro = (Random.value < 0.5f ? 1f : -1f) * Random.Range(95f, 150f);
            Vector3 dir = Quaternion.AngleAxis(giro, Vector3.up) * Vector3.ProjectOnPlane(jug.forward, Vector3.up).normalized;
            if (figura.MostrarEn(jug.position + dir * dist, 22f))
            {
                TensionJugador.Pulso(0.25f);
                if (AudiosTerror.Instancia != null) { SonidoAmbiente.AgacharLluvia(4f); AudiosTerror.Sonar2D(AudiosTerror.Instancia.aparicion, 0.9f); }
                break;
            }
        }
        yield return new WaitForSeconds(2.5f);
        ocupado = false;
    }

    IEnumerator BajarSonido(float segundos)
    {
        float t = 0f;
        while (t < segundos)
        {
            t += Time.deltaTime;
            AudioListener.volume = Mathf.Lerp(1f, 0.25f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.6f)));
            yield return null;
        }
        float a = AudioListener.volume;
        for (float u = 0f; u < 1.5f; u += Time.deltaTime) { AudioListener.volume = Mathf.Lerp(a, 1f, u / 1.5f); yield return null; }
        AudioListener.volume = 1f;
    }

    // ---------- suceso: pasos en la hierba ----------
    void CrearPasos()
    {
        if (pasos != null) return;
        pasos = new AudioClip[2];
        for (int k = 0; k < 2; k++)
        {
            const int hz = 22050; int n = (int)(hz * 0.38f);
            var d = new float[n]; var rnd = new System.Random(31 + k * 17); float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)hz;
                lp = Mathf.Lerp(lp, (float)(rnd.NextDouble() * 2 - 1), 0.07f + 0.03f * k);          // ruido paso bajo = hierba humeda
                float env = Mathf.Exp(-t * 14f) * Mathf.Clamp01(t * 400f);
                float thump = Mathf.Sin(2 * Mathf.PI * (62f + 8f * k) * t) * Mathf.Exp(-t * 22f);
                d[i] = (lp * 2.2f * env + thump * 0.8f) * 0.8f;
            }
            pasos[k] = AudioClip.Create("Paso" + k, n, 1, hz, false);
            pasos[k].SetData(d, 0);
        }
    }

    IEnumerator PasosDetras()
    {
        ocupado = true;
        CrearPasos();
        var go = new GameObject("Pasos_Fantasma");
        var src = go.AddComponent<AudioSource>();
        src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 2f; src.maxDistance = 32f; src.dopplerLevel = 0f;
        Vector3 dir = -Vector3.ProjectOnPlane(jug.forward, Vector3.up).normalized;
        Vector3 ultima = jug.position; float cad = 0f, dist = 10f, quieto = 0f, fin = Time.time + Random.Range(10f, 15f);
        int paso = 0;
        while (Time.time < fin)
        {
            float dt = Time.deltaTime;
            Vector3 mov = jug.position - ultima; mov.y = 0f; ultima = jug.position;
            bool anda = mov.magnitude / Mathf.Max(dt, 1e-4f) > 0.6f;
            if (anda) { dir = Vector3.Slerp(dir, -mov.normalized, 4f * dt); quieto = 0f; } else quieto += dt;
            Vector3 pos = jug.position + dir * dist;
            go.transform.position = pos;
            if (anda)
            {
                cad += dt;
                if (cad > 0.55f) { cad = 0f; src.PlayOneShot(pasos[paso++ % 2], 0.9f); dist = Mathf.MoveTowards(dist, 6.5f, 0.35f); }
            }
            else if (quieto > 0.9f) break;                         // el jugador se para: ellos tambien, de golpe
            if (control.InterfazModal) break;
            yield return null;
        }
        TensionJugador.Pulso(0.2f);
        yield return new WaitForSeconds(0.8f);
        Destroy(go);
        ocupado = false;
    }

    // ---------- suceso: una vela se apaga ----------
    void ApagarVela()
    {
        var cand = velas.FindAll(v => v != null && !apagadas.Contains(v));
        if (cand.Count <= 1) return;                              // siempre queda una encendida
        var cam = Camera.main != null ? Camera.main.transform : jug;
        GameObject elegida = null; float mejor = 0f;
        foreach (var v in cand)
        {
            Vector3 d = v.transform.position - cam.position;
            float ang = Vector3.Angle(cam.forward, d), dist = d.magnitude;
            if (dist < 8f || dist > 70f || ang < 70f) continue;     // a su espalda y no pegada
            if (ang > mejor) { mejor = ang; elegida = v; }
        }
        if (elegida == null) return;
        var src = elegida.GetComponentInChildren<Light>(); if (src != null) src.enabled = false;
        foreach (var r in elegida.GetComponentsInChildren<Renderer>()) if (r.name == "Llama") r.enabled = false;
        var parp = elegida.GetComponentInChildren<LuzParpadeo>(); if (parp != null) parp.enabled = false;
        TensionJugador.Pulso(0.15f);
        apagadas.Add(elegida);
    }
    readonly List<GameObject> apagadas = new List<GameObject>();

    // ---------- suceso: la luz de la mesa se apaga un momento ----------
    IEnumerator ApagonMesa()
    {
        var luz = luzMesa.GetComponent<Light>();
        if (luz == null || Vector3.Distance(jug.position, luzMesa.transform.position) < 28f) yield break;
        ocupado = true;
        luz.enabled = false; if (hazMesa != null) hazMesa.SetActive(false);
        yield return new WaitForSeconds(Random.Range(2.5f, 4f));
        for (int i = 0; i < 5; i++) { luz.enabled = i % 2 == 1; if (hazMesa != null) hazMesa.SetActive(i % 2 == 1); yield return new WaitForSeconds(0.08f); }
        luz.enabled = true; if (hazMesa != null) hazMesa.SetActive(true);
        TensionJugador.Pulso(0.1f);
        ocupado = false;
    }

    /// <summary>Sucesos a demanda (la niebla cerrada): figura a 15-19 m al borde de la visibilidad, o pasos detras.</summary>
    public static void Forzar(bool figuraSi)
    {
        if (Instancia == null || Instancia.ocupado) return;
        if (figuraSi && Instancia.figura != null) Instancia.StartCoroutine(Instancia.FiguraDeReojo(15f, 19f));
        else Instancia.StartCoroutine(Instancia.PasosDetras());
    }

    // ---------- fallar en un poste: susurro y la figura junto a el ----------
    public static void FalloPoste(Vector3 posPoste)
    {
        if (Instancia == null || Time.time < Instancia.proximoFallo) return;
        Instancia.proximoFallo = Time.time + 25f;
        Instancia.StartCoroutine(Instancia.FalloCoro(posPoste));
    }

    IEnumerator FalloCoro(Vector3 posPoste)
    {
        yield return new WaitForSeconds(1.4f);
        var so = FindFirstObjectByType<SonidoAmbiente>();
        if (so != null && so.susurros != null)
        {
            SonidoAmbiente.AgacharLluvia(7f);
            var go = new GameObject("Susurro_Poste"); go.transform.position = posPoste + Vector3.up * 2f;
            for (int i = 0; i < 2; i++)                      // dos capas: el clip es bajo y la lluvia fuerte
            {
                var a = go.AddComponent<AudioSource>();
                a.clip = so.susurros; a.time = Random.Range(0f, Mathf.Max(0f, so.susurros.length - 6f)); a.spatialBlend = 0.8f; a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 4f; a.maxDistance = 60f; a.volume = 1f; a.pitch = i == 0 ? 0.95f : 1.02f; a.Play();
            }
            Destroy(go, 6f);
        }
        TensionJugador.Pulso(0.3f);
        if (figura == null || !figura.activa) yield break;
        // junto al poste, del lado contrario al jugador, solo si el poste esta a la vista
        Vector3 haciaFuera = Vector3.ProjectOnPlane(posPoste - jug.position, Vector3.up).normalized;
        Vector3 d = posPoste - jug.position;
        if (Vector3.Angle(Camera.main != null ? Camera.main.transform.forward : jug.forward, d) < 75f)
            figura.MostrarEn(posPoste + haciaFuera * 4.5f, 1.3f);
    }
}
