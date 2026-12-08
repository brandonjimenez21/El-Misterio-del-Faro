using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>Lo que el jugador puede agarrar/usar con E (puzles): cualquier componente del objeto o de sus padres que lo implemente.</summary>
public interface IInteractuable
{
    void Interactuar(JugadorControl jugador);
}

public interface IInteractuableConTexto
{
    string TextoInteraccion { get; }
}

/// <summary>
/// Jugador en primera persona (proyecto con el Input System nuevo): mirar con raton o mando, andar y correr, cabeceo al caminar,
/// brazos del protagonista con la linterna (animaciones de Alejandro: Idle / Marcha / Agarrar / Sostener objeto), pasos segun el suelo
/// y limite del agua (no se mete mas alla de "profundidadMax" bajo el nivel del mar).
///   WASD / stick izq. = mover   Raton / stick der. = mirar   Shift = correr   E = interactuar   F = linterna   Esc = soltar el raton
/// Jerarquia que arma Faro > Importar > Jugador y colisiones:  Jugador (CharacterController) > Cabeza > Main Camera > Brazos (modelo con Animator).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class JugadorControl : MonoBehaviour
{
    const float MargenOclusionInteraccion = 0.3f;

    readonly RaycastHit[] impactosInteraccion = new RaycastHit[64];

    [Header("Referencias")]
    public Transform cabeza;
    public Animator brazos;
    public Light luzLinterna;
    [Tooltip("Cristal y llama de la linterna: su emision se apaga con la luz")] public Renderer[] emisivosLinterna;
    public AudioSource fuentePasos;
    public AudioSource fuenteLinterna;
    public Transform oceano;

    [Header("Movimiento")]
    public float velCaminar = 2.3f;
    public float velCorrer = 4.0f;
    public float aceleracion = 14f;
    public float gravedad = -20f;
    [Tooltip("Metros bajo el nivel del mar a los que se le deja llegar (vadear la orilla)")] public float profundidadMax = 0.5f;

    [Header("Resistencia")]
    [Tooltip("Segundos corriendo hasta quedar sin aliento")] public float duracionCarrera = 15f;
    [Tooltip("Segundos andando/parado para recuperarla entera")] public float tiempoRecarga = 10f;
    [Tooltip("Tras agotarse, no puede volver a correr hasta recuperar esta fraccion")] [Range(0f, 1f)] public float umbralRecuperar = 0.35f;
    [Tooltip("Barra de resistencia: solo aparece desde que se agota hasta que se recupera del todo")] public bool mostrarBarra = true;
    public AudioClip sonidoJadeo;
    public AudioSource fuenteJadeo;

    [Header("Mirada")]
    public float sensibilidadRaton = 0.085f;          // grados por pixel
    public float sensibilidadMando = 130f;            // grados por segundo
    public float limiteVertical = 82f;

    [Header("Cabeceo al caminar")]
    public float cabeceoAltura = 0.032f;
    public float cabeceoLado = 0.018f;
    public float pasoMetros = 0.78f;                  // metros por paso

    [Header("Linterna y pasos")]
    public bool linternaEncendida = true;
    public AudioClip pasosMadera, pasosGrava, pasosEscalera;
    [Range(0f, 1f)] public float volumenPasos = 0.5f;

    [Header("Puzzle 1 y transicion")]
    public AudioClip sonidoRuedaCandado;
    public AudioClip sonidoDesbloqueoCandado;
    public AudioClip sonidoPuertaAbriendo;
    public AudioClip sonidoPuertaCerrando;

    [Header("Interaccion")]
    public float alcance = 2.6f;
    public UnityEvent alAgarrar;

    public Vector3 Velocidad { get; private set; }
    public bool Corriendo { get; private set; }
    public float Nivel { get; private set; }
    /// <summary>1 = descansado, 0 = sin aliento</summary>
    public float Resistencia { get; private set; } = 1f;
    public bool SinAliento { get; private set; }
    public bool InterfazModal => interfazModal;
    public bool EnEscena { get; set; }

    CharacterController cc;
    bool barraActiva;
    float barraAlfa;
    float yaw, pitch, velY, fase, velAnim = 1f, velHoriz;
    Vector3 cabezaBase;
    Vector3 velXZ;
    bool cursorLibre;
    bool interfazModal;
    float[] intensidadesEmision;
    Color[] coloresEmision;
    float intensidadLuz;
    static readonly int idVelocidad = Animator.StringToHash("Velocidad");
    static readonly int idVelAnim = Animator.StringToHash("VelAnim");
    static readonly int idObjeto = Animator.StringToHash("Objeto");
    static readonly int idAgarrar = Animator.StringToHash("Agarrar");
    static readonly int idEmision = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock bloque;
    AudioClip pasosActual;
    IInteractuable interactuableMirado;
    GUIStyle estiloPrompt;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        if (cabeza != null) cabezaBase = cabeza.localPosition;
        if (luzLinterna != null) intensidadLuz = luzLinterna.intensity;
        bloque = new MaterialPropertyBlock();
        if (emisivosLinterna != null)
        {
            coloresEmision = new Color[emisivosLinterna.Length];
            for (int i = 0; i < emisivosLinterna.Length; i++)
                if (emisivosLinterna[i] != null && emisivosLinterna[i].sharedMaterial != null)
                    coloresEmision[i] = emisivosLinterna[i].sharedMaterial.GetColor(idEmision);
        }
    }

    void Start()
    {
        yaw = transform.eulerAngles.y;
        ultimoSeguro = transform.position;
        if (oceano == null) { var o = GameObject.Find("Oceano"); if (o != null) oceano = o.transform; }
        Nivel = oceano != null ? oceano.position.y : -0.3f;
        BloquearCursor(true);
        AplicarLinterna();
        PuertasFaro.ConfigurarPuertas();
        BitacoraInteractuable.ConfigurarEnEscena();
        PuzzleCandadoCombinacion.ConfigurarEnEscena(
            sonidoRuedaCandado,
            sonidoDesbloqueoCandado,
            sonidoPuertaAbriendo,
            sonidoPuertaCerrando);
    }

    void BloquearCursor(bool si)
    {
        cursorLibre = !si;
        Cursor.lockState = si ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !si;
    }

    /// <summary>Verdadero durante un plano de camara (CamaraCinematica): el jugador no se mueve ni mira, pero la gravedad sigue</summary>
    [System.NonSerialized] public bool controlBloqueado;

    void Update()
    {
        var kb = Keyboard.current; var rat = Mouse.current; var pad = Gamepad.current;
        if (controlBloqueado)
        {
            velXZ = Vector3.zero; velHoriz = 0f;
            if (fuentePasos != null && fuentePasos.isPlaying) fuentePasos.Pause();
            if (cc.enabled) { if (cc.isGrounded && velY < 0f) velY = -2f; velY += gravedad * Time.deltaTime; cc.Move(Vector3.up * velY * Time.deltaTime); }
            return;
        }
        if (interfazModal)
        {
            if (EnEscena) return;                 // una escena en curso no se salta con E ni con Esc
            if ((kb != null && (kb.eKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                || (pad != null && pad.buttonEast.wasPressedThisFrame))
                CerrarInterfazModal();
            return;
        }

        if (kb != null && kb.escapeKey.wasPressedThisFrame) BloquearCursor(cursorLibre);          // alterna
        if (cursorLibre && rat != null && rat.leftButton.wasPressedThisFrame) BloquearCursor(true);
        float dt = Time.deltaTime;

        // ---- mirar
        if (!cursorLibre)
        {
            Vector2 mirada = Vector2.zero;
            if (rat != null) mirada += rat.delta.ReadValue() * sensibilidadRaton;
            if (pad != null) mirada += pad.rightStick.ReadValue() * sensibilidadMando * dt;
            yaw += mirada.x;
            pitch = Mathf.Clamp(pitch - mirada.y, -limiteVertical, limiteVertical);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cabeza != null) cabeza.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        // ---- mover
        Vector2 mov = Vector2.zero;
        if (kb != null && !cursorLibre)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mov.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mov.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mov.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mov.x -= 1f;
        }
        if (pad != null) mov += pad.leftStick.ReadValue();
        mov = Vector2.ClampMagnitude(mov, 1f);
        bool quiereCorrer = mov.y > 0.1f && ((kb != null && kb.leftShiftKey.isPressed) || (pad != null && pad.leftStickButton.isPressed));
        if (SinAliento && Resistencia >= umbralRecuperar) SinAliento = false;
        Corriendo = quiereCorrer && !SinAliento;
        if (Corriendo)
        {
            Resistencia -= dt / Mathf.Max(0.1f, duracionCarrera);
            if (Resistencia <= 0f)
            {
                Resistencia = 0f; SinAliento = true; Corriendo = false;
                if (fuenteJadeo != null && sonidoJadeo != null) fuenteJadeo.PlayOneShot(sonidoJadeo, 0.8f);
            }
        }
        else Resistencia = Mathf.Min(1f, Resistencia + dt / Mathf.Max(0.1f, tiempoRecarga) * (SinAliento ? 0.8f : 1f));
        if (SinAliento) barraActiva = true; else if (Resistencia >= 0.999f) barraActiva = false;
        barraAlfa = Mathf.MoveTowards(barraAlfa, barraActiva ? 1f : 0f, dt * 3f);
        Vector3 deseada = (transform.right * mov.x + transform.forward * mov.y) * (Corriendo ? velCorrer : velCaminar);
        velXZ = Vector3.MoveTowards(velXZ, deseada, aceleracion * dt);

        Vector3 paso = velXZ * dt;
        if (paso.sqrMagnitude > 1e-8f && !HaySuelo(transform.position + paso)) { velXZ = Vector3.zero; paso = Vector3.zero; }

        if (cc.isGrounded && velY < 0f) velY = -2f;
        velY += gravedad * dt;
        bool pisaba = cc.isGrounded;
        cc.Move(paso + Vector3.up * velY * dt);
        PegarAlSuelo(pisaba);

        // red de seguridad: si por cualquier hueco acaba bajo el mar (o cayendo), vuelve al ultimo sitio seguro en tierra
        if (cc.isGrounded && transform.position.y > Nivel + 0.1f && Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, 1.2f, ~0, QueryTriggerInteraction.Ignore))
        {
            segundosSeguro -= dt;
            if (segundosSeguro <= 0f) { ultimoSeguro = transform.position; segundosSeguro = 0.5f; }
        }
        if (transform.position.y < Nivel - 2.5f)
        {
            cc.enabled = false;
            transform.position = ultimoSeguro + Vector3.up * 0.1f;
            cc.enabled = true;
            velY = 0f; velXZ = Vector3.zero;
            TensionJugador.Pulso(0.35f);
        }
        Velocidad = new Vector3(velXZ.x, velY, velXZ.z);
        velHoriz = velXZ.magnitude;

        // ---- cabeceo, brazos y pasos
        float ritmo = velHoriz / Mathf.Max(0.1f, pasoMetros);          // pasos por segundo
        fase += ritmo * dt * Mathf.PI;                                 // un paso = medio ciclo
        if (cabeza != null)
        {
            float a = Mathf.Clamp01(velHoriz / velCaminar);
            cabeza.localPosition = cabezaBase + new Vector3(Mathf.Cos(fase) * cabeceoLado * a, Mathf.Abs(Mathf.Sin(fase)) * cabeceoAltura * a - cabeceoAltura * 0.5f * a, 0f);
        }
        if (brazos != null)
        {
            brazos.SetFloat(idVelocidad, velHoriz, 0.1f, dt);
            float intensidadCarrera = Mathf.InverseLerp(velCaminar, velCorrer, velHoriz);
            float objetivo = Mathf.Lerp(1.0f, 2.7f, intensidadCarrera);
            velAnim = Mathf.MoveTowards(velAnim, objetivo, 4f * dt);
            brazos.SetFloat(idVelAnim, velAnim);
        }
        ActualizarPasos();
        interactuableMirado = BuscarInteractuableMirado();

        // ---- acciones
        if (kb != null && !cursorLibre)
        {
            if (kb.fKey.wasPressedThisFrame) AlternarFarol();
            if (kb.eKey.wasPressedThisFrame) Agarrar();
        }
        if (pad != null && pad.buttonWest.wasPressedThisFrame) Agarrar();
    }

    /// <summary>Al bajar escalones o rampas el CharacterController se queda en el aire un instante (los pasos se cortaban y se bajaba a
    /// saltitos): si estaba pisando y hay suelo justo debajo, lo baja hasta el.</summary>
    void PegarAlSuelo(bool pisaba)
    {
        if (!pisaba || cc.isGrounded || velY > 0f) return;
        int capas = ~((1 << 2) | (1 << gameObject.layer));
        if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, 0.2f + cc.stepOffset + 0.1f, capas, QueryTriggerInteraction.Ignore)
            || Physics.SphereCast(transform.position + Vector3.up * (cc.radius + 0.1f), cc.radius * 0.9f, Vector3.down, out _, cc.stepOffset + 0.2f, capas, QueryTriggerInteraction.Ignore))
            cc.Move(Vector3.down * (cc.stepOffset + 0.05f));
    }

    public void MostrarInterfazModal()
    {
        interfazModal = true;
        velXZ = Vector3.zero;
        Velocidad = Vector3.zero;
        if (fuentePasos != null && fuentePasos.isPlaying) fuentePasos.Pause();
        BloquearCursor(false);
    }

    public void CerrarInterfazModal()
    {
        interfazModal = false;
        BloquearCursor(true);
    }

    /// <summary>gira la mirada una fraccion (0..1) hacia un punto; para las escenas en que el jugador no controla la camara</summary>
    public void MirarHacia(Vector3 punto, float fraccion)
    {
        if (cabeza == null) return;
        Vector3 d = punto - cabeza.position;
        float giro = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float alto = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        yaw = Mathf.LerpAngle(yaw, giro, fraccion);
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(alto, -limiteVertical, limiteVertical), fraccion);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        cabeza.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    /// <summary>desplaza al jugador a un sitio sin que lo frenen las colisiones (escenas guiadas)</summary>
    public void Colocar(Vector3 pies)
    {
        cc.enabled = false;
        transform.position = pies;
        cc.enabled = true;
    }

    public void Teletransportar(Vector3 destino, Vector3 direccionMirada)
    {
        cc.enabled = false;
        transform.position = destino;

        Vector3 horizontal = Vector3.ProjectOnPlane(direccionMirada, Vector3.up);
        if (horizontal.sqrMagnitude > 0.001f)
        {
            yaw = Quaternion.LookRotation(horizontal, Vector3.up).eulerAngles.y;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
        pitch = 0f;
        if (cabeza != null) cabeza.localRotation = Quaternion.identity;

        cc.enabled = true;
        velXZ = Vector3.zero;
        velY = -2f;
        Velocidad = Vector3.zero;
        Corriendo = false;
        velHoriz = 0f;
        ultimoSeguro = transform.position;
        segundosSeguro = 0f;
    }

    /// <summary>hay suelo bajo el destino y no esta demasiado hundido bajo el mar</summary>
    bool HaySuelo(Vector3 destino)
    {
        if (Physics.Raycast(destino + Vector3.up * 2.2f, Vector3.down, out var h, 9f, ~0, QueryTriggerInteraction.Ignore))
            return h.point.y > Nivel - profundidadMax;
        return false;
    }

    public void Agarrar()
    {
        if (brazos != null) brazos.SetTrigger(idAgarrar);
        alAgarrar?.Invoke();
        var obj = BuscarInteractuableMirado();
        if (obj != null) obj.Interactuar(this);
    }

    public IInteractuable BuscarInteractuableMirado()
    {
        var directo = BuscarInteractuableRayo();
        return directo != null ? directo : BuscarInteractuableEsfera();
    }

    /// <summary>Respaldo con un rayo grueso: objetos finos o pequenos (libro, hojas) se detectan aunque la mirilla no caiga justo encima.</summary>
    IInteractuable BuscarInteractuableEsfera()
    {
        var cam = cabeza != null ? cabeza : transform;
        var hits = Physics.SphereCastAll(cam.position, 0.16f, cam.forward, alcance, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        IInteractuable mejor = null; float dMejor = float.MaxValue, dSolido = float.MaxValue;
        foreach (var h in hits)
        {
            if (h.collider.transform.IsChildOf(transform)) continue;
            var inter = h.collider.GetComponentInParent<IInteractuable>();
            if (inter != null) { if (h.distance < dMejor) { dMejor = h.distance; mejor = inter; } }
            else if (!h.collider.isTrigger && h.distance < dSolido) dSolido = h.distance;
        }
        // lo solido solo tapa si esta claramente por delante (la mesa bajo el libro no lo tapa)
        if (mejor != null && dSolido > dMejor - 0.4f) return mejor;
        return null;
    }

    IInteractuable BuscarInteractuableRayo()
    {
        var cam = cabeza != null ? cabeza : transform;
        int cantidad = Physics.RaycastNonAlloc(cam.position, cam.forward, impactosInteraccion, alcance, ~0, QueryTriggerInteraction.Collide);
        RaycastHit[] impactos = impactosInteraccion;
        if (cantidad == impactos.Length)
        {
            impactos = Physics.RaycastAll(cam.position, cam.forward, alcance, ~0, QueryTriggerInteraction.Collide);
            cantidad = impactos.Length;
        }
        if (cantidad == 0) return null;

        int indiceBloqueo = 0;
        for (int i = 1; i < cantidad; i++)
            if (impactos[i].distance < impactos[indiceBloqueo].distance)
                indiceBloqueo = i;

        IInteractuable primero = impactos[indiceBloqueo].collider.GetComponentInParent<IInteractuable>();
        if (primero != null) return primero;

        int indiceObjetivo = -1;
        for (int i = 0; i < cantidad; i++)
        {
            if (impactos[i].collider.GetComponentInParent<IInteractuable>() == null) continue;
            if (indiceObjetivo < 0 || impactos[i].distance < impactos[indiceObjetivo].distance)
                indiceObjetivo = i;
        }

        if (indiceObjetivo < 0) return null;
        RaycastHit bloqueo = impactos[indiceBloqueo];
        RaycastHit objetivo = impactos[indiceObjetivo];
        if (objetivo.distance - bloqueo.distance > MargenOclusionInteraccion) return null;

        Bounds zonaObjetivo = objetivo.collider.bounds;
        zonaObjetivo.Expand(0.1f);
        if (!zonaObjetivo.Contains(bloqueo.point)) return null;

        return objetivo.collider.GetComponentInParent<IInteractuable>();
    }

    /// <summary>0 = manos libres con la linterna, 1 = sostiene un objeto en vertical, 2 = en horizontal (animaciones Hold_RightH_*)</summary>
    public void SostenerObjeto(int tipo)
    {
        if (brazos != null) brazos.SetInteger(idObjeto, tipo);
    }

    float brillo = 1f;
    Vector3 ultimoSeguro;
    float segundosSeguro;
    /// <summary>Brillo de la llama (0 = apagada del todo, 1 = normal). Lo usa LinternaTension en los apagones; no cambia linternaEncendida.</summary>
    public void BrilloLlama(float k)
    {
        brillo = Mathf.Clamp01(k);
        AplicarEmision();
    }

    /// <summary>F: con LinternaDinamica la camara se acerca al farol y la llama se sube o se baja; sin ella cambia al instante</summary>
    void AlternarFarol()
    {
        var anim = GetComponent<LinternaDinamica>();
        if (anim != null && anim.PuedeAnimar) anim.Alternar();
        else FijarFarol(!linternaEncendida);
    }

    public void FijarFarol(bool encendido) { linternaEncendida = encendido; AplicarLinterna(); }

    void AplicarLinterna()
    {
        if (luzLinterna != null) luzLinterna.enabled = linternaEncendida;
        if (fuenteLinterna != null) { if (linternaEncendida && !fuenteLinterna.isPlaying) fuenteLinterna.Play(); else if (!linternaEncendida) fuenteLinterna.Stop(); }
        AplicarEmision();
    }

    void AplicarEmision()
    {
        if (emisivosLinterna == null || coloresEmision == null || bloque == null) return;
        for (int i = 0; i < emisivosLinterna.Length; i++)
        {
            var r = emisivosLinterna[i];
            if (r == null) continue;
            r.GetPropertyBlock(bloque);
            bloque.SetColor(idEmision, linternaEncendida ? coloresEmision[i] * brillo : Color.black);
            r.SetPropertyBlock(bloque);
        }
    }

    void ActualizarPasos()
    {
        if (fuentePasos == null) return;
        bool anda = cc.isGrounded && velHoriz > 0.4f;
        AudioClip clip = null;
        if (anda && Physics.Raycast(transform.position + Vector3.up * 0.5f, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            string n = h.collider.name;
            // Faro_Plane es el entarimado de la cabana (el suelo de piedra de la torre es Faro_Plane.001);
            // Cube.010 es el suelo de la sala de la linterna
            clip = n == "Faro_Plane" || n == "Cube.010" || n == "Linterna_Descansillo" || n.StartsWith("Muelle") || n.Contains("Cubierta") || n.Contains("Embarcadero") || n.Contains("Puente") ? pasosMadera
                 : n.Contains("Escalera") ? pasosEscalera : pasosGrava;
            if (clip == null) clip = pasosGrava != null ? pasosGrava : pasosMadera;
        }
        if (clip == null) { if (fuentePasos.isPlaying) fuentePasos.Pause(); return; }
        if (clip != pasosActual) { pasosActual = clip; fuentePasos.clip = clip; fuentePasos.loop = true; fuentePasos.Play(); }
        else if (!fuentePasos.isPlaying) fuentePasos.UnPause();
        fuentePasos.volume = volumenPasos * Mathf.Clamp01(velHoriz / velCaminar);
        fuentePasos.pitch = Mathf.Lerp(0.85f, 1.25f, velHoriz / velCorrer);
    }

    void OnGUI()
    {
        if (interfazModal) return;

        if (interactuableMirado != null && !cursorLibre)
        {
            if (estiloPrompt == null)
            {
                estiloPrompt = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = Mathf.Clamp(Screen.height / 50, 16, 24),
                    wordWrap = false,
                    clipping = TextClipping.Overflow,
                    fontStyle = FontStyle.Bold
                };
                estiloPrompt.normal.textColor = Color.white;
            }

            string texto = interactuableMirado is IInteractuableConTexto conTexto
                ? conTexto.TextoInteraccion
                : "Pulsa E para interactuar";
            var rect = new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.5f + 28f, 600f, 40f);
            var colorAnterior = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), texto, estiloPrompt);
            GUI.color = new Color(0.88f, 0.86f, 0.8f, 1f);
            GUI.Label(rect, texto, estiloPrompt);
            GUI.color = colorAnterior;
        }

        if (!mostrarBarra || barraAlfa <= 0.01f) return;
        float w = Mathf.Min(320f, Screen.width * 0.3f), h = 8f;
        var r = new Rect((Screen.width - w) / 2f, Screen.height - 70f, w, h);
        var antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f * barraAlfa);
        GUI.DrawTexture(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), Texture2D.whiteTexture);
        // roja mientras no puede correr, palida al recuperar
        var c = SinAliento ? new Color(0.75f, 0.2f, 0.15f) : new Color(0.85f, 0.82f, 0.7f);
        GUI.color = new Color(c.r, c.g, c.b, 0.9f * barraAlfa);
        GUI.DrawTexture(new Rect(r.x, r.y, r.width * Resistencia, r.height), Texture2D.whiteTexture);
        GUI.color = antes;
    }
}
