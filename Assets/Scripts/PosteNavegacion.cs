using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PosteNavegacion : MonoBehaviour, IInteractuable
{
    const int CantidadOrientaciones = 4;
    const float GradosPorOrientacion = 90f;
    static readonly int IdColorEmision = Shader.PropertyToID("_EmissionColor");
    static readonly Color ColorResplandor = new Color(0.28f, 0.68f, 0.82f);
    static readonly Color ColorFallo = new Color(0.85f, 0.14f, 0.08f);

    [SerializeField] float duracionGiro = 0.3f;
    [Header("Plano de camara al girar")]
    [SerializeField] bool planoCinematico = true;
    [SerializeField] float duracionGiroCinematico = 1.2f;
    [Header("Acierto")]
    [SerializeField] float duracionAcierto = 2.2f;
    [SerializeField] float intensidadAcierto = 3.2f;
    [SerializeField] float duracionResplandor = 0.65f;
    [SerializeField] float intensidadResplandor = 1.2f;
    [Tooltip("Brillo suave que se queda encendido en un poste fijado en su turno correcto")] [SerializeField] float intensidadFija = 0.8f;

    Transform piezaGiratoria;
    Quaternion rotacionInicial;
    Vector3 frenteInicial;
    PuzzlePostesNavegacion puzzle;
    Coroutine giro;
    Coroutine destello;
    readonly List<MaterialRendererState> materialesResplandor = new List<MaterialRendererState>();
    int orientacionCorrecta;
    bool orientacionValida;
    bool bloqueado;                              // fijado en su turno de la secuencia
    Color colorActual = ColorResplandor;
    AudioSource zumbido;
    static AudioClip clipZumbido;
    static readonly Color ColorBrasa = new Color(0.95f, 0.22f, 0.08f);
    enum Resultado { Nada, Acierto, Fallo }

    sealed class MaterialRendererState
    {
        public Renderer renderer;
        public Material[] originales;
        public Material[] instancias;
        public Color[] emisionesOriginales;
    }

    public int OrientacionActual { get; private set; }
    public bool EstaAlineado => orientacionValida && OrientacionActual == orientacionCorrecta;
    public bool Bloqueado => bloqueado;

    /// <summary>el controlador lo fija cuando se acierta en su turno</summary>
    public void Fijar() { bloqueado = true; }
    public Transform Cabeza => piezaGiratoria;

    /// <summary>Fase inversa: el poste se desalinea (un giro de mas) y se apaga.</summary>
    public void ReiniciarInverso()
    {
        if (piezaGiratoria == null) return;
        Apagar();
        OrientacionActual = (orientacionCorrecta + 1) % CantidadOrientaciones;
        piezaGiratoria.rotation = Quaternion.AngleAxis(OrientacionActual * GradosPorOrientacion, Vector3.up) * rotacionInicial;
    }

    /// <summary>se apaga (la secuencia se reinicia)</summary>
    public void Apagar()
    {
        bloqueado = false;
        CancelarDestello();
    }

    /// <summary>
    /// Tras un giro: mover una piedra ya fijada rompe la cadena; si la piedra queda bien orientada se avisa al controlador, que dice si
    /// le tocaba (secuencia Reflejo, Origen, Fin) o no.
    /// </summary>
    Resultado ResolverGiro()
    {
        bool eraFijada = bloqueado;
        if (eraFijada) puzzle.Reiniciar(this);
        Resultado res;
        if (!EstaAlineado) res = eraFijada ? Resultado.Fallo : Resultado.Nada;
        else res = puzzle.TorreAlineada(this) ? Resultado.Acierto : Resultado.Fallo;
        if (res != Resultado.Acierto) PensamientosGeorge.GiroFallido();
        if (res == Resultado.Fallo) PensamientosGeorge.OrdenEquivocado();
        if (res == Resultado.Fallo && piezaGiratoria != null) SustosDirector.FalloPoste(piezaGiratoria.position);
        return res;
    }

    /// <summary>Pista para el jugador: el simbolo respira como una brasa roja y se oye un zumbido grave al acercarse (se apaga al resolver el puzle).</summary>
    void Update()
    {
        if (puzzle == null || piezaGiratoria == null) return;
        bool inactivo = giro == null && destello == null && !bloqueado && !puzzle.Resuelto;
        if (inactivo)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f + piezaGiratoria.position.x);
            AplicarResplandor(0.22f + 0.30f * k, ColorBrasa);
        }
        if (zumbido == null) CrearZumbido();
        if (zumbido != null)
        {
            float objetivoVol = (puzzle.Resuelto || bloqueado) ? 0f : 0.35f;
            zumbido.volume = Mathf.MoveTowards(zumbido.volume, objetivoVol, Time.deltaTime * 0.5f);
        }
    }

    void CrearZumbido()
    {
        if (clipZumbido == null)
        {
            const int hz = 22050; int n = hz * 3;
            var d = new float[n];
            var rnd = new System.Random(7);
            float ruido = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)hz;
                ruido = Mathf.Lerp(ruido, (float)(rnd.NextDouble() * 2 - 1), 0.04f);
                // frecuencias enteras por 3 s: el bucle no da clic
                float v = Mathf.Sin(2 * Mathf.PI * 66f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 99f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 198.3333f * t) * 0.08f + ruido * 0.25f;
                d[i] = v * (0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * t / 3f * 2f));
            }
            clipZumbido = AudioClip.Create("ZumbidoPoste", n, 1, hz, false);
            clipZumbido.SetData(d, 0);
        }
        var go = new GameObject("Zumbido_Poste");
        go.transform.SetParent(piezaGiratoria, false);
        zumbido = go.AddComponent<AudioSource>();
        zumbido.clip = clipZumbido; zumbido.loop = true; zumbido.volume = 0f;
        zumbido.spatialBlend = 1f; zumbido.rolloffMode = AudioRolloffMode.Linear;
        zumbido.minDistance = 3f; zumbido.maxDistance = 26f; zumbido.dopplerLevel = 0f;
        zumbido.Play();
    }

    public void Configurar(PuzzlePostesNavegacion controlador, Transform modelo, Vector3 direccionObjetivo)
    {
        orientacionValida = false;
        if (modelo == null)
        {
            Debug.LogError($"No se encontro el modelo giratorio de {name}.", this);
            return;
        }

        puzzle = controlador;
        RestaurarMaterialesResplandor();
        piezaGiratoria = modelo;
        PrepararMaterialesResplandor();
        rotacionInicial = piezaGiratoria.rotation;
        frenteInicial = ObtenerFrenteHorizontal(piezaGiratoria);

        Vector3 objetivo = Vector3.ProjectOnPlane(direccionObjetivo, Vector3.up).normalized;
        if (objetivo.sqrMagnitude < 0.001f)
        {
            Debug.LogError($"La direccion objetivo de {name} no tiene componente horizontal: {direccionObjetivo}.", this);
            return;
        }

        orientacionCorrecta = 0;
        float mejorAlineacion = float.NegativeInfinity;
        for (int i = 0; i < CantidadOrientaciones; i++)
        {
            Vector3 frente = Quaternion.AngleAxis(i * GradosPorOrientacion, Vector3.up) * frenteInicial;
            float alineacion = Vector3.Dot(frente, objetivo);
            if (alineacion > mejorAlineacion)
            {
                mejorAlineacion = alineacion;
                orientacionCorrecta = i;
            }
        }

        OrientacionActual = 0;
        piezaGiratoria.rotation = rotacionInicial;
        orientacionValida = true;
        Debug.Log($"[Puzle 2] {name}: inicia en orientacion 0; requiere {orientacionCorrecta} giro(s) de 90 grados.", this);
    }

    static Vector3 ObtenerFrenteHorizontal(Transform modelo)
    {
        Vector3[] ejes = { modelo.forward, modelo.right, modelo.up };
        if (modelo.parent != null)
        {
            ejes = new[]
            {
                modelo.forward, modelo.right, modelo.up,
                modelo.parent.forward, modelo.parent.right, modelo.parent.up
            };
        }

        foreach (Vector3 eje in ejes)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(eje, Vector3.up);
            if (horizontal.sqrMagnitude < 0.001f) continue;

            if (Vector3.ProjectOnPlane(modelo.forward, Vector3.up).sqrMagnitude < 0.001f)
                Debug.LogWarning($"El eje frontal de {modelo.name} es vertical; se usara otro eje horizontal para calcular la orientacion.", modelo);
            return horizontal.normalized;
        }

        return Vector3.forward;
    }

    public void Interactuar(JugadorControl jugador)
    {
        if (puzzle == null || giro != null || puzzle.Resuelto) return;
        if (planoCinematico && jugador != null && !jugador.controlBloqueado)
        {
            giro = StartCoroutine(GirarConPlano(jugador));
            return;
        }

        OrientacionActual = (OrientacionActual + 1) % CantidadOrientaciones;
        giro = StartCoroutine(Girar());
        Resultado resultado = ResolverGiro();
        if (resultado == Resultado.Acierto)
        {
            if (destello != null) StopCoroutine(destello);
            destello = StartCoroutine(DestellarAlineacion());
        }
        else if (resultado == Resultado.Fallo)
        {
            if (destello != null) StopCoroutine(destello);
            destello = StartCoroutine(DestelloFallo());
            SonarFallo(piezaGiratoria.position);
        }
        else
        {
            CancelarDestello();
        }
        puzzle.ComprobarSolucion();
    }

    /// <summary>Plano estilo Resident Evil: la camara se va sola a un angulo que muestra la torre, la torre gira despacio y la camara vuelve al jugador</summary>
    IEnumerator GirarConPlano(JugadorControl jugador)
    {
        var camara = CamaraCinematica.De(jugador);
        Bounds b = new Bounds(piezaGiratoria.position, Vector3.zero);
        foreach (Renderer r in piezaGiratoria.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        Vector3 centro = b.center;
        float radio = Mathf.Max(b.extents.x, b.extents.z, b.extents.y * 0.6f);

        yield return camara.Entrar(jugador, centro, radio, transform);
        yield return new WaitForSeconds(0.25f);

        OrientacionActual = (OrientacionActual + 1) % CantidadOrientaciones;
        Resultado resultado = ResolverGiro();
        bool alineado = resultado == Resultado.Acierto;
        StartCoroutine(camara.Acercar(centro, 0.3f, duracionGiroCinematico));
        float duracionOriginal = duracionGiro;
        duracionGiro = duracionGiroCinematico;
        yield return Girar();                       // Girar() deja 'giro' a null al acabar; el jugador sigue bloqueado hasta Salir()
        duracionGiro = duracionOriginal;
        if (alineado)
        {
            // acierto: el simbolo se enciende y una luz azul lo baña, suena un tono grave de piedra, tiembla la camara y se empuja hacia el poste
            if (destello != null) StopCoroutine(destello);
            destello = StartCoroutine(DestellarAlineacion(duracionAcierto, intensidadAcierto));
            StartCoroutine(PulsoLuz(centro, duracionAcierto, ColorResplandor, 9f));
            SonarAcierto(centro);
            yield return camara.Sacudir(0.45f, 0.025f);
            yield return camara.Acercar(centro, 0.35f, 0.9f);
            yield return new WaitForSeconds(0.6f);
        }
        else if (resultado == Resultado.Fallo)
        {
            // bien girada pero fuera de turno (o se movio una piedra ya fijada): destello rojo, golpe sordo y todas las piedras se apagan
            if (destello != null) StopCoroutine(destello);
            destello = StartCoroutine(DestelloFallo());
            StartCoroutine(PulsoLuz(centro, 0.9f, ColorFallo, 5f));
            SonarFallo(centro);
            yield return camara.Sacudir(0.4f, 0.012f);
            yield return new WaitForSeconds(0.6f);
        }
        else
        {
            CancelarDestello();
            yield return new WaitForSeconds(0.5f);
        }
        puzzle.ComprobarSolucion();
        if (puzzle.Resuelto && puzzle.Roca != null)
        {
            // el puzle se completa: la camara descubre la roca que se hunde para que se vea el resultado
            yield return camara.Mirar(puzzle.Roca.position, 1.4f);
            yield return new WaitForSeconds(3.2f);
        }
        yield return camara.Salir();
        giro = null;
    }

    IEnumerator Girar()
    {
        Quaternion inicio = piezaGiratoria.rotation;
        Quaternion destino = Quaternion.AngleAxis(OrientacionActual * GradosPorOrientacion, Vector3.up) * rotacionInicial;
        float transcurrido = 0f;
        float duracion = Mathf.Max(0.01f, duracionGiro);

        while (transcurrido < duracion)
        {
            transcurrido += Time.deltaTime;
            float progreso = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transcurrido / duracion));
            piezaGiratoria.rotation = Quaternion.Slerp(inicio, destino, progreso);
            yield return null;
        }

        piezaGiratoria.rotation = destino;
        giro = null;
    }

    IEnumerator DestellarAlineacion() { return DestellarAlineacion(duracionResplandor, intensidadResplandor); }

    IEnumerator DestellarAlineacion(float duracionTotal, float intensidadMax)
    {
        float transcurrido = 0f;
        float duracion = Mathf.Max(0.01f, duracionTotal);
        while (transcurrido < duracion)
        {
            float progreso = Mathf.Clamp01(transcurrido / duracion);
            // sube rapido, se sostiene y baja despacio; con un latido para que "respire"
            float curva = Mathf.Sin(Mathf.Clamp01(progreso) * Mathf.PI);
            curva = Mathf.Pow(curva, 0.6f) * (0.85f + 0.15f * Mathf.Sin(progreso * 18f));
            AplicarResplandor(curva * intensidadMax);
            transcurrido += Time.deltaTime;
            yield return null;
        }

        AplicarResplandor(bloqueado ? intensidadFija : 0f);     // fijado en su turno: se queda con un brillo suave
        destello = null;
    }

    IEnumerator DestelloFallo()
    {
        colorActual = ColorFallo;
        yield return DestellarAlineacion(0.9f, 1.8f);
        colorActual = ColorResplandor;
        AplicarResplandor(0f);
    }

    /// <summary>luz azul que sube y baja alrededor de la cabeza del poste (la misma que el resplandor del simbolo)</summary>
    IEnumerator PulsoLuz(Vector3 centro, float duracion, Color color, float maxIntensidad)
    {
        var go = new GameObject("Luz_Acierto_" + name);
        go.transform.position = centro + Vector3.up * 0.4f;
        var luz = go.AddComponent<Light>();
        luz.type = LightType.Point; luz.color = color; luz.range = 9f; luz.shadows = LightShadows.None; luz.intensity = 0f;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float p = t / duracion;
            luz.intensity = Mathf.Pow(Mathf.Sin(p * Mathf.PI), 0.7f) * maxIntensidad * (0.9f + 0.1f * Mathf.Sin(t * 20f));
            yield return null;
        }
        Destroy(go);
    }

    /// <summary>tono grave con resonancia, generado en codigo (no hay un sonido propio del acierto)</summary>
    static AudioClip tonoAcierto;
    void SonarAcierto(Vector3 pos)
    {
        if (tonoAcierto == null)
        {
            const int hz = 44100; int n = hz * 2;
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)hz;
                float env = Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t * 60f);
                d[i] = env * (0.55f * Mathf.Sin(2f * Mathf.PI * 98f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 147f * t + 0.5f) + 0.15f * Mathf.Sin(2f * Mathf.PI * 392f * t)) * 0.7f;
            }
            tonoAcierto = AudioClip.Create("TonoAcierto", n, 1, hz, false);
            tonoAcierto.SetData(d, 0);
        }
        AudioSource.PlayClipAtPoint(tonoAcierto, pos, 0.8f);
    }

    /// <summary>golpe sordo y desafinado: la piedra rechaza el orden</summary>
    static AudioClip tonoFallo;
    void SonarFallo(Vector3 pos)
    {
        if (tonoFallo == null)
        {
            const int hz = 44100; int n = (int)(hz * 1.4f);
            var d = new float[n]; var rng = new System.Random(3);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)hz;
                float env = Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(t * 90f);
                float ruido = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 14f) * 0.25f;
                d[i] = (env * (0.6f * Mathf.Sin(2f * Mathf.PI * 52f * t) + 0.4f * Mathf.Sin(2f * Mathf.PI * 55.5f * t) + 0.18f * Mathf.Sin(2f * Mathf.PI * 104f * t * (1f - 0.06f * t))) + ruido) * 0.8f;
            }
            tonoFallo = AudioClip.Create("TonoFallo", n, 1, hz, false);
            tonoFallo.SetData(d, 0);
        }
        AudioSource.PlayClipAtPoint(tonoFallo, pos, 0.9f);
    }

    void PrepararMaterialesResplandor()
    {
        foreach (Renderer renderer in piezaGiratoria.GetComponentsInChildren<Renderer>(true))
        {
            Material[] originales = renderer.sharedMaterials;
            Material[] instancias = (Material[])originales.Clone();
            Color[] emisiones = new Color[originales.Length];
            bool tieneEmision = false;

            for (int i = 0; i < originales.Length; i++)
            {
                Material original = originales[i];
                if (original == null || !original.HasProperty(IdColorEmision)) continue;

                emisiones[i] = original.GetColor(IdColorEmision);
                Material instancia = new Material(original);
                instancia.EnableKeyword("_EMISSION");
                instancia.SetColor(IdColorEmision, emisiones[i]);
                instancias[i] = instancia;
                tieneEmision = true;
            }

            if (!tieneEmision) continue;

            renderer.sharedMaterials = instancias;
            materialesResplandor.Add(new MaterialRendererState
            {
                renderer = renderer,
                originales = originales,
                instancias = instancias,
                emisionesOriginales = emisiones
            });
        }
    }

    void AplicarResplandor(float intensidad) { AplicarResplandor(intensidad, colorActual); }

    void AplicarResplandor(float intensidad, Color color)
    {
        foreach (MaterialRendererState estado in materialesResplandor)
        {
            for (int i = 0; i < estado.instancias.Length; i++)
            {
                Material material = estado.instancias[i];
                if (material != null && material.HasProperty(IdColorEmision))
                    material.SetColor(IdColorEmision, estado.emisionesOriginales[i] + color * intensidad);
            }
        }
    }

    void CancelarDestello()
    {
        if (destello != null)
        {
            StopCoroutine(destello);
            destello = null;
        }
        AplicarResplandor(0f);
    }

    void RestaurarMaterialesResplandor()
    {
        foreach (MaterialRendererState estado in materialesResplandor)
        {
            if (estado.renderer != null) estado.renderer.sharedMaterials = estado.originales;
            foreach (Material instancia in estado.instancias)
            {
                if (instancia == null || Contiene(estado.originales, instancia)) continue;
                if (Application.isPlaying) Destroy(instancia);
                else DestroyImmediate(instancia);
            }
        }
        materialesResplandor.Clear();
    }

    static bool Contiene(Material[] materiales, Material material)
    {
        foreach (Material actual in materiales)
            if (actual == material) return true;
        return false;
    }

    void OnDestroy()
    {
        RestaurarMaterialesResplandor();
    }
}
