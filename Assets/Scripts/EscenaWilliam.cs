using System.Collections;
using UnityEngine;

/// <summary>
/// Final: cuando George termina de leer la nota de William, un relampago, y fuera de los vidrios esta la silueta negra de los sustos.
/// Poco a poco media cara se ilumina: la sombra era el tio. Despues la pantalla se apaga y queda "Continuara". Se pone en el grupo William_Final_Grupo
/// (menu Faro/Importar/Colocar a William), que empieza oculto.
/// </summary>
public class EscenaWilliam : MonoBehaviour
{
    public GameObject william;                 // el modelo, oculto hasta la escena
    public Transform cara;                     // entre los ojos; su "forward" mira hacia la sala
    public Material material;
    public Vector3 eje;                        // eje de la linterna
    public float radio = 6.8f;                 // a que distancia del eje flota (el vidrio esta a 4,9 m)

    const float Acercar = 0.78f;               // la mirada se cierra un poco, sin cortarle el cuerpo
    static readonly int idRevelado = Shader.PropertyToID("_Revelado");
    Material propio;
    float negro, letras;                       // fundido final y el rotulo
    const float Apagado = 5f;                  // segundos que tarda en quedar a oscuras
    bool hecha;

    public static bool Empezada { get; private set; }

    void Start()
    {
        Empezada = false;
        if (william == null || cara == null || material == null)
        {
            Debug.LogError("[Final] Falta William (menu Faro/Importar/Colocar a William).");
            enabled = false;
            return;
        }
        propio = new Material(material);       // copia: la escena no cambia el asset
        foreach (var r in william.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = propio;
        william.SetActive(false);
        LecturaInteractuable.AlCerrar += NotaCerrada;
    }

    void OnDestroy()
    {
        LecturaInteractuable.AlCerrar -= NotaCerrada;
        if (hecha) TensionJugador.FactorFov = 1f;
    }

    void NotaCerrada(LecturaInteractuable lectura, JugadorControl jugador)
    {
        if (hecha || !lectura.name.StartsWith("Nota_William")) return;
        hecha = true;
        Empezada = true;
        StartCoroutine(Aparecer(jugador));
    }

    /// <summary>Lo pone donde George pueda verlo desde donde esta: mirando por un vidrio junto a la nota, sin que su columna lo tape.</summary>
    public void Colocar(Vector3 ojos, Vector3 mirando)
    {
        const float RadioVidrio = 4.9f;
        Vector2 o = new Vector2(ojos.x - eje.x, ojos.z - eje.z);
        Vector2 columna = new Vector2(0f, 4.95f);               // la columna de la nota, al norte
        Vector2 vista = new Vector2(mirando.x, mirando.z).normalized;
        Vector2 mejor = Vector2.zero;
        float nota = float.MinValue;
        foreach (float rumbo in new[] { 9f, -9f, 20f, -20f })
        {
            float a = rumbo * Mathf.Deg2Rad;
            Vector2 vidrio = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * RadioVidrio;
            Vector2 d = (vidrio - o).normalized;
            // se sigue la linea de la vista a traves de ese vidrio hasta salir a la distancia pedida
            float b = Vector2.Dot(o, d);
            Vector2 sitio = o + d * (-b + Mathf.Sqrt(Mathf.Max(0f, b * b - o.sqrMagnitude + radio * radio)));
            float t = Mathf.Clamp01(Vector2.Dot(columna - o, sitio - o) / (sitio - o).sqrMagnitude);
            float libre = Vector2.Distance(columna, o + (sitio - o) * t);
            // primero que no lo tape la columna; despues, que haya que girar poco
            float puntos = Mathf.Min(libre, 0.7f) * 10f + Vector2.Dot(d, vista);
            if (puntos > nota) { nota = puntos; mejor = sitio; }
        }
        var pies = new Vector3(eje.x + mejor.x, william.transform.position.y, eje.z + mejor.y);
        Vector3 haciaEl = Vector3.ProjectOnPlane(ojos - pies, Vector3.up).normalized;
        william.transform.SetPositionAndRotation(pies, Quaternion.LookRotation(haciaEl));
        cara.SetPositionAndRotation(pies + Vector3.up * 1.6f + haciaEl * 0.1f, Quaternion.LookRotation(haciaEl));
    }

    IEnumerator Aparecer(JugadorControl jugador)
    {
        // la sombra ya no vuelve a salir por la isla: se ha mostrado quien era
        var sustos = FindFirstObjectByType<SustosDirector>();
        if (sustos != null) sustos.enabled = false;
        var sombra = FindFirstObjectByType<FiguraDistante>();
        if (sombra != null) { sombra.OcultarYa(); sombra.enabled = false; }

        yield return new WaitForSeconds(0.4f);
        jugador.MostrarInterfazModal();        // George se queda clavado
        jugador.EnEscena = true;

        var camara = Camera.main != null ? Camera.main.transform : jugador.transform;
        Colocar(camara.position, camara.forward);
        Shader.SetGlobalVector("_WilliamCentro", cara.position);
        Shader.SetGlobalVector("_WilliamLado", cara.right);
        Shader.SetGlobalVector("_WilliamFrente", cara.forward);
        propio.SetFloat(idRevelado, 0f);

        var rayo = FindFirstObjectByType<Relampagos>();
        if (rayo != null) rayo.Probar();
        william.SetActive(true);
        SonidoAmbiente.AgacharLluvia(9f);
        if (AudiosTerror.Instancia != null) AudiosTerror.Sonar2D(AudiosTerror.Instancia.aparicion, 1f);
        TensionJugador.Pulso(0.6f);

        // la mirada gira hacia el, todavia una silueta
        Vector3 mira = cara.position + Vector3.down * 0.5f;      // al pecho: caben la cara y las piernas
        for (float t = 0f; t < 1.4f; t += Time.deltaTime)
        {
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-4f * Time.deltaTime));
            yield return null;
        }
        // media cara sale de la sombra; George habla en cuanto empieza a reconocerla
        bool dicho = false;
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            if (!dicho && t > 0.8f) { dicho = true; PensamientosGeorge.Ya("…¿Eres tú… tío William?"); }
            propio.SetFloat(idRevelado, Mathf.SmoothStep(0f, 1f, t / 2.2f));
            TensionJugador.FactorFov = Mathf.Lerp(1f, Acercar, Mathf.SmoothStep(0f, 1f, t / 2.2f));
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-3f * Time.deltaTime));
            yield return null;
        }
        propio.SetFloat(idRevelado, 1f);
        TensionJugador.FactorFov = Acercar;
        // George no deja de mirarlo mientras todo se va apagando; ya no se recupera el control: es el final
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-3f * Time.deltaTime));
            yield return null;
        }
        for (float t = 0f; t < Apagado; t += Time.deltaTime)
        {
            negro = Mathf.SmoothStep(0f, 1f, t / Apagado);
            jugador.MirarHacia(mira, 1f - Mathf.Exp(-3f * Time.deltaTime));
            yield return null;
        }
        negro = 1f;
        yield return new WaitForSeconds(1f);
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            letras = t / 2f;
            yield return null;
        }
        letras = 1f;
    }

    GUIStyle estilo;

    void OnGUI()
    {
        if (negro <= 0f) return;
        GUI.depth = -100;                      // por encima de todo lo demas de la pantalla
        var antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, negro);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        if (letras > 0f)
        {
            if (estilo == null)
            {
                estilo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                estilo.normal.textColor = Color.white;
            }
            estilo.fontSize = Mathf.Clamp(Screen.height / 16, 32, 90);
            GUI.color = new Color(0.9f, 0.86f, 0.76f, letras);
            GUI.Label(new Rect(0f, 0f, Screen.width, Screen.height), "Continuará…", estilo);
        }
        GUI.color = antes;
    }
}
