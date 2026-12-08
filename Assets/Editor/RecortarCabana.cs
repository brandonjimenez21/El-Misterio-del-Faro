using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// El tejado, las vigas y la pared de tablas de la cabana se metian dentro de la torre y se veian al cruzar la puerta de madera.
/// Recorta de esas mallas (la que se dibuja y la de colision) todo lo que queda dentro del muro redondo.
/// </summary>
public static class RecortarCabana
{
    static readonly Vector2 Eje = new Vector2(6.77f, -89.5f);
    const float Radio = 7.6f;             // algo menos que la cara interior del muro (7,7 m)
    const float LadoMaximo = 0.45f;       // los triangulos grandes se parten antes de cortar para seguir la curva
    const string Carpeta = "Assets/Models/Faro/Colisiones";

    struct Vertice
    {
        public Vector3 p, n; public Vector4 t; public Vector2 uv, uv2; public Color c;
        public static Vertice Mezcla(Vertice a, Vertice b, float k) => new Vertice
        {
            p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Slerp(a.n, b.n, k), t = Vector4.Lerp(a.t, b.t, k),
            uv = Vector2.Lerp(a.uv, b.uv, k), uv2 = Vector2.Lerp(a.uv2, b.uv2, k), c = Color.Lerp(a.c, b.c, k)
        };
    }

    [MenuItem("Faro/Importar/Recortar la cabana dentro de la torre")]
    public static void Recortar()
    {
        var cabana = GameObject.Find("Faro_Cabana");
        if (cabana == null) { Debug.LogError("[Faro] No esta Faro_Cabana en la escena."); return; }
        var hechas = new Dictionary<Mesh, Mesh>();
        int cambios = 0;
        foreach (var t in cabana.GetComponentsInChildren<Transform>(true))
        {
            if (t.name != "Cube.061" && t.name != "Cube.080" && t.name != "Faro_Plane.004") continue;
            foreach (var parte in t.GetComponentsInChildren<Transform>(true))
            {
                var filtro = parte.GetComponent<MeshFilter>();
                var colision = parte.GetComponent<MeshCollider>();
                if (filtro != null && filtro.sharedMesh != null)
                {
                    filtro.sharedMesh = Cortada(filtro.sharedMesh, parte, t.name + "_" + parte.name, hechas);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filtro);
                    cambios++;
                }
                if (colision != null && colision.sharedMesh != null)
                {
                    colision.sharedMesh = Cortada(colision.sharedMesh, parte, t.name + "_" + parte.name + "_col", hechas);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(colision);
                    cambios++;
                }
            }
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cabana.scene);
        Debug.Log($"[Faro] Cabana recortada dentro de la torre ({cambios} mallas).");
    }

    static Mesh Cortada(Mesh origen, Transform t, string nombre, Dictionary<Mesh, Mesh> hechas)
    {
        if (hechas.TryGetValue(origen, out var ya)) return ya;
        if (AssetDatabase.GetAssetPath(origen).StartsWith(Carpeta + "/Recorte_")) return origen;      // ya estaba recortada

        var p = origen.vertices; var n = origen.normals; var tg = origen.tangents; var uv = origen.uv; var uv2 = origen.uv2; var col = origen.colors;
        Vertice V(int i) => new Vertice
        {
            p = p[i], n = n.Length > 0 ? n[i] : Vector3.up, t = tg.Length > 0 ? tg[i] : Vector4.zero,
            uv = uv.Length > 0 ? uv[i] : Vector2.zero, uv2 = uv2.Length > 0 ? uv2[i] : Vector2.zero, c = col.Length > 0 ? col[i] : Color.white
        };
        float Fuera(Vertice v)
        {
            var w = t.TransformPoint(v.p);
            return Vector2.Distance(new Vector2(w.x, w.z), Eje) - Radio;        // negativo = dentro de la torre
        }

        var vertices = new List<Vertice>();
        var submallas = new List<List<int>>();

        void Triangulo(List<int> destino, Vertice a, Vertice b, Vertice c, int nivel)
        {
            Vector3 wa = t.TransformPoint(a.p), wb = t.TransformPoint(b.p), wc = t.TransformPoint(c.p);
            float ab = (wa - wb).magnitude, bc = (wb - wc).magnitude, ca = (wc - wa).magnitude;
            float mayor = Mathf.Max(ab, Mathf.Max(bc, ca));
            float distancia = Vector2.Distance(new Vector2(wa.x, wa.z), Eje);
            if (distancia - mayor > Radio) { Anadir(destino, a, b, c); return; }              // lejos: se queda entero
            if (mayor > LadoMaximo && nivel < 14)
            {
                if (ab >= bc && ab >= ca) { var m = Vertice.Mezcla(a, b, 0.5f); Triangulo(destino, a, m, c, nivel + 1); Triangulo(destino, m, b, c, nivel + 1); }
                else if (bc >= ca) { var m = Vertice.Mezcla(b, c, 0.5f); Triangulo(destino, a, b, m, nivel + 1); Triangulo(destino, a, m, c, nivel + 1); }
                else { var m = Vertice.Mezcla(c, a, 0.5f); Triangulo(destino, a, b, m, nivel + 1); Triangulo(destino, m, b, c, nivel + 1); }
                return;
            }
            // recorte del triangulo contra el borde
            var entrada = new[] { a, b, c };
            var salida = new List<Vertice>(4);
            for (int i = 0; i < 3; i++)
            {
                Vertice u = entrada[i], v = entrada[(i + 1) % 3];
                float fu = Fuera(u), fv = Fuera(v);
                if (fu >= 0f) salida.Add(u);
                if ((fu >= 0f) != (fv >= 0f)) salida.Add(Vertice.Mezcla(u, v, fu / (fu - fv)));
            }
            for (int i = 2; i < salida.Count; i++) Anadir(destino, salida[0], salida[i - 1], salida[i]);
        }

        void Anadir(List<int> destino, Vertice a, Vertice b, Vertice c)
        {
            destino.Add(vertices.Count); vertices.Add(a);
            destino.Add(vertices.Count); vertices.Add(b);
            destino.Add(vertices.Count); vertices.Add(c);
        }

        for (int s = 0; s < origen.subMeshCount; s++)
        {
            var indices = origen.GetTriangles(s);
            var destino = new List<int>();
            for (int i = 0; i < indices.Length; i += 3) Triangulo(destino, V(indices[i]), V(indices[i + 1]), V(indices[i + 2]), 0);
            submallas.Add(destino);
        }

        var malla = new Mesh { name = "Recorte_" + nombre, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        malla.SetVertices(vertices.ConvertAll(v => v.p));
        if (n.Length > 0) malla.SetNormals(vertices.ConvertAll(v => v.n));
        if (tg.Length > 0) malla.SetTangents(vertices.ConvertAll(v => v.t));
        if (uv.Length > 0) malla.SetUVs(0, vertices.ConvertAll(v => v.uv));
        if (uv2.Length > 0) malla.SetUVs(1, vertices.ConvertAll(v => v.uv2));
        if (col.Length > 0) malla.SetColors(vertices.ConvertAll(v => v.c));
        malla.subMeshCount = submallas.Count;
        for (int s = 0; s < submallas.Count; s++) malla.SetTriangles(submallas[s], s);
        malla.RecalculateBounds();

        AssetDatabase.CreateAsset(malla, Carpeta + "/Recorte_" + nombre + ".asset");
        hechas[origen] = malla;
        return malla;
    }
}
