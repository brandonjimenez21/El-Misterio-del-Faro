using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class PuzzleCandadoCombinacion : MonoBehaviour, IInteractuable, IInteractuableConTexto
{
    const string RaizPuzzle = "Puzle1_Muelle";
    const string NombreCandado = "Candado_Cuerpo";
    const int CantidadRuedas = 4;
    const float GradosPorDigito = 36f;
    const float EscalaVista = 3.2f;
    const float DistanciaVista = 1.45f;

    static readonly int[] Combinacion = { 2, 0, 0, 4 };
    static readonly string[] NombresRuedas =
    {
        "Candado_Rueda_1",
        "Candado_Rueda_2",
        "Candado_Rueda_3",
        "Candado_Rueda_4"
    };

    static GUIStyle estiloTitulo;
    static GUIStyle estiloInstrucciones;
    static GUIStyle estiloDigito;
    static GUIStyle estiloBoton;
    static GUIStyle estiloEstado;
    static GUIStyle estiloCerrar;

    readonly Transform[] ruedas = new Transform[CantidadRuedas];
    readonly Quaternion[] rotacionesIniciales = new Quaternion[CantidadRuedas];
    readonly int[] digitos = new int[CantidadRuedas];

    Transform padreOriginal;
    Transform camara;
    JugadorControl jugador;
    Vector3 posicionOriginal;
    Vector3 escalaOriginal;
    Quaternion rotacionOriginal;
    Quaternion rotacionMundialOriginal;
    int indiceHermanoOriginal;
    Light luzInspeccion;
    AudioClip sonidoRueda;
    AudioClip sonidoDesbloqueo;
    AudioClip sonidoAbrirPuerta;
    AudioClip sonidoCerrarPuerta;
    bool configurado;
    bool vistaAbierta;
    bool transicionActiva;
    float alfaFundido;
    Vector3 posicionMundialOriginal;
    public bool Resuelto { get; private set; }
    string mensajeEstado;
    int nivelPista;
    static readonly string[] Pistas =
    {
        "Pista 1/3: fíjate en las cifras que aparecen en el texto de la bitácora, en el orden en que las lees.",
        "Pista 2/3: hay tres datos: «dos horas», «las cero horas» (00) y «cuatro horas».",
        "Pista 3/3: escríbelos en orden: 2, 00 y 4. La clave es 2-0-0-4."
    };
    void SiguientePista() { nivelPista = Mathf.Min(Pistas.Length, nivelPista + 1); }

    public string TextoInteraccion => Resuelto ? "Candado abierto" : "Pulsa E para examinar el candado";

    public static void ConfigurarEnEscena(
        AudioClip audioRueda,
        AudioClip audioDesbloqueo,
        AudioClip audioPuertaAbriendo,
        AudioClip audioPuertaCerrando)
    {
        GameObject raiz = GameObject.Find(RaizPuzzle);
        if (raiz == null)
        {
            Debug.LogError($"[Puzzle 1] No se encontro {RaizPuzzle} en la escena.");
            return;
        }

        Transform cuerpo = BuscarHijo(raiz.transform, NombreCandado);
        if (cuerpo == null)
        {
            Debug.LogError($"[Puzzle 1] No se encontro {NombreCandado} bajo {RaizPuzzle}.", raiz);
            return;
        }

        PuzzleCandadoCombinacion puzzle = cuerpo.GetComponent<PuzzleCandadoCombinacion>();
        if (puzzle == null) puzzle = cuerpo.gameObject.AddComponent<PuzzleCandadoCombinacion>();
        puzzle.ConfigurarRuedas();
        puzzle.ConfigurarSonidos(audioRueda, audioDesbloqueo, audioPuertaAbriendo, audioPuertaCerrando);
    }

    void ConfigurarSonidos(AudioClip audioRueda, AudioClip audioDesbloqueo, AudioClip audioPuertaAbriendo, AudioClip audioPuertaCerrando)
    {
        sonidoRueda = audioRueda;
        sonidoDesbloqueo = audioDesbloqueo;
        sonidoAbrirPuerta = audioPuertaAbriendo;
        sonidoCerrarPuerta = audioPuertaCerrando;

        if (sonidoRueda == null || sonidoDesbloqueo == null || sonidoAbrirPuerta == null || sonidoCerrarPuerta == null)
            Debug.LogWarning("[Puzzle 1] Falta asignar uno o mas sonidos del candado o de la puerta.", this);
    }

    void Awake()
    {
        if (GetComponent<Collider>() != null) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            Debug.LogError($"[Puzzle 1] {NombreCandado} no tiene renderers para crear su collider.", this);
            return;
        }

        bool hayLimites = false;
        Bounds limites = default;
        foreach (Renderer render in renderers)
        {
            Bounds localesRender = render.localBounds;
            Vector3 centro = localesRender.center;
            Vector3 ext = localesRender.extents;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 esquina = centro + Vector3.Scale(ext, new Vector3(x, y, z));
                Vector3 punto = transform.InverseTransformPoint(render.transform.TransformPoint(esquina));
                if (!hayLimites)
                {
                    limites = new Bounds(punto, Vector3.zero);
                    hayLimites = true;
                }
                else limites.Encapsulate(punto);
            }
        }

        if (!hayLimites) return;
        BoxCollider colision = gameObject.AddComponent<BoxCollider>();
        colision.center = limites.center;
        colision.size = limites.size * 1.1f;
        colision.isTrigger = true;
    }

    void ConfigurarRuedas()
    {
        configurado = true;
        for (int i = 0; i < CantidadRuedas; i++)
        {
            ruedas[i] = BuscarHijo(transform, NombresRuedas[i]);
            if (ruedas[i] == null)
            {
                configurado = false;
                Debug.LogError($"[Puzzle 1] No se encontro {NombresRuedas[i]} dentro de {NombreCandado}.", this);
                continue;
            }

            rotacionesIniciales[i] = ruedas[i].localRotation;
        }
    }

    void Update()
    {
        if (!vistaAbierta) return;
        if (jugador == null || !jugador.InterfazModal)
        {
            CerrarVista();
            return;
        }

        if (Resuelto) return;
        Keyboard teclado = Keyboard.current;
        if (teclado == null) return;

        if (teclado.leftArrowKey.wasPressedThisFrame || teclado.aKey.wasPressedThisFrame)
            MoverSeleccion(-1);
        if (teclado.rightArrowKey.wasPressedThisFrame || teclado.dKey.wasPressedThisFrame)
            MoverSeleccion(1);
        if (teclado.upArrowKey.wasPressedThisFrame || teclado.wKey.wasPressedThisFrame)
            CambiarDigito(indiceSeleccionado, 1);
        if (teclado.downArrowKey.wasPressedThisFrame || teclado.sKey.wasPressedThisFrame)
            CambiarDigito(indiceSeleccionado, -1);
        if (teclado.hKey.wasPressedThisFrame) SiguientePista();
        if (teclado.enterKey.wasPressedThisFrame || teclado.numpadEnterKey.wasPressedThisFrame)
            ComprobarCombinacion();
    }

    int indiceSeleccionado;

    public void Interactuar(JugadorControl quien)
    {
        if (!configurado || Resuelto || vistaAbierta || quien == null) return;
        if (!PensamientosGeorge.PermitirCandado()) return;

        Camera camaraJugador = quien.GetComponentInChildren<Camera>();
        if (camaraJugador == null) camaraJugador = Camera.main;
        if (camaraJugador == null)
        {
            Debug.LogError("[Puzzle 1] No se encontro una camara para centrar el candado.", this);
            return;
        }

        jugador = quien;
        camara = camaraJugador.transform;
        IniciarVista();
    }

    void IniciarVista()
    {
        padreOriginal = transform.parent;
        posicionOriginal = transform.localPosition;
        rotacionOriginal = transform.localRotation;
        escalaOriginal = transform.localScale;
        indiceHermanoOriginal = transform.GetSiblingIndex();
        rotacionMundialOriginal = transform.rotation;
        posicionMundialOriginal = transform.position;

        transform.SetParent(camara, false);
        transform.position = camara.position + camara.forward * DistanciaVista;
        transform.rotation = rotacionMundialOriginal;
        transform.localScale = escalaOriginal * EscalaVista;

        CrearLuzInspeccion();
        mensajeEstado = string.Empty;
        indiceSeleccionado = 0;
        vistaAbierta = true;
        jugador.MostrarInterfazModal();
    }

    void CrearLuzInspeccion()
    {
        GameObject objetoLuz = new GameObject("Luz_Inspeccion_Candado");
        objetoLuz.transform.SetParent(camara, false);
        objetoLuz.transform.localPosition = new Vector3(0f, 0.15f, 0.2f);
        luzInspeccion = objetoLuz.AddComponent<Light>();
        luzInspeccion.type = LightType.Point;
        luzInspeccion.color = new Color(1f, 0.82f, 0.62f);
        luzInspeccion.intensity = 2.2f;
        luzInspeccion.range = 4f;
        luzInspeccion.shadows = LightShadows.None;
    }

    void CerrarVista()
    {
        if (luzInspeccion != null)
        {
            Destroy(luzInspeccion.gameObject);
            luzInspeccion = null;
        }

        transform.SetParent(padreOriginal, false);
        transform.localPosition = posicionOriginal;
        transform.localRotation = rotacionOriginal;
        transform.localScale = escalaOriginal;
        if (padreOriginal != null)
            transform.SetSiblingIndex(indiceHermanoOriginal);
        Physics.SyncTransforms();

        vistaAbierta = false;
        jugador = null;
        camara = null;
    }

    void MoverSeleccion(int cantidad)
    {
        indiceSeleccionado = (indiceSeleccionado + cantidad + CantidadRuedas) % CantidadRuedas;
    }

    void CambiarDigito(int indice, int cantidad)
    {
        digitos[indice] = (digitos[indice] + cantidad + 10) % 10;
        if (ruedas[indice] != null)
            ruedas[indice].localRotation = rotacionesIniciales[indice] *
                Quaternion.AngleAxis(digitos[indice] * GradosPorDigito, Vector3.right);
        if (sonidoRueda != null && camara != null)
            AudioSource.PlayClipAtPoint(sonidoRueda, camara.position, 0.45f);
        mensajeEstado = string.Empty;
    }

    void ComprobarCombinacion()
    {
        for (int i = 0; i < CantidadRuedas; i++)
        {
            if (digitos[i] == Combinacion[i]) continue;

            mensajeEstado = "La combinación no coincide. Inténtalo otra vez.";
            return;
        }

        Resuelto = true;
        mensajeEstado = "CANDADO DESBLOQUEADO";
        Debug.Log("[Puzzle 1] Combinacion correcta: candado desbloqueado.", this);
        StartCoroutine(TransicionEntrada());
    }

    IEnumerator TransicionEntrada()
    {
        JugadorControl jugadorEntrada = jugador;
        Transform camaraEntrada = camara;
        GameObject objetoPuerta = GameObject.Find("Puerta_Principal_Pivote");
        PuertaInteractuable puerta = objetoPuerta != null
            ? objetoPuerta.GetComponent<PuertaInteractuable>()
            : null;

        if (jugadorEntrada == null || camaraEntrada == null || puerta == null)
        {
            Debug.LogError("[Puzzle 1] No se pudo iniciar la entrada: falta el jugador, la camara o la puerta principal.", this);
            Resuelto = false;
            mensajeEstado = "No se pudo iniciar la transición.";
            yield break;
        }

        Vector3 direccionEntrada = Vector3.ProjectOnPlane(camaraEntrada.forward, Vector3.up).normalized;
        Vector3 haciaCandado = Vector3.ProjectOnPlane(posicionMundialOriginal - jugadorEntrada.transform.position, Vector3.up);
        float distanciaCandado = Vector3.Dot(haciaCandado, direccionEntrada);
        if (direccionEntrada.sqrMagnitude < 0.001f || distanciaCandado <= 0.1f)
        {
            Debug.LogError("[Puzzle 1] No se pudo determinar la direccion para entrar por la puerta.", this);
            Resuelto = false;
            mensajeEstado = "No se pudo determinar la entrada.";
            yield break;
        }

        Vector3 destinoInterior = jugadorEntrada.transform.position + direccionEntrada * (distanciaCandado + 1.35f);
        transicionActiva = true;
        alfaFundido = 0f;
        yield return EsperarTiempoReal(0.35f);
        yield return Fundir(0f, 1f, 0.45f);

        CerrarVista();
        // la pantalla esta en negro: los sonidos se encadenan sin esperar a que termine cada audio entero
        ReproducirDesde(sonidoDesbloqueo, posicionMundialOriginal, InicioUtilDesbloqueo);
        yield return EsperarTiempoReal(sonidoDesbloqueo != null ? EsperaDesbloqueo : 0f);

        puerta.Abrir();
        Reproducir(sonidoAbrirPuerta, puerta.transform.position, 1f);
        yield return EsperarTiempoReal(EsperaAbrir);

        jugadorEntrada.Teletransportar(destinoInterior, direccionEntrada);
        puerta.Cerrar();
        Reproducir(sonidoCerrarPuerta, puerta.transform.position, 1f);
        yield return EsperarTiempoReal(EsperaCerrar);          // el portazo termina mientras se aclara la pantalla

        yield return Fundir(1f, 0f, 0.55f);
        transicionActiva = false;
        jugadorEntrada.CerrarInterfazModal();
    }

    IEnumerator Fundir(float desde, float hasta, float duracion)
    {
        float transcurrido = 0f;
        while (transcurrido < duracion)
        {
            transcurrido += Time.unscaledDeltaTime;
            alfaFundido = Mathf.Lerp(desde, hasta, Mathf.Clamp01(transcurrido / duracion));
            yield return null;
        }
        alfaFundido = hasta;
    }

    static IEnumerator EsperarTiempoReal(float duracion)
    {
        float transcurrido = 0f;
        while (transcurrido < duracion)
        {
            transcurrido += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    // tiempos de la entrada en negro (segundos). El audio del candado dura 6 s pero empieza con 2.2 s casi mudos y el chasquido llega a los 3.7 s.
    const float InicioUtilDesbloqueo = 2.2f, EsperaDesbloqueo = 1.7f, EsperaAbrir = 1.1f, EsperaCerrar = 0.6f;

    static void Reproducir(AudioClip clip, Vector3 posicion, float volumen)
    {
        if (clip != null) AudioSource.PlayClipAtPoint(clip, posicion, volumen);
    }

    static void ReproducirDesde(AudioClip clip, Vector3 posicion, float segundo)
    {
        if (clip == null) return;
        var objeto = new GameObject("SFX_Desbloqueo_Candado");
        objeto.transform.position = posicion;
        var fuente = objeto.AddComponent<AudioSource>();
        fuente.clip = clip;
        fuente.spatialBlend = 1f;
        fuente.time = Mathf.Clamp(segundo, 0f, Mathf.Max(0f, clip.length - 0.1f));
        fuente.Play();
        Destroy(objeto, clip.length - fuente.time + 0.2f);
    }

    void OnGUI()
    {
        Color colorAnterior = GUI.color;
        if (vistaAbierta)
        {
            PrepararEstilos();
            GUI.color = new Color(0.015f, 0.012f, 0.01f, 0.7f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(0f, Screen.height * 0.055f, Screen.width, 48f),
                "CANDADO ANTIGUO", estiloTitulo);
            GUI.Label(new Rect(Screen.width * 0.12f, Screen.height * 0.12f, Screen.width * 0.76f, 38f),
                "A/D o ←/→ elige un disco  |  W/S o ↑/↓ cambia el número  |  H pista", estiloInstrucciones);

            if (!Resuelto)
            {
                DibujarControles();
                var botonPista = new Rect(Screen.width * 0.5f - 80f, Screen.height * 0.79f, 160f, 36f);
                if (DibujarBoton(botonPista, nivelPista < Pistas.Length ? "Pista (H)" : "Sin más pistas", false)) SiguientePista();
                if (nivelPista > 0)
                    GUI.Label(new Rect(Screen.width * 0.12f, Screen.height * 0.84f, Screen.width * 0.76f, 60f), Pistas[nivelPista - 1], estiloInstrucciones);
            }

            if (!string.IsNullOrEmpty(mensajeEstado))
            {
                float estadoY = Resuelto ? Screen.height * 0.82f : Screen.height * 0.9f;
                GUI.Label(new Rect(0f, estadoY, Screen.width, 38f), mensajeEstado, estiloEstado);
            }

            GUI.Label(new Rect(0f, Screen.height * 0.95f, Screen.width, 28f),
                "Pulsa E o ESC para volver", estiloCerrar);
        }

        if (transicionActiva)
        {
            GUI.color = new Color(0f, 0f, 0f, alfaFundido);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        GUI.color = colorAnterior;
    }

    void DibujarControles()
    {
        float anchoDigito = Mathf.Clamp(Screen.width * 0.075f, 66f, 92f);
        float espacio = Mathf.Clamp(Screen.width * 0.018f, 14f, 28f);
        float anchoTotal = CantidadRuedas * anchoDigito + (CantidadRuedas - 1) * espacio;
        float xInicial = (Screen.width - anchoTotal) * 0.5f;
        float yCentro = Mathf.Clamp(Screen.height * 0.61f, 245f, 650f);

        for (int i = 0; i < CantidadRuedas; i++)
        {
            float x = xInicial + i * (anchoDigito + espacio);
            Rect subir = new Rect(x + anchoDigito * 0.25f, yCentro - 46f, anchoDigito * 0.5f, 38f);
            Rect casilla = new Rect(x, yCentro, anchoDigito, 68f);
            Rect bajar = new Rect(x + anchoDigito * 0.25f, yCentro + 70f, anchoDigito * 0.5f, 38f);
            bool seleccionado = i == indiceSeleccionado;

            if (DibujarBoton(subir, "▲", seleccionado))
            {
                indiceSeleccionado = i;
                CambiarDigito(i, 1);
            }

            GUI.color = seleccionado ? new Color(0.76f, 0.52f, 0.22f, 0.96f) : new Color(0.16f, 0.13f, 0.1f, 0.94f);
            GUI.DrawTexture(casilla, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(casilla, digitos[i].ToString(), estiloDigito);
            if (Event.current.type == EventType.MouseDown && casilla.Contains(Event.current.mousePosition))
            {
                indiceSeleccionado = i;
                Event.current.Use();
            }

            if (DibujarBoton(bajar, "▼", seleccionado))
            {
                indiceSeleccionado = i;
                CambiarDigito(i, -1);
            }
        }

        Rect comprobar = new Rect(Screen.width * 0.5f - 150f, Screen.height * 0.83f, 300f, 52f);
        if (DibujarBoton(comprobar, "COMPROBAR CÓDIGO", false))
            ComprobarCombinacion();
    }

    static bool DibujarBoton(Rect rect, string texto, bool seleccionado)
    {
        Color colorAnterior = GUI.color;
        GUI.color = seleccionado ? new Color(0.48f, 0.32f, 0.16f, 0.96f) : new Color(0.22f, 0.18f, 0.14f, 0.94f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(rect, texto, estiloBoton);
        bool pulsado = Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition);
        if (pulsado) Event.current.Use();
        GUI.color = colorAnterior;
        return pulsado;
    }

    static void PrepararEstilos()
    {
        if (estiloTitulo == null)
        {
            estiloTitulo = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Screen.height / 25, 26, 42)
            };
            estiloTitulo.normal.textColor = new Color(0.9f, 0.8f, 0.63f);
        }

        if (estiloInstrucciones == null)
        {
            estiloInstrucciones = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 52, 14, 22)
            };
            estiloInstrucciones.normal.textColor = new Color(0.8f, 0.76f, 0.68f);
        }

        if (estiloDigito == null)
        {
            estiloDigito = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Screen.height / 13, 34, 58)
            };
            estiloDigito.normal.textColor = new Color(0.96f, 0.88f, 0.72f);
        }

        if (estiloBoton == null)
        {
            estiloBoton = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Screen.height / 48, 15, 23)
            };
            estiloBoton.normal.textColor = new Color(0.95f, 0.88f, 0.74f);
        }

        if (estiloEstado == null)
        {
            estiloEstado = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Screen.height / 42, 17, 26)
            };
            estiloEstado.normal.textColor = new Color(0.92f, 0.78f, 0.51f);
        }

        if (estiloCerrar == null)
        {
            estiloCerrar = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.height / 58, 13, 19)
            };
            estiloCerrar.normal.textColor = new Color(0.78f, 0.74f, 0.67f);
        }
    }

    static Transform BuscarHijo(Transform raiz, string nombre)
    {
        foreach (Transform hijo in raiz.GetComponentsInChildren<Transform>(true))
            if (hijo.name == nombre)
                return hijo;
        return null;
    }
}
