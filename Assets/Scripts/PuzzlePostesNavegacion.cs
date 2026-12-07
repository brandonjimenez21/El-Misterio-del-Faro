using UnityEngine;
using UnityEngine.Events;

public class PuzzlePostesNavegacion : MonoBehaviour
{
    const string RaizPuzzle = "Puzle2_IslaAlterada";

    public UnityEvent alResolver;
    public bool Resuelto { get; private set; }
    public Transform Roca => bloqueo != null ? bloqueo.transform : null;

    PosteNavegacion[] postes;
    BloqueoSendero bloqueo;
    bool configurado;
    int progreso;            // cuantos postes se han fijado, EN ORDEN: Reflejo, Origen, Fin (en la fase inversa: Fin, Origen, Reflejo)
    int[] orden = { 0, 1, 2 };
    public bool Inverso { get; private set; }
    public PosteNavegacion[] Postes => postes;

    /// <summary>
    /// Fase 2 (niebla cerrada): la roca vuelve a cerrar el camino, los postes se desalinean y hay que fijarlos en orden inverso (Fin, Origen, Reflejo).
    /// </summary>
    public void IniciarFaseInversa(AudioClip sonido)
    {
        if (!configurado) return;
        Inverso = true;
        orden = new[] { 2, 1, 0 };
        Resuelto = false;
        progreso = 0;
        foreach (var p in postes) if (p != null) p.ReiniciarInverso();
        bloqueo.Cerrar(sonido);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ConfigurarEscena()
    {
        GameObject raiz = GameObject.Find(RaizPuzzle);
        if (raiz == null) return;

        Transform reflejoGrupo = BuscarHijo(raiz.transform, "Poste_1_Reflejo");
        Transform origenGrupo = BuscarHijo(raiz.transform, "Poste_2_Origen");
        Transform finGrupo = BuscarHijo(raiz.transform, "Poste_3_Fin");
        Transform reflejo = BuscarHijo(raiz.transform, "Poste_1_Reflejo_Cabeza");
        Transform origen = BuscarHijo(raiz.transform, "Poste_2_Origen_Cabeza");
        Transform fin = BuscarHijo(raiz.transform, "Poste_3_Fin_Cabeza");
        Transform roca = BuscarHijo(raiz.transform, "Roca_Bloqueo_Sendero");
        GameObject calamarObjeto = GameObject.Find("Calamar_Rocas");
        CalamarRocas calamar = calamarObjeto != null ? calamarObjeto.GetComponent<CalamarRocas>() : null;

        if (reflejo == null || origen == null || fin == null || roca == null)
        {
            Debug.LogError("[Puzle 2] No se pudo configurar: faltan uno o mas postes o la roca bloqueadora.");
            return;
        }

        reflejoGrupo = reflejoGrupo != null ? reflejoGrupo : reflejo.parent;
        origenGrupo = origenGrupo != null ? origenGrupo : origen.parent;
        finGrupo = finGrupo != null ? finGrupo : fin.parent;
        if (reflejoGrupo == null || origenGrupo == null || finGrupo == null)
        {
            Debug.LogError("[Puzle 2] No se encontraron los grupos padre de los postes.");
            return;
        }

        var controlador = raiz.GetComponent<PuzzlePostesNavegacion>();
        if (controlador == null) controlador = raiz.AddComponent<PuzzlePostesNavegacion>();

        var bloqueo = roca.GetComponent<BloqueoSendero>();
        if (bloqueo == null) bloqueo = roca.gameObject.AddComponent<BloqueoSendero>();
        if (bloqueo.muro == null) bloqueo.muro = GameObject.Find("Muro_Sendero");

        var postes = new[]
        {
            ObtenerPoste(reflejoGrupo),
            ObtenerPoste(origenGrupo),
            ObtenerPoste(finGrupo)
        };
        EnsureColliders(reflejoGrupo);
        EnsureColliders(origenGrupo);
        EnsureColliders(finGrupo);

        controlador.Configurar(bloqueo, postes);
        postes[0].Configurar(controlador, reflejo, Vector3.left);
        postes[1].Configurar(controlador, origen, Vector3.forward);
        // El puesto final mira hacia la cornisa rocosa donde se oculta el calamar.
        Vector3 direccionFin = calamar != null ? calamar.posOculto - fin.position : Vector3.right;
        if (calamar == null) Debug.LogWarning("[Puzle 2] Calamar_Rocas no esta activo; se usara el este como direccion del abismo.");
        postes[2].Configurar(controlador, fin, direccionFin);
        Debug.Log("[Puzle 2] Postes interactivos configurados. Apunta a un poste y pulsa E.", controlador);
    }

    void Configurar(BloqueoSendero roca, PosteNavegacion[] mojones)
    {
        bloqueo = roca;
        postes = mojones;
        progreso = 0;
        configurado = true;
    }

    /// <summary>
    /// Un poste acaba de quedar bien orientado. Solo cuenta si le tocaba: la solucion es una SECUENCIA (indice del poste en 'postes' = su turno:
    /// 0 Reflejo, 1 Origen, 2 Fin), como dice la nota. Si no le tocaba, se apagan todos y hay que empezar de nuevo.
    /// </summary>
    public bool TorreAlineada(PosteNavegacion poste)
    {
        if (!configurado || Resuelto) return false;
        int turno = System.Array.IndexOf(postes, poste);
        if (turno != orden[progreso])
        {
            Debug.Log($"[Puzle 2] {poste.name} bien orientado pero fuera de turno (tocaba el poste {orden[progreso]}); la secuencia se reinicia.", this);
            Reiniciar(poste);
            return false;
        }
        progreso++;
        poste.Fijar();
        Debug.Log($"[Puzle 2] {poste.name} fijado ({progreso}/{postes.Length}).", this);
        return true;
    }

    /// <summary>se apagan todos los postes y la secuencia vuelve a empezar</summary>
    public void Reiniciar(PosteNavegacion origen)
    {
        if (Resuelto) return;
        progreso = 0;
        foreach (var p in postes) if (p != null) p.Apagar();
    }

    public void ComprobarSolucion()
    {
        if (!configurado || Resuelto || progreso < postes.Length) return;

        Resuelto = true;
        var ambiente = FindAnyObjectByType<SonidoAmbiente>();
        if (ambiente == null || ambiente.susurros == null)
            Debug.LogWarning("[Puzle 2] No se encontro el clip de susurros para el efecto de apertura.", this);
        bloqueo.AbrirConSonido(ambiente != null ? ambiente.susurros : null);
        if (!Inverso) PensamientosGeorge.CaminoAbierto();
        alResolver?.Invoke();
    }

    static PosteNavegacion ObtenerPoste(Transform pieza)
    {
        var poste = pieza.GetComponent<PosteNavegacion>();
        return poste != null ? poste : pieza.gameObject.AddComponent<PosteNavegacion>();
    }

    static void EnsureColliders(Transform poste)
    {
        foreach (var mesh in poste.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mesh.GetComponent<Collider>() != null || mesh.sharedMesh == null) continue;
            var collider = mesh.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh.sharedMesh;
        }
        if (poste.GetComponentInChildren<Collider>(true) == null)
            Debug.LogError($"El poste {poste.name} no tiene Collider para recibir interacciones.", poste);
    }

    static Transform BuscarHijo(Transform raiz, string nombre)
    {
        foreach (Transform hijo in raiz.GetComponentsInChildren<Transform>(true))
            if (hijo.name == nombre) return hijo;
        return null;
    }

}
