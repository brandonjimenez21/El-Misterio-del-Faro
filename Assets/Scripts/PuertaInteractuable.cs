using System.Collections;
using UnityEngine;

public sealed class PuertaInteractuable : MonoBehaviour, IInteractuable, IInteractuableConTexto
{
    const float AnguloApertura = 90f;
    const float DuracionAnimacion = 0.55f;

    Vector3 ejeApertura;
    Quaternion rotacionCerrada;
    bool abierta;
    Coroutine animacion;

    public string TextoInteraccion => abierta ? "Pulsa E para cerrar" : "Pulsa E para abrir";
    public bool EstaAnimando => animacion != null;

    public void Configurar(Vector3 eje, Renderer[] piezas)
    {
        ejeApertura = eje.normalized;
        rotacionCerrada = transform.rotation;

        // caja de colision medida en los ejes del pivote, para que quede ceñida aunque la puerta este girada
        Bounds limites = default;
        bool hay = false;
        foreach (Renderer pieza in piezas)
        {
            Bounds local = pieza.localBounds;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 esquina = local.center + Vector3.Scale(local.extents, new Vector3(x, y, z));
                Vector3 punto = transform.InverseTransformPoint(pieza.transform.TransformPoint(esquina));
                if (!hay) { limites = new Bounds(punto, Vector3.zero); hay = true; }
                else limites.Encapsulate(punto);
            }
        }

        BoxCollider colision = gameObject.AddComponent<BoxCollider>();
        colision.center = limites.center;
        colision.size = Vector3.Max(limites.size, Vector3.one * 0.05f);
    }

    public void Interactuar(JugadorControl jugador)
    {
        if (animacion != null) return;
        if (abierta) Cerrar();
        else Abrir();
    }

    public void Abrir()
    {
        if (abierta && animacion == null) return;
        if (animacion != null) StopCoroutine(animacion);
        abierta = true;
        animacion = StartCoroutine(Animar());
    }

    public void Cerrar()
    {
        if (!abierta && animacion == null) return;
        if (animacion != null) StopCoroutine(animacion);
        abierta = false;
        animacion = StartCoroutine(Animar());
    }

    IEnumerator Animar()
    {
        Quaternion inicio = transform.rotation;
        Quaternion destino = abierta
            ? Quaternion.AngleAxis(AnguloApertura, ejeApertura) * rotacionCerrada
            : rotacionCerrada;
        float transcurrido = 0f;

        while (transcurrido < DuracionAnimacion)
        {
            transcurrido += Time.deltaTime;
            float progreso = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(transcurrido / DuracionAnimacion));
            transform.rotation = Quaternion.Slerp(inicio, destino, progreso);
            yield return null;
        }

        transform.rotation = destino;
        animacion = null;
    }
}
