using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Roca que corta el sendero al faro hasta resolver el Puzle 2 (los tres postes de navegacion). Mientras esta cerrada, el muro invisible
/// "Muro_Sendero" (de orilla a orilla) impide rodearla. Abrir() la hunde despacio en el suelo (piedra deslizandose) y quita el muro.
/// Llamalo desde el puzle: GetComponent&lt;BloqueoSendero&gt;().Abrir(). En el editor, menu del componente: "Abrir ahora".
/// </summary>
public class BloqueoSendero : MonoBehaviour
{
    public GameObject muro;
    [Tooltip("Metros que baja la roca al abrirse")] public float hundimiento = 9f;
    public float duracion = 7f;
    public UnityEvent alAbrirse;
    public bool Abierto { get; private set; }

    [Tooltip("Ancho de cada tramo del relleno de colision que sigue el frente de la roca (m)")] public float anchoTramo = 0.5f;

    Vector3 posInicial;
    void Awake() { posInicial = transform.position; }
    void Start() { RellenarColision(); }

    /// <summary>La roca vuelve a subir y cierra el camino (fase inversa del Puzle 2).</summary>
    public void Cerrar(AudioClip sonido)
    {
        if (!Abierto) return;
        Abierto = false;
        StopAllCoroutines();
        if (sonido != null) StartCoroutine(SonarApertura(sonido));
        StartCoroutine(Subir());
    }

    IEnumerator Subir()
    {
        if (muro != null) muro.SetActive(true);
        var c = GetComponent<Collider>(); if (c != null) c.enabled = true;
        var a = transform.position;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float u = t / duracion;
            transform.position = Vector3.Lerp(a, posInicial, u * u * (3f - 2f * u)) + new Vector3(Mathf.Sin(t * 40f), 0f, Mathf.Cos(t * 37f)) * 0.03f * (1f - u);
            yield return null;
        }
        transform.position = posInicial;
        Physics.SyncTransforms();
    }

    /// <summary>
    /// El collider de malla de la roca deja pasar al jugador unos centimetros en algunos puntos (la malla es abierta y con huecos entre bloques) y el muro
    /// invisible esta mas atras que las puntas de la roca. Se añaden cajas macizas, una por tramo, que llegan hasta el punto mas adelantado de la roca
    /// en ese tramo (lado del jugador, +z) y se apoyan en el muro: asi no se puede entrar en la roca, y desaparecen con el muro al abrirse.
    /// </summary>
    void RellenarColision()
    {
        var mc = GetComponent<MeshCollider>();
        var rend = GetComponent<Renderer>();
        if (muro == null || mc == null || rend == null) return;
        var muroBox = muro.GetComponent<BoxCollider>();
        if (muroBox == null) return;
        Physics.SyncTransforms();

        float frenteMuro = muro.transform.TransformPoint(muroBox.center + new Vector3(0f, 0f, muroBox.size.z * 0.5f)).z;
        Bounds bb = rend.bounds;
        float xMin = bb.min.x, xMax = bb.max.x, yMin = bb.min.y, yMax = bb.max.y;

        // el frente de la roca se mide con rayos contra su collider (no hace falta que la malla sea legible): por cada tramo, el punto mas adelantado
        int tramos = Mathf.Max(1, Mathf.CeilToInt((xMax - xMin) / anchoTramo));
        var frente = new float[tramos];
        float zSalida = bb.max.z + 3f;
        for (int i = 0; i < tramos; i++)
        {
            frente[i] = float.MinValue;
            for (int sx = 0; sx < 3; sx++)
            {
                float x = xMin + (i + sx * 0.5f) * anchoTramo;
                for (float y = yMin; y <= yMax; y += 0.5f)
                    if (mc.Raycast(new Ray(new Vector3(x, y, zSalida), Vector3.back), out var h, 12f) && h.point.z > frente[i]) frente[i] = h.point.z;
            }
        }
        float zAtras = muro.transform.TransformPoint(muroBox.center).z;
        float alto = (yMax - yMin) + 14f;
        int creados = 0;
        for (int i = 0; i < tramos; i++)
        {
            if (frente[i] <= frenteMuro + 0.05f) continue;                 // el muro ya queda por delante en este tramo
            var caja = new GameObject("RellenoRoca_" + i);
            caja.transform.SetParent(muro.transform, false);
            float z0 = zAtras, z1 = frente[i];
            Vector3 centroMundo = new Vector3(xMin + (i + 0.5f) * anchoTramo, yMin - 2f + alto * 0.5f, (z0 + z1) * 0.5f);
            caja.transform.position = centroMundo;
            var bc = caja.AddComponent<BoxCollider>();
            bc.size = new Vector3(anchoTramo + 0.02f, alto, Mathf.Abs(z1 - z0));
            creados++;
        }
        Debug.Log($"[Puzle 2] Relleno de colision de la roca: {creados} tramos.", this);
    }

    [ContextMenu("Abrir ahora")]
    public void Abrir()
    {
        AbrirConSonido(null);
    }

    public void AbrirConSonido(AudioClip sonido)
    {
        if (Abierto) return;
        Abierto = true;
        if (sonido != null) StartCoroutine(SonarApertura(sonido));
        StartCoroutine(Hundir());
    }

    IEnumerator SonarApertura(AudioClip clip)
    {
        var sonido = new GameObject("SFX_Apertura_Puzle2");
        var renderizador = GetComponent<Renderer>();
        if (renderizador != null) sonido.transform.position = renderizador.bounds.center;
        sonido.transform.SetParent(transform, true);

        var fuente = sonido.AddComponent<AudioSource>();
        fuente.clip = clip;
        fuente.playOnAwake = false;
        fuente.spatialBlend = 1f;
        fuente.minDistance = 3f;
        fuente.maxDistance = 35f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.volume = 0.85f;
        fuente.dopplerLevel = 0f;
        fuente.Play();

        float duracion = Mathf.Min(2.4f, clip.length);
        float espera = Mathf.Max(0f, duracion - 0.35f);
        yield return new WaitForSeconds(espera);
        for (float t = 0f; t < 0.35f; t += Time.deltaTime)
        {
            fuente.volume = 0.85f * (1f - t / 0.35f);
            yield return null;
        }

        fuente.Stop();
        Destroy(sonido);
    }

    IEnumerator Hundir()
    {
        var a = transform.position; var b = a + Vector3.down * hundimiento;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float u = t / duracion;
            transform.position = Vector3.Lerp(a, b, u * u * (3f - 2f * u)) + new Vector3(Mathf.Sin(t * 40f), 0f, Mathf.Cos(t * 37f)) * 0.03f * (1f - u);
            yield return null;
        }
        transform.position = b;
        if (muro != null) muro.SetActive(false);
        var c = GetComponent<Collider>(); if (c != null) c.enabled = false;
        alAbrirse?.Invoke();
    }
}
