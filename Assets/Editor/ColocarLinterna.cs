using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pone en la escena la sala de la linterna nueva (Linterna_Faro.fbx, hecha con blender/scripts/linterna_v1.py): descansillo ancho,
/// vidrios transparentes, lente, pedestal y palanca. Rebaja el muro de la linterna y oculta los vidrios opacos antiguos.
/// Se puede ejecutar las veces que haga falta.
/// </summary>
public static class ColocarLinterna
{
    const string Modelo = "Assets/Models/Faro/Linterna_Faro.fbx";
    const string Materiales = "Assets/Materials/Faro/";
    const string Carpeta = "Assets/Models/Faro/Colisiones";
    const float Corte = 47.35f;
    static readonly Vector2 EjeTorre = new Vector2(6.64f, -89.52f);

    [MenuItem("Faro/Importar/Colocar la sala de la linterna")]
    public static void Colocar()
    {
        var cabana = GameObject.Find("Faro_Cabana");
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
        if (cabana == null || fbx == null) { Debug.LogError("[Faro] Falta la cabana o el modelo de la linterna."); return; }

        var vidrio = Material_("M_Linterna_Vidrio", new Color(1f, 1f, 1f, 1f), 0f, 0.93f);
        vidrio.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Faro/Vidrio_Lluvia.png"));
        Transparente(vidrio);
        // sin brillos puntuales: cada luz dejaba un redondel flotando en el pano
        vidrio.SetFloat("_SpecularHighlights", 0f);
        vidrio.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        var lente = Material_("M_Lente_Cristal", new Color(0.55f, 0.75f, 0.68f, 0.30f), 0f, 0.96f);
        Transparente(lente);
        lente.EnableKeyword("_EMISSION");
        lente.SetColor("_EmissionColor", Color.black);
        var laton = Material_("M_Linterna_Laton", new Color(0.55f, 0.40f, 0.17f, 1f), 0.8f, 0.55f);
        var llama = Material_("M_Lente_Llama", new Color(1f, 0.8f, 0.45f, 1f), 0f, 0.3f);
        llama.EnableKeyword("_EMISSION");
        llama.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.32f) * 5f);
        llama.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        var hierro = AssetDatabase.LoadAssetAtPath<Material>(Materiales + "M_Trampilla_Hierro.mat");

        var previo = cabana.transform.Find("Linterna_Faro");
        if (previo != null) Object.DestroyImmediate(previo.gameObject);
        var nuevo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, cabana.scene);
        nuevo.name = "Linterna_Faro";
        nuevo.transform.SetParent(cabana.transform, true);
        foreach (var r in nuevo.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.name;
            r.sharedMaterial = n == "Linterna_Vidrio" ? vidrio : n == "Lente_Cristal" ? lente : n == "Lente_Llama" ? llama
                : n == "Lente_Aros" || n == "Palanca_Faro" ? laton : hierro;
            if (n == "Linterna_Vidrio" || n == "Lente_Cristal" || n == "Lente_Llama") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (n != "Lente_Cristal" && n != "Lente_Aros" && n != "Lente_Llama" && n != "Palanca_Faro" && r.GetComponent<MeshCollider>() == null)
                r.gameObject.AddComponent<MeshCollider>();
            if (n == "Lente_Llama") r.enabled = false;                // apagado hasta accionar la palanca
        }

        foreach (var t in cabana.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Escalera_Torre_Descansillo") { t.gameObject.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject); }
            if (t.name == "Cylinder.056" || t.name == "Cylinder.058")
            {
                // el 058 conserva su hijo de colision (impide salir de la sala); el 056 era la caja opaca del centro
                var r = t.GetComponent<MeshRenderer>();
                if (r != null) { r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
                var c = t.GetComponent<Collider>();
                if (c != null && t.name == "Cylinder.056") { c.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
            }
            // la pieza de colision del vidrio antiguo tambien se dibujaba (opaca, a la altura de la lampara): solo debe frenar
            if (t.name == "Colision_Interior" && t.parent != null && t.parent.name == "Cylinder.058")
            {
                var r = t.GetComponent<MeshRenderer>();
                if (r != null) { r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
            }
            if (t.name == "Cube.010") RebajarMuro(t);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cabana.scene);
        Debug.Log("[Faro] Sala de la linterna colocada.");
    }

    static Material Material_(string nombre, Color color, float metal, float liso)
    {
        var ruta = Materiales + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", liso);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Transparente(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.SetShaderPassEnabled("DepthOnly", false);
    }

    // ---------------------------------------------------------------- muro de la linterna a media altura

    struct Vertice
    {
        public Vector3 p, n; public Vector4 t; public Vector2 uv, uv2;
        public static Vertice Mezcla(Vertice a, Vertice b, float k) => new Vertice
        {
            p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Slerp(a.n, b.n, k), t = Vector4.Lerp(a.t, b.t, k),
            uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k)
        };
    }

    static void RebajarMuro(Transform t)
    {
        var hechas = new Dictionary<Mesh, Mesh>();
        var filtro = t.GetComponent<MeshFilter>();
        var colision = t.GetComponent<MeshCollider>();
        if (filtro != null) { filtro.sharedMesh = Rebajada(filtro.sharedMesh, t, "Linterna_Muro", hechas); PrefabUtility.RecordPrefabInstancePropertyModifications(filtro); }
        if (colision != null) { colision.sharedMesh = Rebajada(colision.sharedMesh, t, "Linterna_Muro_col", hechas); PrefabUtility.RecordPrefabInstancePropertyModifications(colision); }
    }

    static Mesh Rebajada(Mesh origen, Transform t, string nombre, Dictionary<Mesh, Mesh> hechas)
    {
        if (hechas.TryGetValue(origen, out var ya)) return ya;
        if (AssetDatabase.GetAssetPath(origen).StartsWith(Carpeta + "/Linterna_Muro")) return origen;

        var p = origen.vertices; var n = origen.normals; var tg = origen.tangents; var uv = origen.uv; var uv2 = origen.uv2;
        // piezas sueltas de la malla (uniendo vertices que ocupan el mismo sitio)
        var padre = new int[p.Length];
        for (int i = 0; i < p.Length; i++) padre[i] = i;
        int Raiz(int a) { while (padre[a] != a) a = padre[a] = padre[padre[a]]; return a; }
        var sitios = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < p.Length; i++)
        {
            var k = Vector3Int.RoundToInt(t.TransformPoint(p[i]) * 1000f);
            if (sitios.TryGetValue(k, out int j)) padre[Raiz(i)] = Raiz(j); else sitios[k] = i;
        }
        for (int s = 0; s < origen.subMeshCount; s++)
        {
            var ind = origen.GetTriangles(s);
            for (int i = 0; i < ind.Length; i += 3) { padre[Raiz(ind[i + 1])] = Raiz(ind[i]); padre[Raiz(ind[i + 2])] = Raiz(ind[i]); }
        }
        var medidas = new Dictionary<int, Vector4>();        // radio min, radio max, y min, y max
        for (int i = 0; i < p.Length; i++)
        {
            var w = t.TransformPoint(p[i]);
            float r = Vector2.Distance(new Vector2(w.x, w.z), EjeTorre);
            int q = Raiz(i);
            var m = medidas.TryGetValue(q, out var v) ? v : new Vector4(99f, 0f, 999f, 0f);
            medidas[q] = new Vector4(Mathf.Min(m.x, r), Mathf.Max(m.y, r), Mathf.Min(m.z, w.y), Mathf.Max(m.w, w.y));
        }
        bool EsMuro(int i)
        {
            var m = medidas[Raiz(i)];
            return m.x > 4.3f && m.y < 5.7f && m.z > 46.4f && m.w > 48.5f && m.w < 49.5f;
        }

        Vertice V(int i) => new Vertice
        {
            p = p[i], n = n.Length > 0 ? n[i] : Vector3.up, t = tg.Length > 0 ? tg[i] : Vector4.zero,
            uv = uv.Length > 0 ? uv[i] : Vector2.zero, uv2 = uv2.Length > 0 ? uv2[i] : Vector2.zero
        };
        var vertices = new List<Vertice>();
        var submallas = new List<List<int>>();
        int cortados = 0;
        for (int s = 0; s < origen.subMeshCount; s++)
        {
            var ind = origen.GetTriangles(s);
            var destino = new List<int>();
            for (int i = 0; i < ind.Length; i += 3)
            {
                var entrada = new[] { V(ind[i]), V(ind[i + 1]), V(ind[i + 2]) };
                var salida = new List<Vertice>(4);
                if (!EsMuro(ind[i])) salida.AddRange(entrada);
                else
                {
                    cortados++;
                    for (int k = 0; k < 3; k++)
                    {
                        Vertice a = entrada[k], b = entrada[(k + 1) % 3];
                        float fa = Corte - t.TransformPoint(a.p).y, fb = Corte - t.TransformPoint(b.p).y;     // positivo = se queda
                        if (fa >= 0f) salida.Add(a);
                        if ((fa >= 0f) != (fb >= 0f)) salida.Add(Vertice.Mezcla(a, b, fa / (fa - fb)));
                    }
                }
                for (int k = 2; k < salida.Count; k++)
                {
                    destino.Add(vertices.Count); vertices.Add(salida[0]);
                    destino.Add(vertices.Count); vertices.Add(salida[k - 1]);
                    destino.Add(vertices.Count); vertices.Add(salida[k]);
                }
            }
            submallas.Add(destino);
        }

        var malla = new Mesh { name = nombre, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        malla.SetVertices(vertices.ConvertAll(v => v.p));
        if (n.Length > 0) malla.SetNormals(vertices.ConvertAll(v => v.n));
        if (tg.Length > 0) malla.SetTangents(vertices.ConvertAll(v => v.t));
        if (uv.Length > 0) malla.SetUVs(0, vertices.ConvertAll(v => v.uv));
        if (uv2.Length > 0) malla.SetUVs(1, vertices.ConvertAll(v => v.uv2));
        malla.subMeshCount = submallas.Count;
        for (int s = 0; s < submallas.Count; s++) malla.SetTriangles(submallas[s], s);
        malla.RecalculateBounds();
        AssetDatabase.CreateAsset(malla, Carpeta + "/" + nombre + ".asset");
        Debug.Log("[Faro] Muro rebajado: " + cortados + " triangulos revisados en " + nombre);
        hechas[origen] = malla;
        return malla;
    }
}
