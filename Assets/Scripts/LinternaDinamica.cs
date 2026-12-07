using System.Collections;
using UnityEngine;

/// <summary>
/// Farol de mano: luz naranja que sale de la llama y ALUMBRA EN TODAS DIRECCIONES (luz puntual con sombras suaves, no un haz), mas un resplandor
/// ancho y tenue. La luz va pegada a la lampara, asi que se balancea con LinternaPendulo y las sombras se mueven. Con F, JugadorControl llama a
/// Alternar(): el jugador sube el farol hasta su cara (se mueven los brazos, la camara no), gira la rueda de la mecha para bajar o subir la llama y lo baja de nuevo.
/// LuzParpadeo / LinternaTension siguen haciendo el parpadeo y los apagones con la tension.
/// Se crea sola al empezar (ImportarJugador tambien la deja montada).
/// </summary>
[DefaultExecutionOrder(200)]
public class LinternaDinamica : MonoBehaviour
{
    [Header("Luz del farol")]
    public Color color = new Color(1f, 0.62f, 0.30f);
    public float intensidad = 7f;
    public float alcance = 17f;
    [Header("Resplandor ancho")]
    public float intensidadResplandor = 1.1f;
    public float alcanceResplandor = 30f;
    [Header("Animacion de encender / apagar")]
    public bool animarCamara = false;   // desactivada: F enciende y apaga al instante (la animacion de subir el farol a la cara queda aqui por si se quiere volver a usar)
    [Tooltip("Donde queda el farol al subirlo, respecto a la camara (derecha, arriba, delante)")] public Vector3 distanciaCara = new Vector3(0.12f, -0.10f, 0.45f);
    public float duracionAcercar = 0.65f;
    public float duracionMecha = 0.9f;
    [Tooltip("Giro de la lampara al accionar la rueda (grados)")] public float giroRueda = 28f;

    public Light haz, relleno;
    public bool PuedeAnimar => animarCamara && !animando && haz != null && lampara != null && !jugador.controlBloqueado;

