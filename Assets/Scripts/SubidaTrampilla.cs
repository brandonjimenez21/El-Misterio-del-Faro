using System.Collections;
using UnityEngine;

/// <summary>
/// Subida a la sala de la linterna. Cuando la caldera ya ha destrabado la trampilla, con E (en la placa o en la escala) la pantalla
/// se oscurece, se oye subir y George aparece arriba, con la trampilla otra vez cerrada a su espalda. Se crea solo al empezar.
/// </summary>
public class SubidaTrampilla : MonoBehaviour
{
    // centro de la trampilla y direccion "hacia fuera de la torre" (blender/scripts/trampilla_v4.py)
    static readonly Vector3 Centro = new Vector3(7.79f, 46.67f, -92.61f);
    public static readonly Vector3 Fuera = new Vector3(0.349f, 0f, -0.937f);

    public static bool Arriba { get; private set; }

    PuertaInteractuable trampilla;
    JugadorControl jugador;
    float negro;
    bool subiendo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        Arriba = false;
        if (FindFirstObjectByType<JugadorControl>() != null) new GameObject("Subida_Trampilla").AddComponent<SubidaTrampilla>();
    }

    IEnumerator Start()
    {
        yield return null;                       // JugadorControl.Start crea antes la trampilla
        foreach (var puerta in FindObjectsByType<PuertaInteractuable>(FindObjectsSortMode.None))
            if (puerta.name.StartsWith("Trampilla")) trampilla = puerta;
        if (trampilla == null) { Debug.LogError("[Trampilla] No esta la trampilla en la escena."); yield break; }
        trampilla.UsarEnLugarDeAbrir("Pulsa E para subir", Subir);
        trampilla.duracion = 1.5f;               // hoja de hierro pesada

        // zona sobre la escala, para que valga apuntar a los barrotes
        var zona = new GameObject("Zona_Escala_Trampilla");
        zona.transform.SetParent(transform, false);
        zona.transform.SetPositionAndRotation(new Vector3(Centro.x, 45.25f, Centro.z) - Fuera * 0.84f, Quaternion.LookRotation(Fuera, Vector3.up));
        var caja = zona.AddComponent<BoxCollider>();
        caja.size = new Vector3(0.75f, 2.2f, 0.5f);
        caja.isTrigger = true;
        var punto = zona.AddComponent<PuntoCaldera>();
        punto.texto = () => Arriba ? "La trampilla está cerrada" : trampilla.Bloqueada ? "Pulsa E para examinar la escala" : "Pulsa E para subir";
        punto.accion = j => trampilla.Interactuar(j);
    }

    void Subir(JugadorControl quien)
    {
        if (subiendo || Arriba) return;
        jugador = quien;
        StartCoroutine(Secuencia());
    }

    IEnumerator Secuencia()
    {
        subiendo = true;
        jugador.MostrarInterfazModal();
        jugador.EnEscena = true;

        // George se pone debajo del hueco y mira arriba: desde mas lejos no se ve que la hoja se abra
        Vector3 mira = Centro + Fuera * 0.1f;
        Vector3 desde = jugador.transform.position;
        Vector3 debajo = Centro - Fuera * 0.38f;
        debajo.y = desde.y;
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            jugador.Colocar(Vector3.Lerp(desde, debajo, Mathf.SmoothStep(0f, 1f, (t + Time.deltaTime) / 0.9f)));
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-9f * Time.deltaTime));
            yield return null;
        }
        Sonar("Trampilla_Abre", 0.9f);
        trampilla.Abrir();
        for (float t = 0f; t < 1.9f; t += Time.deltaTime)
        {
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-6f * Time.deltaTime));
            yield return null;
        }
        yield return Fundir(0f, 1f, 0.6f);

        Sonar("Subida_Escala", 0.85f);
        yield return new WaitForSecondsRealtime(1.9f);

        // arriba, junto a la trampilla y mirando hacia el centro de la sala
        Vector3 pies = Centro - Fuera * 1.55f;
        if (Physics.Raycast(pies + Vector3.up * 1.5f, Vector3.down, out var suelo, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) pies.y = suelo.point.y;
        jugador.Teletransportar(pies + Vector3.up * 0.05f, -Fuera);
        Arriba = true;
        trampilla.Cerrar();                      // se cierra mientras todo esta negro
        trampilla.Bloquear("Se ha cerrado de golpe. No cede… No hay vuelta atrás.");

        Sonar("Trampilla_Cierre", 1f);
        yield return new WaitForSecondsRealtime(0.85f);
        yield return Fundir(1f, 0f, 0.7f);
        jugador.EnEscena = false;
        jugador.CerrarInterfazModal();
        subiendo = false;
        TemblorCamara.Temblar(0.4f, 0.025f);
        PensamientosGeorge.Mensaje("La trampilla… se ha cerrado sola a mi espalda.", 0.3f);
    }

    IEnumerator Fundir(float desde, float hasta, float duracion)
    {
        for (float t = 0f; t < duracion; t += Time.unscaledDeltaTime)
        {
            negro = Mathf.Lerp(desde, hasta, t / duracion);
            yield return null;
        }
        negro = hasta;
    }

    static void Sonar(string nombre, float volumen)
    {
        var clip = Resources.Load<AudioClip>("Caldera/" + nombre);
        if (clip == null) { Debug.LogWarning("[Trampilla] Falta el sonido " + nombre); return; }
        var go = new GameObject("Sonido_" + nombre);
        var a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volumen;
        a.spatialBlend = 0f;                     // lo oye en primera persona, con la pantalla en negro
        a.Play();
        Destroy(go, clip.length + 0.3f);
    }

    void OnGUI()
    {
        if (negro <= 0f) return;
        GUI.depth = -50;
        var antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, negro);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = antes;
    }
}
