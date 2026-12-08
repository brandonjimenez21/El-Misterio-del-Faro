using System.Collections;
using UnityEngine;

/// <summary>
/// Sala de la linterna: la lampara esta apagada hasta que George baja la palanca (E). Entonces prende la llama, la lente se ilumina y
/// gira, y el haz del faro (FaroBaliza) queda encendido. Se crea solo al empezar.
/// </summary>
public class LuzDelFaro : MonoBehaviour
{
    public static bool Encendida { get; private set; }

    Transform palanca, cristal, aros;
    GameObject nota;                            // la nota de William: no se ve hasta que el faro luce
    Renderer llama, rCristal;
    FaroBaliza baliza;
    Light luz;
    readonly Light[] focos = new Light[2];      // los dos haces que barren la sala
    MaterialPropertyBlock bloque, bloqueLlama;
    Material nucleo, halo, hazSala;             // resplandor de la lampara y haces visibles dentro de la sala
    Transform hacesSala;
    float brillo;
    bool accionada, avisado;
    float tiempoArriba;
    static readonly int idEmision = Shader.PropertyToID("_EmissionColor");
    static readonly Color ColorLente = new Color(1f, 0.66f, 0.28f);

    // fuerza de la lampara encendida
    const float IntensidadSala = 16f, IntensidadFocos = 90f, BrilloLente = 3.2f, BrilloLlama = 28f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        Encendida = false;
        if (FindFirstObjectByType<JugadorControl>() != null) new GameObject("Luz_Del_Faro").AddComponent<LuzDelFaro>();
    }

    void Start()
    {
        palanca = Hallar("Palanca_Faro");
        cristal = Hallar("Lente_Cristal");
        aros = Hallar("Lente_Aros");
        var f = Hallar("Lente_Llama");
        var grupoNota = Hallar("Nota_William_Grupo");
        if (grupoNota != null) { nota = grupoNota.gameObject; nota.SetActive(false); }
        else Debug.LogWarning("[Faro] No esta la nota de William (menu Faro/Importar/Colocar la nota de William).");
        baliza = FindFirstObjectByType<FaroBaliza>();
        if (palanca == null || cristal == null || aros == null || f == null)
        {
            Debug.LogError("[Faro] Faltan piezas de la linterna (menu Faro/Importar/Colocar la sala de la linterna).");
            enabled = false;
            return;
        }
        llama = f.GetComponent<Renderer>();
        llama.enabled = false;
        rCristal = cristal.GetComponent<Renderer>();
        bloque = new MaterialPropertyBlock();
        bloqueLlama = new MaterialPropertyBlock();

        luz = new GameObject("Luz_Lente").AddComponent<Light>();
        luz.transform.SetParent(transform, false);
        luz.transform.position = llama.bounds.center;
        luz.type = LightType.Point;
        luz.color = new Color(1f, 0.68f, 0.34f);
        luz.range = 24f;
        luz.enabled = false;

        // dos haces opuestos salen de la lente y recorren vidrios, hierros y suelo, a la vez que el haz de fuera
        for (int i = 0; i < focos.Length; i++)
        {
            var f2 = new GameObject("Foco_Lente_" + i).AddComponent<Light>();
            f2.transform.SetParent(transform, false);
            f2.transform.position = llama.bounds.center;
            f2.type = LightType.Spot;
            f2.color = new Color(1f, 0.82f, 0.55f);
            f2.spotAngle = 46f;
            f2.innerSpotAngle = 20f;
            f2.range = 30f;
            f2.enabled = false;
            focos[i] = f2;
        }

        CrearResplandor();

        // zona de la palanca y su consola
        var b = palanca.GetComponent<Renderer>().bounds;
        var zona = new GameObject("Zona_Palanca_Faro");
        zona.transform.SetParent(transform, false);
        zona.transform.position = b.center + Vector3.down * 0.15f;
        var caja = zona.AddComponent<BoxCollider>();
        caja.size = new Vector3(0.65f, 0.95f, 0.65f);
        caja.isTrigger = true;
        var punto = zona.AddComponent<PuntoCaldera>();
        punto.texto = () => accionada ? "El faro está encendido" : "Pulsa E para encender el faro";
        punto.accion = _ => Accionar();
    }

    static Transform Hallar(string nombre)
    {
        var go = GameObject.Find(nombre);
        return go != null ? go.transform : null;
    }

    void CrearResplandor()
    {
        var sombreado = Resources.Load<Shader>("Caldera/Resplandor");
        if (sombreado == null) { Debug.LogWarning("[Faro] Falta el sombreador del resplandor"); return; }
        Vector3 centro = llama.bounds.center;

        var cuadro = new Mesh { name = "Resplandor" };
        cuadro.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
        cuadro.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        cuadro.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        cuadro.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        cuadro.bounds = new Bounds(Vector3.zero, Vector3.one * 1.5f);

        nucleo = new Material(sombreado);
        halo = new Material(sombreado);
        Pieza("Nucleo_Lampara", cuadro, nucleo, centro, 1.7f);
        Pieza("Halo_Lampara", cuadro, halo, centro, 6f);

        // dos haces opuestos, cada uno con una hoja tumbada y otra de pie
        hacesSala = new GameObject("Haces_Sala").transform;
        hacesSala.SetParent(transform, false);
        hacesSala.position = centro;
        hazSala = new Material(sombreado);
        hazSala.SetFloat("_Cartel", 0f);
        var vertices = new System.Collections.Generic.List<Vector3>();
        var uv = new System.Collections.Generic.List<Vector2>();
        var normales = new System.Collections.Generic.List<Vector3>();
        var caras = new System.Collections.Generic.List<int>();
        foreach (var sentido in new[] { 1f, -1f })
            foreach (var ancho in new[] { Vector3.right, Vector3.up })
            {
                int n = vertices.Count;
                Vector3 fin = Vector3.forward * sentido * 7.5f;
                vertices.AddRange(new[] { -ancho * 0.35f, fin - ancho * 1.5f, fin + ancho * 1.5f, ancho * 0.35f });
                uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                Vector3 normal = Vector3.Cross(Vector3.forward, ancho).normalized;
                normales.AddRange(new[] { normal, normal, normal, normal });
                caras.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
        var hoja = new Mesh { name = "Haces_Sala" };
        hoja.SetVertices(vertices);
        hoja.SetUVs(0, uv);
        hoja.SetNormals(normales);
        hoja.SetTriangles(caras, 0);
        var go = new GameObject("Hojas");
        go.transform.SetParent(hacesSala, false);
        go.AddComponent<MeshFilter>().sharedMesh = hoja;
        Dibujar(go, hazSala);
        Resplandecer(0f, 1f);
    }

    void Pieza(string nombre, Mesh malla, Material material, Vector3 punto, float tam)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        go.transform.position = punto;
        go.transform.localScale = Vector3.one * tam;
        go.AddComponent<MeshFilter>().sharedMesh = malla;
        Dibujar(go, material);
    }

    static void Dibujar(GameObject go, Material material)
    {
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    void Resplandecer(float fuerza, float parpadeo)
    {
        if (nucleo == null) return;
        float k = fuerza * parpadeo;
        nucleo.SetColor("_Color", new Color(1f, 0.82f, 0.52f) * (9f * k));
        halo.SetColor("_Color", new Color(1f, 0.66f, 0.30f) * (0.9f * k));
        hazSala.SetColor("_Color", new Color(1f, 0.80f, 0.50f) * (Encendida ? 0.55f * k : 0f));
    }

    void Accionar()
    {
        if (accionada) return;
        accionada = true;
        StartCoroutine(Prender());
    }

    IEnumerator Prender()
    {
        Sonar("Palanca_Faro", palanca.position, 1f, false);

        // la palanca baja: gira alrededor de su eje horizontal, hacia fuera de la lampara
        Vector3 fuera = Vector3.ProjectOnPlane(palanca.position - llama.bounds.center, Vector3.up).normalized;
        Vector3 eje = Vector3.Cross(Vector3.up, fuera);
        float hecho = 0f;
        for (float t = 0f; t < 0.55f; t += Time.deltaTime)
        {
            float k = 72f * Mathf.SmoothStep(0f, 1f, t / 0.55f);
            palanca.Rotate(eje, k - hecho, Space.World);
            hecho = k;
            yield return null;
        }
        palanca.Rotate(eje, 72f - hecho, Space.World);
        TemblorCamara.Temblar(0.5f, 0.03f);

        yield return new WaitForSeconds(0.6f);               // llega el gas
        llama.enabled = true;
        luz.enabled = true;
        // titubea dos veces antes de asentarse
        foreach (var paso in new[] { 0.5f, 0.05f, 0.7f, 0.15f })
        {
            brillo = paso;
            yield return new WaitForSeconds(0.14f);
        }
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            brillo = Mathf.Lerp(0.15f, 1f, Mathf.SmoothStep(0f, 1f, t / 2.2f));
            yield return null;
        }
        brillo = 1f;
        Encendida = true;
        if (baliza != null) baliza.Encender();
        Sonar("Faro_Motor", llama.bounds.center, 0.5f, true);
        if (nota != null) nota.SetActive(true);
        PensamientosGeorge.Mensaje("Luz… El faro vuelve a girar. Que alguien, en alguna parte, la vea.", 0.8f);
        yield return new WaitForSeconds(3.8f);
        if (!EscenaWilliam.Empezada)                         // si ya la ha leido, sobra
            PensamientosGeorge.Ya("En la columna que mira al muelle… hay una hoja clavada. Es la letra de William.");
    }

    void Update()
    {
        // la primera vez arriba, George repara en la lampara apagada
        if (!avisado && !accionada && SubidaTrampilla.Arriba)
        {
            tiempoArriba += Time.deltaTime;
            if (tiempoArriba > 8f)
            {
                avisado = true;
                PensamientosGeorge.Mensaje("La lámpara está apagada. Junto a la lente hay una palanca.", 0.1f);
            }
        }
        if (!accionada) return;

        float parpadeo = 1f + (Mathf.PerlinNoise(Time.time * 6f, 0.7f) - 0.5f) * 0.18f;
        luz.intensity = IntensidadSala * brillo * parpadeo;
        rCristal.GetPropertyBlock(bloque);
        bloque.SetColor(idEmision, ColorLente * (BrilloLente * brillo * parpadeo));
        rCristal.SetPropertyBlock(bloque);
        llama.GetPropertyBlock(bloqueLlama);
        bloqueLlama.SetColor(idEmision, ColorLente * (BrilloLlama * brillo * parpadeo));
        llama.SetPropertyBlock(bloqueLlama);

        Vector3 rumbo = baliza != null && baliza.pivote != null ? baliza.pivote.forward : Vector3.forward;
        Resplandecer(brillo, parpadeo);
        if (hacesSala != null) hacesSala.rotation = Quaternion.LookRotation(rumbo);
        for (int i = 0; i < focos.Length; i++)
        {
            focos[i].enabled = Encendida;
            focos[i].intensity = IntensidadFocos * brillo;
            // un poco inclinados hacia abajo, para que se vea la mancha de luz pasar tambien por el suelo
            focos[i].transform.rotation = Quaternion.LookRotation((i == 0 ? rumbo : -rumbo) + Vector3.down * 0.32f);
        }

        if (Encendida)
        {
            float giro = (baliza != null ? baliza.velocidadGiro : 14f) * Time.deltaTime;
            cristal.Rotate(Vector3.up, giro, Space.World);
            aros.Rotate(Vector3.up, giro, Space.World);
        }
    }

    void Sonar(string nombre, Vector3 punto, float volumen, bool enBucle)
    {
        var clip = Resources.Load<AudioClip>("Caldera/" + nombre);
        if (clip == null) { Debug.LogWarning("[Faro] Falta el sonido " + nombre); return; }
        var go = new GameObject("Sonido_" + nombre);
        go.transform.SetParent(transform, false);
        go.transform.position = punto;
        var a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volumen;
        a.loop = enBucle;
        a.spatialBlend = 0.85f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 2f;
        a.maxDistance = 18f;
        a.Play();
        if (!enBucle) Destroy(go, clip.length + 0.3f);
    }
}