    JugadorControl jugador;
    Transform camara, lampara;
    LuzParpadeo parpadeo;
    bool animando;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        var j = FindFirstObjectByType<JugadorControl>();
        if (j == null || j.GetComponent<LinternaDinamica>() != null) return;
        j.gameObject.AddComponent<LinternaDinamica>();
    }

    void Start()
    {
        jugador = GetComponent<JugadorControl>();
        camara = jugador.cabeza != null ? jugador.cabeza : transform;
        var cam = camara.GetComponentInChildren<Camera>();
        if (cam != null) camara = cam.transform;
        var pendulo = jugador.GetComponentInChildren<LinternaPendulo>(true);
        lampara = pendulo != null ? pendulo.transform : null;
        if (lampara == null)       // la escena puede no tener LinternaPendulo: se busca la lampara por su nombre
            foreach (var t in jugador.GetComponentsInChildren<Transform>(true)) if (t.name == "Linterna_Mano") { lampara = t; break; }

        Vector3 centro = camara.TransformPoint(0.25f, -0.35f, 0.5f);
        if (lampara != null) { var r = lampara.GetComponent<Renderer>(); centro = r != null ? r.bounds.center : lampara.position; }

        if (haz == null)
        {
            var viejo = jugador.luzLinterna;
            if (viejo != null && viejo.type == LightType.Point) haz = viejo;
            else
            {
                if (viejo != null) viejo.enabled = false;        // un foco anterior se sustituye por el farol
                var go = new GameObject("Farol_Luz");
                go.transform.SetParent(lampara != null ? lampara : camara, false);
                go.transform.position = centro;
                haz = go.AddComponent<Light>();
            }
        }
        haz.type = LightType.Point;
        haz.color = color; haz.intensity = intensidad; haz.range = alcance;
        haz.shadows = LightShadows.Soft; haz.shadowStrength = 0.9f; haz.shadowNearPlane = 0.15f;
        haz.renderMode = LightRenderMode.ForcePixel;
        parpadeo = haz.GetComponent<LuzParpadeo>();
        if (parpadeo == null)
        {
            parpadeo = haz.gameObject.AddComponent<LuzParpadeo>();
            parpadeo.variacion = 0.14f; parpadeo.velocidad = 4.5f; parpadeo.movimiento = 0.004f;
        }
        if (haz.GetComponent<LinternaTension>() == null) haz.gameObject.AddComponent<LinternaTension>();
        jugador.luzLinterna = haz;

        if (relleno == null)
        {
            var gr = new GameObject("Farol_Resplandor");
            gr.transform.SetParent(haz.transform, false);
            relleno = gr.AddComponent<Light>();
            relleno.type = LightType.Point; relleno.shadows = LightShadows.None;
        }
        relleno.color = color; relleno.intensity = intensidadResplandor; relleno.range = alcanceResplandor;

        jugador.BrilloLlama(1f);
        haz.enabled = relleno.enabled = jugador.linternaEncendida;
    }

    void LateUpdate()
    {
        // despues del Animator: el desplazamiento de los brazos se suma a lo que haya
        if (animando && brazosT != null) brazosT.localPosition = brazosBase + despBrazos;
        if (relleno == null || haz == null) return;
        bool on = haz.enabled;
        if (relleno.enabled != on) relleno.enabled = on;
        relleno.intensity = intensidadResplandor * (intensidad > 0f ? haz.intensity / intensidad : 1f);
    }

    /// <summary>Enciende si esta apagado y apaga si esta encendido, con el plano de camara</summary>
    public void Alternar()
    {
        if (animando) return;
        StartCoroutine(Animar(!jugador.linternaEncendida));
    }

    Vector3 despBrazos; Transform brazosT; Vector3 brazosBase;

    IEnumerator Animar(bool encender)
    {
        animando = true;
        jugador.controlBloqueado = true;
        brazosT = jugador.brazos != null ? jugador.brazos.transform : lampara.root;
        brazosBase = brazosT.localPosition;

        // el jugador sube el farol hasta delante de su cara: se calcula cuanto hay que mover los brazos (en el espacio de la camara)
        var rend = lampara.GetComponent<Renderer>();
        Vector3 centro = rend != null ? rend.bounds.center : lampara.position;
        Vector3 meta = camara.TransformPoint(distanciaCara);
        Vector3 total = brazosT.parent != null ? brazosT.parent.InverseTransformVector(meta - centro) : meta - centro;

        for (float t = 0f; t < duracionAcercar; t += Time.deltaTime)
        {
            despBrazos = total * Mathf.SmoothStep(0f, 1f, t / duracionAcercar);
            yield return null;
        }
        despBrazos = total;

        Quaternion giroInicial = lampara.localRotation;
        Vector3 eje = Vector3.down;
        var mf = lampara.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && mf.sharedMesh.bounds.center.sqrMagnitude > 1e-6f) eje = mf.sharedMesh.bounds.center.normalized;

        if (encender) { jugador.FijarFarol(true); Fijar(0f); }       // la llama existe pero a cero: sube con la rueda
        yield return new WaitForSeconds(0.15f);
        float kAnt = 0f;
        for (float t = 0f; t < duracionMecha; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duracionMecha);
            Fijar(encender ? k : 1f - k);
            lampara.localRotation = lampara.localRotation * Quaternion.AngleAxis(giroRueda * (k - kAnt) * (encender ? 1f : -1f), eje);
            kAnt = k;
            yield return null;
        }
        if (encender) Fijar(1f);
        else { Fijar(0f); jugador.FijarFarol(false); Fijar(1f); }
        yield return new WaitForSeconds(encender ? 0.55f : 0.4f);

        for (float t = 0f; t < duracionAcercar; t += Time.deltaTime)
        {
            despBrazos = total * (1f - Mathf.SmoothStep(0f, 1f, t / duracionAcercar));
            yield return null;
        }
        despBrazos = Vector3.zero;
        brazosT.localPosition = brazosBase;
        jugador.controlBloqueado = false;
        animando = false;
    }

    void Fijar(float k)
    {
        if (parpadeo != null) parpadeo.factor = k;
        jugador.BrilloLlama(k);
    }
}
