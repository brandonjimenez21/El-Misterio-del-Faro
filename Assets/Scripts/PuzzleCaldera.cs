using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puzle 3 (Acto IV): la trampilla esta sellada hasta que haya vapor. George engrasa los engranajes y enciende la caldera (en cualquier
/// orden) y despues regula la presion con tres llaves: la aguja debe quedarse quieta en la franja verde. Si llega a la roja, la
/// caldera escupe vapor y las llaves vuelven a cero. Tambien mueve las anomalias de la planta baja (reloj hacia atras, cuadro).
/// Se crea solo al empezar; las zonas de interaccion se calculan a partir de las piezas del modelo.
/// </summary>
public class PuzzleCaldera : MonoBehaviour
{
    public static PuzzleCaldera Instancia { get; private set; }

    public bool TieneAceite { get; private set; }
    public bool TieneCerillas { get; private set; }
    public bool Engrasado { get; private set; }
    public bool Encendida { get; private set; }
    /// <summary>engranajes libres y fuego encendido: ya se pueden usar las valvulas</summary>
    public bool ListaParaValvulas => Engrasado && Encendida;
    public bool Resuelto { get; private set; }

    // ---- manometro: angulos en grados desde las 12, en sentido horario (la franja verde del dial va de -30 a 30)
    const float AgujaReposo = -135f, AgujaVerde = 30f, AgujaRoja = 105f, SegundosQuieta = 3f;
    static readonly float[] EmpujeLlave = { 190f, 45f, -20f };       // lo que mueve la aguja cada paso de la llave de arriba, centro y abajo
    static readonly string[] NombreLlave = { "de arriba", "del centro", "de abajo" };
    readonly int[] pasoLlave = new int[3];
    readonly Transform[] llaves = new Transform[3];
    Transform aguja, manecillaHora, minutero, reloj, cuadro;
    Vector3 ejeAguja, derechaDial;
    float anguloAguja = AgujaReposo, velocidadAguja, enVerde;
    bool escupiendo, relojVisto, cuadroVisto;

    static readonly int idEmision = Shader.PropertyToID("_EmissionColor");

    readonly List<Transform> engranajes = new List<Transform>();
    readonly List<ParticleSystem> humos = new List<ParticleSystem>();
    Renderer brasas;
    Color emisionBrasas;
    MaterialPropertyBlock bloque;
    Light luzBrasas;
    LuzParpadeo parpadeo;
    float intensidadBrasas;
    Vector3 frente, centroFuego, centroEngranajes;
    GameObject puntoEngranajes, puntoFuego;
    JugadorControl jugador;
    GUIStyle estilo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        if (FindFirstObjectByType<JugadorControl>() != null) new GameObject("Puzzle_Caldera").AddComponent<PuzzleCaldera>();
    }

    void Awake() { Instancia = this; }
    void OnDestroy() { if (Instancia == this) Instancia = null; }

    IEnumerator Start()
    {
        yield return null;                       // JugadorControl.Start crea antes las puertas y la trampilla
        jugador = FindFirstObjectByType<JugadorControl>();
        var caldera = GameObject.Find("Caldera_Conjunto");
        var lata = GameObject.Find("Lata_Aceite");
        var cerillas = GameObject.Find("Caja_Cerillas");
        var brasasGo = GameObject.Find("Caldera_Brasas");
        if (caldera == null || lata == null || cerillas == null || brasasGo == null)
        {
            Debug.LogError("[Puzle 3] Faltan piezas de la caldera, la lata o las cerillas en la escena.");
            yield break;
        }

        foreach (var puerta in FindObjectsByType<PuertaInteractuable>(FindObjectsSortMode.None))
            if (puerta.name.StartsWith("Trampilla"))
                puerta.Bloquear("No cede. Algo la sujeta… La máquina de abajo tiene que dar presión de vapor.");

        // hacia donde "mira" la caldera (el lado de la sala)
        frente = Vector3.ProjectOnPlane(-caldera.transform.up, Vector3.up).normalized;

        foreach (var n in new[] { "Caldera_Engranaje_1", "Caldera_Engranaje_2", "Caldera_Engranaje_3" })
        {
            var g = GameObject.Find(n);
            if (g == null) continue;
            engranajes.Add(g.transform);
            centroEngranajes += g.transform.position;
        }
        if (engranajes.Count > 0) centroEngranajes /= engranajes.Count;

        brasas = brasasGo.GetComponent<Renderer>();
        bloque = new MaterialPropertyBlock();
        emisionBrasas = brasas.sharedMaterial.HasProperty(idEmision) ? brasas.sharedMaterial.GetColor(idEmision) : Color.black;
        centroFuego = brasas.bounds.center;

        PrepararApagada();
        PrepararManometro();
        reloj = Hallar("Reloj_Pared");
        cuadro = Hallar("Cuadro_Torcido");
        manecillaHora = Hallar("Reloj_Manecilla_Hora");
        minutero = Hallar("Reloj_Manecilla_Minutero");

        // objetos que se recogen
        Punto(ZonaDe(lata), () => "Pulsa E para coger la lata de aceite", _ =>
        {
            TieneAceite = true;
            lata.SetActive(false);
            PensamientosGeorge.Mensaje("Una aceitera. Todavía queda algo dentro.", 0.1f);
        }, lata.transform);
        Punto(ZonaDe(cerillas), () => "Pulsa E para coger las cerillas", _ =>
        {
            TieneCerillas = true;
            cerillas.SetActive(false);
            PensamientosGeorge.Mensaje("Cerillas viejas. Espero que no estén húmedas.", 0.1f);
        }, cerillas.transform);

        // engranajes: caja delante de las tres ruedas
        puntoEngranajes = Zona("Zona_Engranajes", centroEngranajes + frente * 0.16f, new Vector3(0.95f, 1.2f, 0.3f));
        Punto(puntoEngranajes, () => TieneAceite ? "Pulsa E para engrasar los engranajes" : "Pulsa E para examinar los engranajes", _ => Engrasar());

        // horno: caja justo delante de la cara frontal, a la altura de las brasas
        Vector3 cara = centroFuego + frente * 0.55f;
        if (Physics.Raycast(centroFuego + frente * 2.5f, -frente, out var golpe, 2.5f, ~(1 << 2), QueryTriggerInteraction.Ignore)) cara = golpe.point;
        puntoFuego = Zona("Zona_Horno", cara + frente * 0.12f, new Vector3(0.9f, 0.9f, 0.24f));
        Punto(puntoFuego, () => TieneCerillas ? "Pulsa E para encender la caldera" : "Pulsa E para examinar el horno", _ => Encender());

        // las tres llaves de la tuberia
        for (int i = 0; i < 3; i++)
        {
            llaves[i] = Hallar("Caldera_Valvula_" + (i + 1));
            if (llaves[i] == null) continue;
            int n = i;
            var zona = Zona("Zona_Llave_" + (i + 1), llaves[i].position + frente * 0.08f, new Vector3(0.45f, 0.42f, 0.24f));
            Punto(zona, () => Resuelto ? "La presión se mantiene"
                : "Pulsa E para girar la llave " + NombreLlave[n] + (ListaParaValvulas ? "  ·  aguja: " + Lectura() : ""), _ => GirarLlave(n));
        }
    }

    static Transform Hallar(string nombre)
    {
        var go = GameObject.Find(nombre);
        return go != null ? go.transform : null;
    }

    // ------------------------------------------------------------------ llaves y manometro

    void PrepararManometro()
    {
        aguja = Hallar("Manometro_Aguja");
        if (aguja == null) return;
        ejeAguja = aguja.up;
        derechaDial = Vector3.Cross(Vector3.up, -frente).normalized;
        PonerAguja(AgujaReposo);
    }

    void PonerAguja(float grados)
    {
        if (aguja == null) return;
        float r = grados * Mathf.Deg2Rad;
        aguja.rotation = Quaternion.LookRotation(Vector3.up * Mathf.Cos(r) + derechaDial * Mathf.Sin(r), ejeAguja);
    }

    /// <summary>hacia donde empujan las llaves tal como estan</summary>
    float Presion()
    {
        float a = AgujaReposo;
        for (int i = 0; i < 3; i++) a += EmpujeLlave[i] * pasoLlave[i];
        return Mathf.Max(AgujaReposo, a);
    }

    string Lectura()
    {
        float a = Presion();
        return a < -AgujaVerde ? "baja" : a <= AgujaVerde ? "en el verde" : "alta";
    }

    void GirarLlave(int n)
    {
        if (Resuelto || escupiendo) return;
        if (!ListaParaValvulas)
        {
            PensamientosGeorge.Mensaje(!Encendida && !Engrasado ? "La llave gira, pero la máquina está muerta. Antes hacen falta aceite y fuego."
                : !Encendida ? "Sin fuego no hay vapor que regular." : "Con los engranajes trabados no sirve de nada.", 0.1f);
            return;
        }
        pasoLlave[n] = (pasoLlave[n] + 1) % 4;               // tres cuartos de vuelta y a la cuarta vuelve a cerrarse
        enVerde = 0f;
        Sonar("Llave", llaves[n].position, 0.8f);
        // al cerrarse del todo deshace las tres vueltas
        StartCoroutine(RodarLlave(llaves[n], pasoLlave[n] == 0 ? -270f : 90f));
        if (Presion() > AgujaRoja) StartCoroutine(Escupir());
    }

    IEnumerator RodarLlave(Transform llave, float grados)
    {
        float hecho = 0f;
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            float k = grados * Mathf.SmoothStep(0f, 1f, t / 0.4f);
            llave.Rotate(Vector3.up, k - hecho, Space.Self);
            hecho = k;
            yield return null;
        }
        llave.Rotate(Vector3.up, grados - hecho, Space.Self);
    }

    IEnumerator Escupir()
    {
        escupiendo = true;
        yield return new WaitForSeconds(0.9f);               // se ve la aguja entrar en el rojo
        Sonar("Vapor_Escape", centroFuego + Vector3.up * 1.6f, 1f);
        Chorro(60);
        TemblorCamara.Temblar(0.8f, 0.06f);
        TensionJugador.Pulso(0.5f);
        PensamientosGeorge.Mensaje("¡La caldera escupe! Las llaves se han cerrado solas… La nota de William decía algo sobre cada una.", 0.2f);
        for (int i = 0; i < 3; i++)
        {
            if (pasoLlave[i] != 0) StartCoroutine(RodarLlave(llaves[i], -90f * pasoLlave[i]));
            pasoLlave[i] = 0;
        }
        yield return new WaitForSeconds(1.2f);
        escupiendo = false;
    }

    void Chorro(int cantidad)
    {
        foreach (var h in humos) if (h.name == "Vapor_Caldera") h.Emit(cantidad);
    }

    IEnumerator Resolver()
    {
        Resuelto = true;
        yield return new WaitForSeconds(0.3f);
        Sonar("Vapor_Golpe", centroFuego + Vector3.up * 1.5f, 1f);
        Chorro(40);
        TemblorCamara.Temblar(1.6f, 0.05f);
        yield return new WaitForSeconds(2.2f);
        foreach (var puerta in FindObjectsByType<PuertaInteractuable>(FindObjectsSortMode.None))
            if (puerta.name.StartsWith("Trampilla")) puerta.Desbloquear();
        PensamientosGeorge.Mensaje("La presión aguanta… Algo ha cedido arriba. La trampilla.", 0.2f);
    }

    void Update()
    {
        if (jugador == null) return;
        float dt = Time.deltaTime;

        // la aguja persigue la presion y tiembla un poco mientras hay vapor
        float destino = ListaParaValvulas ? Presion() : AgujaReposo;
        anguloAguja = Mathf.SmoothDamp(anguloAguja, Mathf.Min(destino, 135f), ref velocidadAguja, 0.45f);
        float temblor = ListaParaValvulas && !Resuelto ? (Mathf.PerlinNoise(Time.time * 7f, 0.3f) - 0.5f) * 5f : 0f;
        PonerAguja(anguloAguja + temblor);

        if (!Resuelto)
        {
            if (ListaParaValvulas && !escupiendo && Mathf.Abs(destino) <= AgujaVerde)
            {
                enVerde += dt;
                if (enVerde >= SegundosQuieta) StartCoroutine(Resolver());
            }
            else enVerde = 0f;
        }
        else GirarEngranajes(40f * dt);

        // anomalias: el reloj anda hacia atras (el eje Y de las manecillas entra en la pared: girar en positivo es antihorario)
        if (manecillaHora != null) manecillaHora.Rotate(Vector3.up, 4f * dt, Space.Self);
        if (minutero != null) minutero.Rotate(Vector3.up, 48f * dt, Space.Self);
        if (!relojVisto && Mirando(reloj, 3.5f))
        {
            relojVisto = true;
            PensamientosGeorge.Mensaje("El reloj… las manecillas giran hacia atrás.", 0.3f);
        }
        if (!cuadroVisto && Mirando(cuadro, 3.5f))
        {
            cuadroVisto = true;
            PensamientosGeorge.Mensaje("El retrato de la familia, torcido. Mi tío jamás lo habría dejado así.", 0.3f);
        }
    }

    bool Mirando(Transform objeto, float distancia)
    {
        var cam = Camera.main;
        if (cam == null || objeto == null || jugador.InterfazModal) return false;
        Vector3 d = objeto.position - cam.transform.position;
        return d.magnitude < distancia && Vector3.Angle(cam.transform.forward, d) < 18f;
    }

    // ------------------------------------------------------------------ pasos del puzle

    void Engrasar()
    {
        if (Engrasado) return;
        if (!TieneAceite)
        {
            PensamientosGeorge.Mensaje("Los engranajes están agarrotados por el óxido. Necesitan aceite.", 0.1f);
            return;
        }
        Engrasado = true;
        TieneAceite = false;
        Destroy(puntoEngranajes);
        StartCoroutine(SoltarEngranajes());
    }

    IEnumerator SoltarEngranajes()
    {
        Sonar("Aceite_Engranajes", centroEngranajes, 0.9f);
        yield return new WaitForSeconds(1.05f);          // primero se oye verter el aceite
        // un tiron: ceden un poco, se traban y avanzan otra vez
        float girado = 0f;
        for (float t = 0f; t < 1.6f; t += Time.deltaTime)
        {
            float k = t / 1.6f;
            float objetivo = 55f * (k < 0.35f ? Mathf.SmoothStep(0f, 0.4f, k / 0.35f) : k < 0.55f ? 0.4f : Mathf.SmoothStep(0.4f, 1f, (k - 0.55f) / 0.45f));
            GirarEngranajes(objetivo - girado);
            girado = objetivo;
            yield return null;
        }
        PensamientosGeorge.Mensaje(Encendida ? "Ya giran, y hay fuego. Ahora las tres llaves de la tubería, hasta dejar la aguja en el verde." : "Ya ceden. Ahora hace falta fuego en la caldera.", 0.3f);
    }

    /// <summary>cada rueda gira sobre su eje; las que engranan con la primera lo hacen al reves</summary>
    public void GirarEngranajes(float grados)
    {
        for (int i = 0; i < engranajes.Count; i++)
        {
            var g = engranajes[i];
            g.Rotate(Vector3.up, i == 0 ? grados : -grados * 1.33f, Space.Self);
        }
    }

    void Encender()
    {
        if (Encendida) return;
        if (!TieneCerillas)
        {
            PensamientosGeorge.Mensaje("El horno está frío. Necesito algo con que encenderlo.", 0.1f);
            return;
        }
        Encendida = true;
        TieneCerillas = false;
        Destroy(puntoFuego);
        StartCoroutine(Prender());
    }

    IEnumerator Prender()
    {
        Sonar("Cerilla", centroFuego + frente * 0.5f, 0.9f);
        yield return new WaitForSeconds(0.9f);

        var fuego = new GameObject("Sonido_Fuego").AddComponent<AudioSource>();
        fuego.transform.SetParent(transform, false);
        fuego.transform.position = centroFuego;
        fuego.clip = Resources.Load<AudioClip>("Caldera/Fuego_Loop");
        fuego.loop = true;
        fuego.spatialBlend = 1f;
        fuego.rolloffMode = AudioRolloffMode.Linear;
        fuego.minDistance = 1.5f;
        fuego.maxDistance = 12f;
        fuego.volume = 0f;
        fuego.Play();

        foreach (var h in humos) h.Play(true);
        if (luzBrasas != null) { luzBrasas.intensity = 0f; luzBrasas.enabled = true; }
        for (float t = 0f; t < 2.5f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / 2.5f);
            PintarBrasas(k);
            if (luzBrasas != null) luzBrasas.intensity = intensidadBrasas * k;
            fuego.volume = 0.45f * k;
            yield return null;
        }
        PintarBrasas(1f);
        if (luzBrasas != null) luzBrasas.intensity = intensidadBrasas;
        if (parpadeo != null) parpadeo.enabled = true;
        PensamientosGeorge.Mensaje(Engrasado ? "Hay fuego y los engranajes giran. Ahora las tres llaves de la tubería, hasta dejar la aguja en el verde." : "El fuego prende. Pero los engranajes siguen trabados.", 0.2f);
    }

    /// <summary>al empezar la caldera esta fria: sin brasas, sin luz, sin chispas ni vapor</summary>
    void PrepararApagada()
    {
        var luz = GameObject.Find("Luz_Brasas_Caldera");
        if (luz != null)
        {
            luzBrasas = luz.GetComponent<Light>();
            parpadeo = luz.GetComponent<LuzParpadeo>();
            if (parpadeo != null) parpadeo.enabled = false;
            if (luzBrasas != null) { intensidadBrasas = luzBrasas.intensity; luzBrasas.enabled = false; }
        }
        foreach (var n in new[] { "Chispas_Caldera", "Vapor_Caldera" })
        {
            var go = GameObject.Find(n);
            var ps = go != null ? go.GetComponent<ParticleSystem>() : null;
            if (ps == null) continue;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            humos.Add(ps);
        }
        PintarBrasas(0f);
    }

    void PintarBrasas(float k)
    {
        brasas.GetPropertyBlock(bloque);
        bloque.SetColor(idEmision, emisionBrasas * k);
        bloque.SetColor("_BaseColor", Color.Lerp(new Color(0.08f, 0.07f, 0.07f), Color.white, k));   // frias = carbon negro
        brasas.SetPropertyBlock(bloque);
    }

    // ------------------------------------------------------------------ zonas de interaccion

    static GameObject ZonaDe(GameObject objeto)
    {
        var r = objeto.GetComponentInChildren<Renderer>();
        Vector3 s = r.bounds.size;
        return Zona("Zona_" + objeto.name, r.bounds.center, new Vector3(Mathf.Max(0.35f, s.x), Mathf.Max(0.3f, s.y), Mathf.Max(0.35f, s.z)));
    }

    static GameObject Zona(string nombre, Vector3 centro, Vector3 medida)
    {
        var go = new GameObject(nombre);
        go.transform.position = centro;
        var caja = go.AddComponent<BoxCollider>();
        caja.size = medida;
        caja.isTrigger = true;
        return go;
    }

    void Punto(GameObject zona, Func<string> texto, Action<JugadorControl> accion, Transform objeto = null)
    {
        zona.transform.SetParent(transform, true);
        // la caja del frente va orientada como la caldera
        if (objeto == null && frente.sqrMagnitude > 0.1f) zona.transform.rotation = Quaternion.LookRotation(frente, Vector3.up);
        var punto = zona.AddComponent<PuntoCaldera>();
        punto.texto = texto;
        punto.accion = j =>
        {
            accion(j);
            if (objeto != null) Destroy(zona);
        };
    }

    // ------------------------------------------------------------------ lo que lleva encima

    void OnGUI()
    {
        if (jugador == null || jugador.InterfazModal || (!TieneAceite && !TieneCerillas)) return;
        if (estilo == null) estilo = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
        estilo.fontSize = Mathf.Clamp(Screen.height / 52, 15, 22);
        string texto = "Llevas: " + (TieneAceite && TieneCerillas ? "lata de aceite · cerillas" : TieneAceite ? "lata de aceite" : "cerillas");
        var rect = new Rect(24f, 20f, 520f, 34f);
        var antes = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), texto, estilo);
        GUI.color = new Color(0.88f, 0.86f, 0.8f, 0.95f);
        GUI.Label(rect, texto, estilo);
        GUI.color = antes;
    }

    // ------------------------------------------------------------------ sonidos (blender/scripts/audio_caldera.py)

    static void Sonar(string nombre, Vector3 punto, float volumen)
    {
        var clip = Resources.Load<AudioClip>("Caldera/" + nombre);
        if (clip == null) { Debug.LogWarning("[Puzle 3] Falta el sonido " + nombre); return; }
        var go = new GameObject("Sonido_" + nombre);
        go.transform.position = punto;
        var a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.volume = volumen;
        a.spatialBlend = 0.8f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 2f;
        a.maxDistance = 16f;
        a.Play();
        Destroy(go, clip.length + 0.3f);
    }
}

/// <summary>Zona que se usa con E: el texto y lo que hace los pone PuzzleCaldera.</summary>
public class PuntoCaldera : MonoBehaviour, IInteractuable, IInteractuableConTexto
{
    public Func<string> texto;
    public Action<JugadorControl> accion;
    public string TextoInteraccion => texto != null ? texto() : "Pulsa E para interactuar";
    public void Interactuar(JugadorControl jugador) { accion?.Invoke(jugador); }
}
