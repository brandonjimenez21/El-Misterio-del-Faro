using UnityEngine;
using UnityEngine.Events;

public class PuzzlePostesNavegacion : MonoBehaviour
{
    const string RaizPuzzle = "Puzle2_IslaAlterada";

    public UnityEvent alResolver;
    public bool Resuelto { get; private set; }

    PosteNavegacion[] postes;
    BloqueoSendero bloqueo;
    bool configurado;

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
        configurado = true;
    }

    public void ComprobarSolucion()
    {
        if (!configurado || Resuelto) return;
        foreach (var poste in postes)
            if (poste == null || !poste.EstaAlineado) return;

        Resuelto = true;
        var ambiente = FindAnyObjectByType<SonidoAmbiente>();
        if (ambiente == null || ambiente.susurros == null)
            Debug.LogWarning("[Puzle 2] No se encontro el clip de susurros para el efecto de apertura.", this);
        bloqueo.AbrirConSonido(ambiente != null ? ambiente.susurros : null);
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
