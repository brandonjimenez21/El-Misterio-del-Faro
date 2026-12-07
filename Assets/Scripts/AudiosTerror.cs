using UnityEngine;

/// <summary>Sonidos de terror hechos con blender/scripts/audio_terror.py (carpeta Assets/Audio/Terror). Se asignan en la escena.</summary>
public class AudiosTerror : MonoBehaviour
{
    public static AudiosTerror Instancia;
    public AudioClip aparicion, presion, torreInterior, temblor, criatura, vientoTormenta;
    [Range(0f, 1f)] public float volumenViento = 0.5f;
    AudioSource fuenteViento; float vientoActual;

    [Range(0f, 1f)] public float volumenTorre = 0.55f;
    AudioSource fuenteTorre; Bounds interior; bool hayInterior, dentro; JugadorControl jugador;

    void Awake() { Instancia = this; }

    void Start()
    {
        jugador = FindFirstObjectByType<JugadorControl>();
        var t = GameObject.Find("Puzle3_InteriorFaro");
        if (t != null)
        {
            bool ini = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) { if (!ini) { interior = r.bounds; ini = true; } else interior.Encapsulate(r.bounds); }
            interior.Expand(new Vector3(1.0f, 4f, 1.0f));      // margen: la puerta y el suelo
            hayInterior = ini;
        }
        fuenteViento = gameObject.AddComponent<AudioSource>();
        fuenteViento.clip = vientoTormenta; fuenteViento.loop = true; fuenteViento.spatialBlend = 0f; fuenteViento.volume = 0f; fuenteViento.playOnAwake = false;
        fuenteTorre = gameObject.AddComponent<AudioSource>();
        fuenteTorre.clip = torreInterior; fuenteTorre.loop = true; fuenteTorre.spatialBlend = 0f; fuenteTorre.volume = 0f; fuenteTorre.playOnAwake = false;
    }

    /// <summary>Dentro del faro: entra el ambiente de la torre con fundido y la lluvia exterior se apaga (los muros de piedra la tapan).</summary>
    void Update()
    {
        ActualizarViento();
        if (!hayInterior || jugador == null || fuenteTorre == null || torreInterior == null) return;
        dentro = interior.Contains(jugador.transform.position);
        float obj = dentro ? volumenTorre : 0f;
        fuenteTorre.volume = Mathf.MoveTowards(fuenteTorre.volume, obj, Time.deltaTime / 2.5f);
        if (fuenteTorre.volume > 0.001f && !fuenteTorre.isPlaying) fuenteTorre.Play();
        else if (fuenteTorre.volume <= 0.001f && fuenteTorre.isPlaying) fuenteTorre.Pause();
        if (dentro) SonidoAmbiente.AgacharLluvia(0.4f);
    }

    /// <summary>Viento de tormenta fuera del faro. Se corta de golpe cuando ReaccionViento.Calmar (la figura, un susto) y se levanta con cada relampago.</summary>
    void ActualizarViento()
    {
        if (fuenteViento == null || vientoVacio()) return;
        var rv = ReaccionViento.Instancia;
        float calma = rv != null ? rv.NivelCalma : 0f, rafaga = rv != null ? rv.NivelRafaga : 0f;
        float tormenta = Mathf.Lerp(0.4f, 1.25f, ClimaAgua.Aguacero);                // el viento sube y baja con la tormenta
        float obj = volumenViento * tormenta * (1f + 0.45f * Mathf.Clamp01(rafaga)) * (1f - calma) * (dentro ? 0.12f : 1f);
        vientoActual = Mathf.MoveTowards(vientoActual, obj, Time.deltaTime * (obj < vientoActual ? 4f : 0.4f));   // se corta rapido, vuelve despacio
        fuenteViento.volume = vientoActual;
        if (vientoActual > 0.001f && !fuenteViento.isPlaying) fuenteViento.Play();
        else if (vientoActual <= 0.001f && fuenteViento.isPlaying) fuenteViento.Pause();
    }
    bool vientoVacio() { return vientoTormenta == null; }

    /// <summary>Reproduce un clip 2D (sin posicion) y lo limpia al terminar.</summary>
    public static void Sonar2D(AudioClip clip, float volumen = 1f)
    {
        if (clip == null) return;
        var go = new GameObject("Sonido_" + clip.name);
        var a = go.AddComponent<AudioSource>();
        a.clip = clip; a.volume = volumen; a.spatialBlend = 0f; a.Play();
        Destroy(go, clip.length + 0.5f);
    }
}
