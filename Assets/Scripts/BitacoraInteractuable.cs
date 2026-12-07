using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class BitacoraInteractuable : MonoBehaviour, IInteractuable, IInteractuableConTexto
{
    const string NombreObjeto = "Bitacora_Farero";
    const string TextoPista =
        "Hoy, dos horas antes de la medianoche, el mar rugió como nunca. Al dar las cero horas, la marea alcanzó su punto más alto, " +
        "dejando ningún rastro del antiguo muelle. Tuvieron que pasar cuatro horas más para que las aguas volvieran a calmarse.";

    static GUIStyle estiloTitulo;
    static GUIStyle estiloTexto;
    static GUIStyle estiloCierre;

    [Tooltip("Pagina ilustrada (vieja, con el mismo texto). Si esta vacia se dibuja la pagina plana de antes.")] public Texture2D paginaIlustrada;
    bool abierta;
    JugadorControl jugador;

    public string TextoInteraccion => "Pulsa E para leer la bitácora";

    public static void ConfigurarEnEscena()
    {
        Scene escena = SceneManager.GetActiveScene();
        int encontradas = 0;
        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            foreach (Transform objeto in raiz.GetComponentsInChildren<Transform>(true))
            {
                if (objeto.name != NombreObjeto) continue;

                if (objeto.GetComponent<BitacoraInteractuable>() == null)
                    objeto.gameObject.AddComponent<BitacoraInteractuable>();
                encontradas++;
            }
        }

        if (encontradas == 0)
            Debug.LogError($"No se encontro el objeto {NombreObjeto} en la escena {escena.name}.");
    }

    void Awake()
    {
        if (GetComponent<Collider>() != null) return;

        Renderer render = GetComponent<Renderer>();
        if (render == null) render = GetComponentInChildren<Renderer>(true);
        if (render == null)
        {
            Debug.LogError($"No se encontro un renderer para crear el collider de {NombreObjeto}.", this);
            return;
        }

        Bounds limites = render.localBounds;
        Transform rendererTransform = render.transform;
        Vector3 centro = limites.center;
        Vector3 ext = limites.extents;
        Bounds locales = new Bounds(transform.InverseTransformPoint(rendererTransform.TransformPoint(centro)), Vector3.zero);

        for (int x = -1; x <= 1; x += 2)
        for (int y = -1; y <= 1; y += 2)
        for (int z = -1; z <= 1; z += 2)
        {
            Vector3 esquina = centro + Vector3.Scale(ext, new Vector3(x, y, z));
            locales.Encapsulate(transform.InverseTransformPoint(rendererTransform.TransformPoint(esquina)));
        }

        BoxCollider colision = gameObject.AddComponent<BoxCollider>();
        colision.center = locales.center;
        colision.size = locales.size * 1.1f;
        colision.isTrigger = true;
    }

    void Update()
    {
        if (abierta && jugador != null && !jugador.InterfazModal)
        {
            abierta = false;
            jugador = null;
        }
    }

    public void Interactuar(JugadorControl quien)
    {
        if (abierta || quien == null) return;

        jugador = quien;
        abierta = true;
        jugador.MostrarInterfazModal();
        PensamientosGeorge.Leido(NombreObjeto);
    }

    void OnGUI()
    {
        if (!abierta) return;
        if (paginaIlustrada != null) { LecturaInteractuable.DibujarPagina(paginaIlustrada); return; }

        PrepararEstilos();
        Color anterior = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.82f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        float ancho = Mathf.Min(Screen.width * 0.82f, 1240f);
        float alto = Mathf.Min(Screen.height * 0.78f, 760f);
        Rect pagina = new Rect((Screen.width - ancho) * 0.5f, (Screen.height - alto) * 0.5f, ancho, alto);
        GUI.color = new Color(0.2f, 0.16f, 0.11f, 0.96f);
        GUI.DrawTexture(new Rect(pagina.x - 8f, pagina.y - 8f, pagina.width + 16f, pagina.height + 16f), Texture2D.whiteTexture);
        GUI.color = new Color(0.83f, 0.77f, 0.64f, 1f);
        GUI.DrawTexture(pagina, Texture2D.whiteTexture);

        float margen = Mathf.Max(30f, ancho * 0.09f);
        float contenidoAncho = ancho - margen * 2f;
        float tituloAlto = Mathf.Clamp(alto * 0.13f, 42f, 76f);
        GUI.Label(new Rect(pagina.x + margen, pagina.y + alto * 0.12f, contenidoAncho, tituloAlto),
            "BITÁCORA DEL FARERO", estiloTitulo);
        GUI.color = new Color(0.36f, 0.29f, 0.2f, 1f);
        GUI.DrawTexture(new Rect(pagina.x + margen, pagina.y + alto * 0.27f, contenidoAncho, 2f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        float textoAlto = alto * 0.45f;
        GUI.Label(new Rect(pagina.x + margen, pagina.y + alto * 0.34f, contenidoAncho, textoAlto),
            TextoPista, estiloTexto);
        GUI.Label(new Rect(pagina.x + margen, pagina.y + alto * 0.83f, contenidoAncho, 36f),
            "Pulsa E o ESC para cerrar", estiloCierre);
        GUI.color = anterior;
    }

    static void PrepararEstilos()
    {
        if (estiloTitulo == null)
        {
            estiloTitulo = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Screen.height / 24, 24, 42)
            };
            estiloTitulo.normal.textColor = new Color(0.22f, 0.17f, 0.12f);
        }

        if (estiloTexto == null)
        {
            estiloTexto = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = Mathf.Clamp(Screen.height / 28, 22, 38)
            };
            estiloTexto.normal.textColor = new Color(0.18f, 0.15f, 0.12f);
        }

        if (estiloCierre == null)
        {
            estiloCierre = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 48, 14, 22)
            };
            estiloCierre.normal.textColor = new Color(0.34f, 0.29f, 0.22f);
        }

    }
}
