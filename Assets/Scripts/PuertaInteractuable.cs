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

    public void Configurar(Vector3 eje, Bounds limites)
    {
        ejeApertura = eje.normalized;
        rotacionCerrada = transform.rotation;

        BoxCollider colision = gameObject.AddComponent<BoxCollider>();
        colision.center = transform.InverseTransformPoint(limites.center);
        colision.size = transform.InverseTransformVector(limites.size);
        colision.size = new Vector3(
            Mathf.Max(0.05f, Mathf.Abs(colision.size.x)),
            Mathf.Max(0.05f, Mathf.Abs(colision.size.y)),
            Mathf.Max(0.05f, Mathf.Abs(colision.size.z)));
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
