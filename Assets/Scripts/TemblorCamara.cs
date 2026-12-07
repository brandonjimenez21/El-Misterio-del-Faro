using UnityEngine;

/// <summary>
/// Temblor de camara a demanda: TemblorCamara.Temblar(segundos, amplitud). Se añade solo a la camara del jugador. Resta su desplazamiento anterior
/// antes de que el jugador mueva la camara y lo vuelve a sumar despues, asi no se acumula ni pelea con el balanceo al andar.
/// </summary>
[DefaultExecutionOrder(-1000)]
public class TemblorCamara : MonoBehaviour
{
    static TemblorCamara instancia;
    float hasta, duracion = 1f, amplitud;
    Vector3 ultimo;
    float aturdInicio = -99f, aturdDur;
    Quaternion giroAplicado = Quaternion.identity, giroResultado; bool giroHecho;
    Camera cam;

    public static void Temblar(float segundos, float amplitud)
    {
        if (instancia == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            instancia = cam.GetComponent<TemblorCamara>();
            if (instancia == null) instancia = cam.gameObject.AddComponent<TemblorCamara>();
        }
        instancia.hasta = Time.time + segundos; instancia.duracion = segundos; instancia.amplitud = amplitud;
    }

    /// <summary>Aturdimiento: la camara se balancea y cabecea, el campo de vision late con el pulso y todo se va calmando. Dura 'segundos' (coincide con Presion_Silencio, latido a 0,95 s).</summary>
    public static void Aturdir(float segundos)
    {
        Temblar(0f, 0f);                                        // asegura la instancia
        if (instancia == null) return;
        instancia.aturdInicio = Time.time; instancia.aturdDur = segundos;
        TensionJugador.Pulso(0.5f);
    }

    void Update()
    {
        transform.localPosition -= ultimo; ultimo = Vector3.zero;
        // quita el giro de aturdimiento solo si nadie lo ha reescrito (si la camara cuelga del jugador, este fija la rotacion cada cuadro)
        if (giroHecho && Quaternion.Angle(transform.localRotation, giroResultado) < 0.001f) transform.localRotation *= Quaternion.Inverse(giroAplicado);
        giroHecho = false; giroAplicado = Quaternion.identity;
    }

    void LateUpdate()
    {
        float ta = Time.time - aturdInicio;
        if (ta >= 0f && ta < aturdDur)
        {
            float u = ta / aturdDur;
            float inten = Mathf.Clamp01(ta / 0.4f) * Mathf.Pow(1f - u, 1.2f);
            float roll = (Mathf.Sin(ta * 2f * Mathf.PI * 0.55f) * 5f + Mathf.Sin(ta * 2f * Mathf.PI * 1.3f) * 1.5f) * inten;
            float pitch = Mathf.Sin(ta * 2f * Mathf.PI * 0.4f + 1f) * 3f * inten;
            giroAplicado = Quaternion.Euler(pitch, 0f, roll);
            transform.localRotation *= giroAplicado; giroResultado = transform.localRotation; giroHecho = true;
            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null)
            {
                float fase = (ta - 0.8f) % 0.95f; float latido = ta >= 0.8f ? Mathf.Exp(-fase * 9f) + 0.6f * Mathf.Exp(-Mathf.Abs(fase - 0.2f) * 12f) : 0f;
                cam.fieldOfView *= 1f - 0.07f * inten * latido + 0.02f * inten * Mathf.Sin(ta * 1.7f);
            }
        }
        if (Time.time >= hasta) return;
        float k = Mathf.Clamp01((hasta - Time.time) / duracion);
        float t = Time.time * 45f;
        ultimo = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f, Mathf.PerlinNoise(t, 13f) - 0.5f) * 2f * amplitud * Mathf.Sqrt(k);
        transform.localPosition += ultimo;
    }

    void OnDisable() { transform.localPosition -= ultimo; ultimo = Vector3.zero; }
}
