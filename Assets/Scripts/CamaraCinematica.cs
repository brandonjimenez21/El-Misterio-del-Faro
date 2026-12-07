using System.Collections;
using UnityEngine;

/// <summary>
/// Plano de camara "estilo Resident Evil": al accionar algo, la camara del jugador se separa de su cabeza, se coloca en un angulo que deja
/// ver el mecanismo, espera a que termine la accion y vuelve suavemente a los ojos del jugador. Durante el plano el jugador no se mueve.
/// Uso: CamaraCinematica.Plano(jugador, objetivo, duracionAccion, alTerminarAccion...) desde una corrutina.
/// </summary>
public class CamaraCinematica : MonoBehaviour
{
    public bool EnCurso { get; private set; }

    JugadorControl jugador;
    Camera cam;
    Transform camT, padre;
    Vector3 localPos; Quaternion localRot;
    Bounds cuerpo; bool hayCuerpo;       // volumen del objeto encuadrado: la camara no lo atraviesa
    Transform raizObjeto;

    public static CamaraCinematica De(JugadorControl j)
    {
        var c = j.GetComponent<CamaraCinematica>();
        return c != null ? c : j.gameObject.AddComponent<CamaraCinematica>();
    }

    /// <summary>Plano corto sobre algo que lleva el propio jugador (el farol): la camara se acerca a 'punto' desde su posicion actual, sin ocultar las manos.</summary>
    public IEnumerator Acercarse(JugadorControl j, Vector3 punto, float distancia, Vector3 desplazamientoVista, float duracion = 0.7f)
    {
        jugador = j;
        cam = j.GetComponentInChildren<Camera>();
        if (cam == null) yield break;
        camT = cam.transform; padre = camT.parent;
        localPos = camT.localPosition; localRot = camT.localRotation;
        EnCurso = true;
        j.controlBloqueado = true;
        Vector3 desde = camT.position;
        Vector3 haciaFarol = (punto - desde).normalized;
        Vector3 destino = punto - haciaFarol * distancia + camT.TransformDirection(desplazamientoVista);
        Quaternion rotDestino = Quaternion.LookRotation(punto - destino, Vector3.up);
        Quaternion r0 = camT.rotation;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / duracion);
            camT.SetPositionAndRotation(Vector3.Lerp(desde, destino, e), Quaternion.Slerp(r0, rotDestino, e));
            yield return null;
        }
        camT.SetPositionAndRotation(destino, rotDestino);
    }

    /// <summary>Entra al plano: lleva la camara hasta ver 'centro' (con 'radio' = tamano de lo que hay que encuadrar). Termina cuando llega.</summary>
    public IEnumerator Entrar(JugadorControl j, Vector3 centro, float radio, Transform raiz = null, float duracion = 0.9f)
    {
        jugador = j;
        cam = j.GetComponentInChildren<Camera>();
        if (cam == null) yield break;
        camT = cam.transform; padre = camT.parent;
        localPos = camT.localPosition; localRot = camT.localRotation;
        EnCurso = true;
        j.controlBloqueado = true;
        if (j.brazos != null) j.brazos.gameObject.SetActive(false);        // sin manos en el plano

        // volumen de todo el objeto (base y cabeza): por aqui no puede pasar la camara
        raizObjeto = raiz;
        hayCuerpo = false;
        if (raiz != null)
            foreach (var r in raiz.GetComponentsInChildren<Renderer>())
            { if (!hayCuerpo) { cuerpo = r.bounds; hayCuerpo = true; } else cuerpo.Encapsulate(r.bounds); }

        // angulo: se prueban varios lados (empezando por el del jugador) hasta hallar uno despejado, a la distancia justa
        Vector3 desdeJugador = Vector3.ProjectOnPlane(camT.position - centro, Vector3.up);
        if (desdeJugador.sqrMagnitude < 0.01f) desdeJugador = -j.transform.forward;
        desdeJugador.Normalize();
        float rBase = hayCuerpo ? Mathf.Max(cuerpo.extents.x, cuerpo.extents.z) : radio;
        float dist0 = Mathf.Max(2.6f, Mathf.Max(radio, rBase) * 2.4f + 0.6f);
        float[] giros = { 35f, -35f, 70f, -70f, 105f, -105f, 140f, -140f, 0f, 180f };
        float[] alturas = { 0.38f, 0.22f, 0.6f };
        float[] escalas = { 1f, 1.35f, 0.8f };
        Vector3 destino = centro + (desdeJugador + Vector3.up * 0.38f).normalized * dist0;
        bool hallado = false;
        foreach (float esc in escalas)
        {
            foreach (float alt in alturas)
                foreach (float giro in giros)
                {
                    Vector3 horiz = Quaternion.AngleAxis(giro, Vector3.up) * desdeJugador;
                    Vector3 dir = (horiz + Vector3.up * alt).normalized;
                    Vector3 cand = centro + dir * dist0 * esc;
                    if (Despejado(cand, centro, rBase)) { destino = cand; hallado = true; break; }
                }
            if (hallado) break;
        }
        Quaternion rotDestino = Quaternion.LookRotation(centro - destino, Vector3.up);

        Vector3 p0 = camT.position; Quaternion r0 = camT.rotation;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / duracion);
            Vector3 q = Vector3.Lerp(p0, destino, e);
            camT.SetPositionAndRotation(Vector3.Lerp(q, Despejar(q), Mathf.Clamp01(e * 3f)), Quaternion.Slerp(r0, rotDestino, e));
            yield return null;
        }
        camT.SetPositionAndRotation(destino, rotDestino);
    }

    bool EsDelObjeto(Collider c) => raizObjeto != null && c.transform.IsChildOf(raizObjeto);

    /// <summary>punto sin geometria alrededor y con vista libre hasta el objeto (los colliders del propio objeto no cuentan como obstaculo de la vista)</summary>
    bool Despejado(Vector3 p, Vector3 centro, float rObjeto)
    {
        foreach (var c in Physics.OverlapSphere(p, 0.45f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(jugador.transform)) return false;
        Vector3 dir = (centro - p); float d = dir.magnitude; dir /= Mathf.Max(d, 1e-3f);
        foreach (var h in Physics.SphereCastAll(p, 0.2f, dir, d, ~0, QueryTriggerInteraction.Ignore))
            if (!EsDelObjeto(h.collider) && !h.collider.transform.IsChildOf(jugador.transform)) return false;
        return true;
    }

    /// <summary>saca el punto del volumen del objeto (margen de 0.45 m): evita atravesar la torre al ir de un sitio a otro o al acercarse</summary>
    Vector3 Despejar(Vector3 p)
    {
        if (!hayCuerpo) return p;
        Bounds b = cuerpo; b.Expand(new Vector3(0.9f, 0.5f, 0.9f));
        if (!b.Contains(p)) return p;
        Vector3 f = new Vector3(p.x - b.center.x, 0f, p.z - b.center.z);
        if (f.sqrMagnitude < 1e-4f) f = Vector3.ProjectOnPlane(camT.forward, Vector3.up);
        f.Normalize();
        float radio = Mathf.Max(b.extents.x, b.extents.z);
        Vector3 fuera = new Vector3(b.center.x, p.y, b.center.z) + f * radio;
        // sube por encima del objeto si estaria mas cerca salir por arriba
        float porArriba = b.max.y - p.y;
        if (porArriba < 0.6f) return new Vector3(p.x, b.max.y + 0.05f, p.z);
        return fuera;
    }

    /// <summary>Temblor corto de la camara (ya en plano), p. ej. al acertar</summary>
    public IEnumerator Sacudir(float duracion, float amplitud)
    {
        if (!EnCurso) yield break;
        Vector3 pos = camT.position;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float k = 1f - t / duracion;
            Vector3 off = new Vector3(Mathf.PerlinNoise(t * 38f, 1f) - 0.5f, Mathf.PerlinNoise(t * 38f, 7f) - 0.5f, Mathf.PerlinNoise(t * 38f, 13f) - 0.5f) * 2f * amplitud * k;
            camT.position = pos + camT.TransformDirection(off);
            yield return null;
        }
        camT.position = pos;
    }

    /// <summary>Mueve la camara (ya en plano) hacia otro punto de interes, p. ej. la roca que se abre.</summary>
    public IEnumerator Mirar(Vector3 punto, float duracion = 1.4f)
    {
        if (!EnCurso) yield break;
        Quaternion r0 = camT.rotation, r1 = Quaternion.LookRotation(punto - camT.position, Vector3.up);
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            camT.rotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, t / duracion));
            yield return null;
        }
    }

    /// <summary>Un empujon lento hacia el centro mientras dura el plano (da vida a la toma)</summary>
    public IEnumerator Acercar(Vector3 centro, float metros, float duracion)
    {
        if (!EnCurso) yield break;
        Vector3 p0 = camT.position, p1 = Vector3.MoveTowards(p0, centro, metros);
        for (float t = 0f; t < duracion && EnCurso; t += Time.deltaTime)
        {
            camT.position = Despejar(Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, t / duracion)));
            yield return null;
        }
    }

    public IEnumerator Salir(float duracion = 0.8f)
    {
        if (!EnCurso) yield break;
        Vector3 p0 = camT.position; Quaternion r0 = camT.rotation;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / duracion);
            // el destino se recalcula cada fotograma: es la cabeza, que no se mueve pero asi no hay saltos si algo la toca
            Vector3 q = Vector3.Lerp(p0, padre.TransformPoint(localPos), e);
            camT.SetPositionAndRotation(Vector3.Lerp(q, Despejar(q), Mathf.Clamp01((1f - e) * 3f)), Quaternion.Slerp(r0, padre.rotation * localRot, e));
            yield return null;
        }
        camT.localPosition = localPos; camT.localRotation = localRot;
        if (jugador.brazos != null && !jugador.brazos.gameObject.activeSelf) jugador.brazos.gameObject.SetActive(true);
        jugador.controlBloqueado = false;
        EnCurso = false;
    }
}
