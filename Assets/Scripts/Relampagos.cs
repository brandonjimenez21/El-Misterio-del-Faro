using System.Collections;
using UnityEngine;

/// <summary>
/// Relampagos aleatorios: destello doble de una luz direccional + subida breve de la luz ambiente.
/// El trueno (AudioSource opcional) suena con retraso segun la "distancia" del rayo.
/// </summary>
public class Relampagos : MonoBehaviour
{
    public Light luzDestello;
    [Header("Tiempo entre relampagos (segundos)")]
    public float intervaloMin = 14f;
    public float intervaloMax = 40f;
    [Header("Destello")]
    public float intensidadPico = 5f;
    public float ambienteExtra = 2.5f;
    [Header("Trueno (opcional)")]
    public AudioSource trueno;
    [Tooltip("Varios sonidos de trueno: se elige uno al azar en cada relampago")] public AudioClip[] truenos;
    [Tooltip("Volumen de un trueno cercano (0.4 km) y de uno lejano (3 km)")] public Vector2 volumen = new Vector2(1f, 0.35f);
    public Vector2 distanciaKm = new Vector2(0.4f, 3f);

    /// <summary>Se lanza al empezar cada relampago (fuerza 0..1 del primer pulso). Otros scripts lo usan para reaccionar.</summary>
    public static event System.Action AlRelampago;
    /// <summary>Intensidad actual del destello (0 = no hay relampago)</summary>
    public static float Brillo { get; private set; }
    /// <summary>Hay un destello en este momento</summary>
    public static bool EnDestello { get { return Brillo > 0.05f; } }

    float ambienteBase;

    void Start()
    {
        ambienteBase = RenderSettings.ambientIntensity;
        if (luzDestello != null) luzDestello.intensity = 0f;
        StartCoroutine(Bucle());
    }

    IEnumerator Bucle()
    {
        while (true)
        {
            // los relampagos van a ritmo de la tormenta: con aguacero llegan casi al doble de seguido, en la llovizna se espacian
            float espera = Random.Range(intervaloMin, intervaloMax), acumulado = 0f;
            while (acumulado < espera) { acumulado += Time.deltaTime * Mathf.Lerp(0.45f, 1.6f, ClimaAgua.Aguacero); yield return null; }
            yield return Destello();
        }
    }

    [ContextMenu("Probar relampago")]
    public void Probar() { StartCoroutine(Destello()); }

    IEnumerator Destello()
    {
        if (luzDestello == null) yield break;
        luzDestello.transform.rotation = Quaternion.Euler(Random.Range(15f, 55f), Random.Range(0f, 360f), 0f);
        float km = Random.Range(distanciaKm.x, distanciaKm.y);
        if (trueno != null)
        {
            if (truenos != null && truenos.Length > 0) trueno.clip = truenos[Random.Range(0, truenos.Length)];
            trueno.volume = Mathf.Lerp(volumen.x, volumen.y, Mathf.InverseLerp(distanciaKm.x, distanciaKm.y, km));
            trueno.pitch = Random.Range(0.92f, 1.05f);
            trueno.PlayDelayed(km * 1000f / 343f);
        }
        if (AlRelampago != null) AlRelampago();
        // pulsos: (duracion, fuerza)
        float[,] pulsos = { { 0.07f, 1f }, { 0.06f, 0.15f }, { 0.10f, 0.8f }, { 0.05f, 0.1f }, { 0.22f, 0.45f } };
        for (int i = 0; i < pulsos.GetLength(0); i++)
        {
            Aplicar(pulsos[i, 1]);
            yield return new WaitForSeconds(pulsos[i, 0]);
        }
        // desvanecer
        for (float t = 0f; t < 0.25f; t += Time.deltaTime) { Aplicar(0.3f * (1f - t / 0.25f)); yield return null; }
        Aplicar(0f);
    }

    static readonly int idRelampago = Shader.PropertyToID("_FaroRelampago");
    static readonly int idRelampagoDir = Shader.PropertyToID("_FaroRelampagoDir");

    void Aplicar(float f)
    {
        Brillo = f;
        // para el cielo (nubes iluminadas desde dentro, del lado del rayo) y los charcos
        Shader.SetGlobalFloat(idRelampago, f);
        if (luzDestello != null) Shader.SetGlobalVector(idRelampagoDir, -luzDestello.transform.forward);
        luzDestello.intensity = intensidadPico * f;
        RenderSettings.ambientIntensity = ambienteBase + ambienteExtra * f;
    }

    void OnDisable() { RenderSettings.ambientIntensity = ambienteBase > 0f ? ambienteBase : 1f; Shader.SetGlobalFloat(idRelampago, 0f); }
}
