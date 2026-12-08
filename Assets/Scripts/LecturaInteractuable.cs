using UnityEngine;

/// <summary>
/// Pista que se lee con E (la nota clavada en la roca, el mapa de la mesa): muestra una imagen a pantalla completa sobre fondo oscuro
/// y se cierra con E / Esc igual que la bitacora (JugadorControl cierra la interfaz modal). Si el objeto no tiene collider se crea
/// un trigger del tamano de su renderer para que se pueda mirar y pulsar E.
/// </summary>
[DisallowMultipleComponent]
public class LecturaInteractuable : MonoBehaviour, IInteractuable, IInteractuableConTexto
{
    public Texture2D imagen;
    [Tooltip("Pagina que sustituye a la imagen en la fase inversa (niebla cerrada)")] public Texture2D imagenInversa;
    public string textoInteraccion = "Pulsa E para leer";
    [Tooltip("Margen (en metros) que se agranda el trigger respecto al objeto")] public float margen = 1.15f;

    static GUIStyle estiloCierre;
    bool abierta;
    JugadorControl jugador;

    public string TextoInteraccion => textoInteraccion;

    /// <summary>Se lanza al cerrar una hoja que se estaba leyendo.</summary>
    public static event System.Action<LecturaInteractuable, JugadorControl> AlCerrar;

    void Awake()
    {
        if (GetComponent<Collider>() != null) return;
        var rend = GetComponentInChildren<Renderer>(true);
        if (rend == null) return;
        Bounds b = rend.bounds;
        var caja = gameObject.AddComponent<BoxCollider>();
        caja.center = transform.InverseTransformPoint(b.center);
        Vector3 s = transform.InverseTransformVector(b.size);
        caja.size = new Vector3(Mathf.Max(0.3f, Mathf.Abs(s.x) * margen), Mathf.Max(0.3f, Mathf.Abs(s.y) * margen), Mathf.Max(0.3f, Mathf.Abs(s.z) * margen));   // minimo 30 cm: las hojas son casi planas
        caja.isTrigger = true;
    }

    void Update()
    {
        if (!abierta || jugador == null || jugador.InterfazModal) return;
        var quien = jugador;
        abierta = false;
        jugador = null;
        AlCerrar?.Invoke(this, quien);
    }

    /// <summary>Cambia la hoja (en 3D y en la lectura) por la version "al reves" de la fase 2.</summary>
    public void ActivarInversa()
    {
        if (imagenInversa == null) return;
        imagen = imagenInversa;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            var m = r.material;                       // copia propia: no cambia el asset
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", imagenInversa);
            if (m.HasProperty("_MainTex")) m.mainTexture = imagenInversa;
        }
    }

    public void Interactuar(JugadorControl quien)
    {
        if (abierta || quien == null || imagen == null) return;
        jugador = quien;
        abierta = true;
        jugador.MostrarInterfazModal();
        PensamientosGeorge.Leido(name);
    }

    void OnGUI()
    {
        if (abierta && imagen != null) DibujarPagina(imagen);
    }

    /// <summary>Fondo oscuro + la hoja (con su borde roto y agujeros: la imagen lleva canal alfa) centrada, y la ayuda para cerrar. La usa tambien la bitacora.</summary>
    public static void DibujarPagina(Texture2D img)
    {
        Color anterior = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.85f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);

        float alto = Screen.height * 0.88f;
        float ancho = alto * img.width / img.height;
        if (ancho > Screen.width * 0.94f) { ancho = Screen.width * 0.94f; alto = ancho * img.height / img.width; }
        Rect r = new Rect((Screen.width - ancho) * 0.5f, (Screen.height - alto) * 0.5f - Screen.height * 0.02f, ancho, alto);
        GUI.color = Color.white;
        GUI.DrawTexture(r, img, ScaleMode.StretchToFill, true);

        if (estiloCierre == null)
        {
            estiloCierre = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp(Screen.height / 45, 16, 26) };
            estiloCierre.normal.textColor = new Color(0.8f, 0.75f, 0.65f);
        }
        GUI.Label(new Rect(0f, r.yMax + 10f, Screen.width, 30f), "Pulsa E o ESC para cerrar", estiloCierre);
        GUI.color = anterior;
    }
}
