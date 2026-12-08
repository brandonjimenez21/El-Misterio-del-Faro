using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

static class PuertasFaro
{
    sealed class ConfiguracionPuerta
    {
        public string nombre;
        public string[] piezas;
        public bool trampilla;
    }

    static readonly ConfiguracionPuerta[] Configuraciones =
    {
        new ConfiguracionPuerta
        {
            nombre = "Puerta_Principal",
            piezas = new[] { "PuertaVar2_Cuerpo", "PuertaVar2_Tablas", "PuertaVar2_Herraje", "PuertaVar2_Clavos" }
        },
        new ConfiguracionPuerta
        {
            nombre = "Trampilla",
            piezas = new[] { "Trampilla_Placa", "Trampilla_Herrajes" },
            trampilla = true
        },
        new ConfiguracionPuerta
        {
            nombre = "Puerta_Caldera",
            piezas = new[] { "Caldera_PuertaFuego" }
        }
    };

    public static void ConfigurarPuertas()
    {
        Scene escena = SceneManager.GetActiveScene();
        bool encontroModelo = false;
        foreach (GameObject raiz in escena.GetRootGameObjects())
        {
            Transform[] transforms = raiz.GetComponentsInChildren<Transform>(true);
            foreach (Transform modelo in transforms)
            {
                if (modelo.name != "Faro_Cabana" && modelo.name != "Puzle3_InteriorFaro") continue;
                encontroModelo = true;

                foreach (ConfiguracionPuerta configuracion in Configuraciones)
                {
                    if (modelo.name == "Faro_Cabana" && configuracion.nombre == "Puerta_Caldera") continue;
                    if (modelo.name == "Puzle3_InteriorFaro" && configuracion.nombre != "Puerta_Caldera") continue;
                    CrearPuerta(modelo, configuracion);
                }
            }
        }

        if (!encontroModelo)
            Debug.LogError($"No se encontraron los modelos del faro en la escena {escena.name}.");
    }

    static void CrearPuerta(Transform modelo, ConfiguracionPuerta configuracion)
    {
        var nombresPiezas = new HashSet<string>(configuracion.piezas);
        var piezas = new List<Transform>();
        foreach (Transform pieza in modelo.GetComponentsInChildren<Transform>(true))
            if (nombresPiezas.Contains(pieza.name))
                piezas.Add(pieza);

        if (piezas.Count == 0)
        {
            Debug.LogError($"No se encontraron piezas para {configuracion.nombre} bajo {modelo.name}.", modelo);
            return;
        }

        var piezasSeleccionadas = new HashSet<Transform>(piezas);
        piezas.RemoveAll(pieza =>
        {
            for (Transform padre = pieza.parent; padre != null && padre != modelo; padre = padre.parent)
                if (piezasSeleccionadas.Contains(padre))
                    return true;
            return false;
        });

        Renderer[] renderers = ObtenerRenderers(piezas);
        if (renderers.Length == 0)
        {
            Debug.LogError($"Las piezas de {configuracion.nombre} no tienen renderers.", modelo);
            return;
        }

        Bounds limites = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            limites.Encapsulate(renderers[i].bounds);

        Vector3 ejeApertura;
        Vector3 bisagra = ObtenerBisagra(limites, configuracion.trampilla, out ejeApertura);
        // trampilla: la bisagra va en el canto de la placa que da a la columna (donde estan los herrajes) y se abre hacia arriba
        if (configuracion.trampilla)
        {
            Vector3 centroPlaca = piezas.Find(p => p.name == "Trampilla_Placa").GetComponent<Renderer>().bounds.center;
            bisagra = centroPlaca - SubidaTrampilla.Fuera * 0.74f;
            ejeApertura = Vector3.Cross(SubidaTrampilla.Fuera, Vector3.up).normalized;
        }
        var pivote = new GameObject(configuracion.nombre + "_Pivote");
        SceneManager.MoveGameObjectToScene(pivote, modelo.gameObject.scene);
        Quaternion giro = Quaternion.identity;
        // La puerta de madera esta girada respecto a los ejes del mundo: la bisagra sale de la orientacion de su propia tabla,
        // no de la caja alineada con el mundo (que la dejaba fuera del plano de la puerta y se abria mal).
        if (configuracion.nombre == "Puerta_Principal")
            BisagraDeLaHoja(piezas, ref bisagra, ref giro);
        // la trampilla esta girada: el pivote toma su orientacion para que la caja de colision no sobresalga en las esquinas
        if (configuracion.trampilla)
            giro = Quaternion.LookRotation(SubidaTrampilla.Fuera, Vector3.up);
        pivote.transform.SetPositionAndRotation(bisagra, giro);
        foreach (Transform pieza in piezas)
            pieza.SetParent(pivote.transform, true);

        PuertaInteractuable puerta = pivote.AddComponent<PuertaInteractuable>();
        puerta.Configurar(ejeApertura, renderers);
        if (configuracion.trampilla)
        {
            // la malla de la placa viene girada dentro de su propia caja: la colision se mide a mano (1,5 x 1,5 m)
            BoxCollider caja = pivote.GetComponent<BoxCollider>();
            Vector3 centro = piezas.Find(p => p.name == "Trampilla_Placa").GetComponent<Renderer>().bounds.center;
            caja.center = pivote.transform.InverseTransformPoint(centro);
            caja.size = new Vector3(1.5f, 0.07f, 1.5f);
        }
        Debug.Log($"Puerta interactuable configurada: {configuracion.nombre}.", pivote);
        Physics.SyncTransforms();
    }

