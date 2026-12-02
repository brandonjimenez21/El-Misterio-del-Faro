using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PosteNavegacion : MonoBehaviour, IInteractuable
{
    const int CantidadOrientaciones = 4;
    const float GradosPorOrientacion = 90f;
    static readonly int IdColorEmision = Shader.PropertyToID("_EmissionColor");
    static readonly Color ColorResplandor = new Color(0.28f, 0.68f, 0.82f);

    [SerializeField] float duracionGiro = 0.3f;
    [SerializeField] float duracionResplandor = 0.65f;
    [SerializeField] float intensidadResplandor = 1.2f;

    Transform piezaGiratoria;
    Quaternion rotacionInicial;
    Vector3 frenteInicial;
    PuzzlePostesNavegacion puzzle;
    Coroutine giro;
    Coroutine destello;
    readonly List<MaterialRendererState> materialesResplandor = new List<MaterialRendererState>();
    int orientacionCorrecta;
    bool orientacionValida;

    sealed class MaterialRendererState
    {
        public Renderer renderer;
        public Material[] originales;
        public Material[] instancias;
        public Color[] emisionesOriginales;
    }

    public int OrientacionActual { get; private set; }
    public bool EstaAlineado => orientacionValida && OrientacionActual == orientacionCorrecta;

    public void Configurar(PuzzlePostesNavegacion controlador, Transform modelo, Vector3 direccionObjetivo)
    {
        orientacionValida = false;
        if (modelo == null)
        {
            Debug.LogError($"No se encontro el modelo giratorio de {name}.", this);
            return;
        }

        puzzle = controlador;
        RestaurarMaterialesResplandor();
        piezaGiratoria = modelo;
        PrepararMaterialesResplandor();
        rotacionInicial = piezaGiratoria.rotation;
        frenteInicial = ObtenerFrenteHorizontal(piezaGiratoria);

        Vector3 objetivo = Vector3.ProjectOnPlane(direccionObjetivo, Vector3.up).normalized;
        if (objetivo.sqrMagnitude < 0.001f)
        {
            Debug.LogError($"La direccion objetivo de {name} no tiene componente horizontal: {direccionObjetivo}.", this);
            return;
        }

        orientacionCorrecta = 0;
        float mejorAlineacion = float.NegativeInfinity;
        for (int i = 0; i < CantidadOrientaciones; i++)
        {
            Vector3 frente = Quaternion.AngleAxis(i * GradosPorOrientacion, Vector3.up) * frenteInicial;
            float alineacion = Vector3.Dot(frente, objetivo);
            if (alineacion > mejorAlineacion)
            {
                mejorAlineacion = alineacion;
                orientacionCorrecta = i;
            }
        }

        OrientacionActual = 0;
        piezaGiratoria.rotation = rotacionInicial;
        orientacionValida = true;
        Debug.Log($"[Puzle 2] {name}: inicia en orientacion 0; requiere {orientacionCorrecta} giro(s) de 90 grados.", this);
    }

    static Vector3 ObtenerFrenteHorizontal(Transform modelo)
    {
        Vector3[] ejes = { modelo.forward, modelo.right, modelo.up };
        if (modelo.parent != null)
        {
            ejes = new[]
            {
                modelo.forward, modelo.right, modelo.up,
                modelo.parent.forward, modelo.parent.right, modelo.parent.up
            };
        }

        foreach (Vector3 eje in ejes)
        {
            Vector3 horizontal = Vector3.ProjectOnPlane(eje, Vector3.up);
            if (horizontal.sqrMagnitude < 0.001f) continue;

            if (Vector3.ProjectOnPlane(modelo.forward, Vector3.up).sqrMagnitude < 0.001f)
                Debug.LogWarning($"El eje frontal de {modelo.name} es vertical; se usara otro eje horizontal para calcular la orientacion.", modelo);
            return horizontal.normalized;
        }

        return Vector3.forward;
    }

    public void Interactuar(JugadorControl jugador)
    {
        if (puzzle == null || giro != null || puzzle.Resuelto) return;

        OrientacionActual = (OrientacionActual + 1) % CantidadOrientaciones;
        giro = StartCoroutine(Girar());
        if (EstaAlineado)
        {
            if (destello != null) StopCoroutine(destello);
            destello = StartCoroutine(DestellarAlineacion());
        }
        else
        {
            CancelarDestello();
        }
        puzzle.ComprobarSolucion();
    }

    IEnumerator Girar()
    {
        Quaternion inicio = piezaGiratoria.rotation;
        Quaternion destino = Quaternion.AngleAxis(OrientacionActual * GradosPorOrientacion, Vector3.up) * rotacionInicial;
        float transcurrido = 0f;
        float duracion = Mathf.Max(0.01f, duracionGiro);

        while (transcurrido < duracion)
        {
            transcurrido += Time.deltaTime;
            float progreso = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transcurrido / duracion));
            piezaGiratoria.rotation = Quaternion.Slerp(inicio, destino, progreso);
            yield return null;
        }

        piezaGiratoria.rotation = destino;
        giro = null;
    }

    IEnumerator DestellarAlineacion()
    {
        float transcurrido = 0f;
        float duracion = Mathf.Max(0.01f, duracionResplandor);
        while (transcurrido < duracion)
        {
            float progreso = Mathf.Clamp01(transcurrido / duracion);
            AplicarResplandor(Mathf.Sin(progreso * Mathf.PI) * intensidadResplandor);
            transcurrido += Time.deltaTime;
            yield return null;
        }

        AplicarResplandor(0f);
        destello = null;
    }

    void PrepararMaterialesResplandor()
    {
        foreach (Renderer renderer in piezaGiratoria.GetComponentsInChildren<Renderer>(true))
        {
            Material[] originales = renderer.sharedMaterials;
            Material[] instancias = (Material[])originales.Clone();
            Color[] emisiones = new Color[originales.Length];
            bool tieneEmision = false;

            for (int i = 0; i < originales.Length; i++)
            {
                Material original = originales[i];
                if (original == null || !original.HasProperty(IdColorEmision)) continue;

                emisiones[i] = original.GetColor(IdColorEmision);
                Material instancia = new Material(original);
                instancia.EnableKeyword("_EMISSION");
                instancia.SetColor(IdColorEmision, emisiones[i]);
                instancias[i] = instancia;
                tieneEmision = true;
            }

            if (!tieneEmision) continue;

            renderer.sharedMaterials = instancias;
            materialesResplandor.Add(new MaterialRendererState
            {
                renderer = renderer,
                originales = originales,
                instancias = instancias,
                emisionesOriginales = emisiones
            });
        }
    }

    void AplicarResplandor(float intensidad)
    {
        foreach (MaterialRendererState estado in materialesResplandor)
        {
            for (int i = 0; i < estado.instancias.Length; i++)
            {
                Material material = estado.instancias[i];
                if (material != null && material.HasProperty(IdColorEmision))
                    material.SetColor(IdColorEmision, estado.emisionesOriginales[i] + ColorResplandor * intensidad);
            }
        }
    }

    void CancelarDestello()
    {
        if (destello != null)
        {
            StopCoroutine(destello);
            destello = null;
        }
        AplicarResplandor(0f);
    }

    void RestaurarMaterialesResplandor()
    {
        foreach (MaterialRendererState estado in materialesResplandor)
        {
            if (estado.renderer != null) estado.renderer.sharedMaterials = estado.originales;
            foreach (Material instancia in estado.instancias)
            {
                if (instancia == null || Contiene(estado.originales, instancia)) continue;
                if (Application.isPlaying) Destroy(instancia);
                else DestroyImmediate(instancia);
            }
        }
        materialesResplandor.Clear();
    }

    static bool Contiene(Material[] materiales, Material material)
    {
        foreach (Material actual in materiales)
            if (actual == material) return true;
        return false;
    }

    void OnDestroy()
    {
        RestaurarMaterialesResplandor();
    }
}