    /// <summary>Bisagra en el canto de la hoja (el lado de los herrajes) y pivote orientado como ella.</summary>
    static void BisagraDeLaHoja(List<Transform> piezas, ref Vector3 bisagra, ref Quaternion giro)
    {
        Transform cuerpo = piezas.Find(p => p.name == "PuertaVar2_Cuerpo");
        Transform herraje = piezas.Find(p => p.name == "PuertaVar2_Herraje");
        Renderer hoja = cuerpo != null ? cuerpo.GetComponent<Renderer>() : null;
        if (hoja == null) return;

        Vector3 ancho = Vector3.ProjectOnPlane(cuerpo.right, Vector3.up).normalized;
        float medio = Mathf.Abs(cuerpo.TransformVector(new Vector3(hoja.localBounds.extents.x, 0f, 0f)).magnitude);
        Vector3 centro = hoja.bounds.center;
        Renderer hierro = herraje != null ? herraje.GetComponent<Renderer>() : null;
        if (hierro != null && Vector3.Dot(hierro.bounds.center - centro, ancho) < 0f) ancho = -ancho;
        bisagra = centro + ancho * medio;
        giro = Quaternion.LookRotation(Vector3.Cross(ancho, Vector3.up), Vector3.up);
    }

    static Renderer[] ObtenerRenderers(List<Transform> piezas)
    {
        var renderers = new List<Renderer>();
        var vistos = new HashSet<Renderer>();
        foreach (Transform pieza in piezas)
            foreach (Renderer renderer in pieza.GetComponentsInChildren<Renderer>(true))
                if (vistos.Add(renderer))
                    renderers.Add(renderer);
        return renderers.ToArray();
    }

    static Vector3 ObtenerBisagra(Bounds limites, bool trampilla, out Vector3 ejeApertura)
    {
        if (!trampilla)
        {
            ejeApertura = Vector3.up;
            if (limites.size.x >= limites.size.z)
                return new Vector3(limites.min.x, limites.center.y, limites.center.z);
            return new Vector3(limites.center.x, limites.center.y, limites.min.z);
        }

        if (limites.size.x >= limites.size.z)
        {
            ejeApertura = Vector3.forward;
            return new Vector3(limites.min.x, limites.center.y, limites.center.z);
        }

        ejeApertura = Vector3.right;
        return new Vector3(limites.center.x, limites.center.y, limites.min.z);
    }
}
