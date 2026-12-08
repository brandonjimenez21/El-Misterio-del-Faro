using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pared del retrato: pone el retrato familiar en el cuadro torcido (quitando las formas sueltas que traia), centra la mesa bajo el
/// y lleva el reloj a su derecha. Las posiciones son absolutas: se puede ejecutar las veces que haga falta.
/// </summary>
public static class AcomodarSalon
{
    const string Carpeta = "Assets/Models/Faro/Colisiones";
    const string Textura = "Assets/Textures/Pistas/Retrato_Familia.png";
    const string Material_ = "Assets/Materials/Faro/M_Retrato_Familia.mat";

    [MenuItem("Faro/Importar/Acomodar la pared del retrato")]
    public static void Acomodar()
    {
        var cuadro = GameObject.Find("Cuadro_Torcido");
        if (cuadro == null) { Debug.LogError("[Faro] No esta Cuadro_Torcido en la escena."); return; }
        PonerRetrato(cuadro);

        // a la derecha del retrato, mirando la pared
        Vector3 derecha = new Vector3(-0.8f, 0f, -0.6f).normalized;
        Mover("Mesa_Trabajo", new Vector3(1.620f, 7.338f, -96.930f) + derecha * 2.5f);
        Mover("Caja_Cerillas", new Vector3(1.185f, 8.419f, -97.465f) + derecha * 2.5f);
        Mover("Taza_Derramada", new Vector3(0.717f, 8.388f, -97.398f) + derecha * 2.5f);
        Mover("Lampara_Mesas", new Vector3(0.50f, 11.00f, -97.20f) + derecha * 2.5f);

        Vector3 reloj = new Vector3(2.268f, 9.609f, -97.794f);
        Vector3 nuevo = reloj + derecha * 4.15f;
        var agujas = new[] { "Reloj_Manecilla_Hora", "Reloj_Manecilla_Minutero" };
        var relativas = new[] { new Vector3(2.241f, 9.609f, -97.758f) - reloj, new Vector3(2.232f, 9.609f, -97.746f) - reloj };
        Mover("Reloj_Pared", nuevo);
        for (int i = 0; i < agujas.Length; i++) Mover(agujas[i], nuevo + relativas[i]);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cuadro.scene);
        Debug.Log("[Faro] Pared del retrato acomodada.");
    }

    static void Mover(string nombre, Vector3 posicion)
    {
        var go = GameObject.Find(nombre);
        if (go == null) { Debug.LogWarning("[Faro] No encontre " + nombre); return; }
        go.transform.position = posicion;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
    }

    static void PonerRetrato(GameObject cuadro)
    {
        var filtro = cuadro.GetComponent<MeshFilter>();
        if (!AssetDatabase.GetAssetPath(filtro.sharedMesh).StartsWith(Carpeta))
        {
            filtro.sharedMesh = SinAdornos(filtro.sharedMesh);
            PrefabUtility.RecordPrefabInstancePropertyModifications(filtro);
        }

        var textura = AssetDatabase.LoadAssetAtPath<Texture2D>(Textura);
        var material = AssetDatabase.LoadAssetAtPath<Material>(Material_);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, Material_);
        }
        material.SetTexture("_BaseMap", textura);
        material.SetFloat("_Smoothness", 0.18f);
        material.SetFloat("_Metallic", 0f);
        // un poco de luz propia para que se distinga en la penumbra
        material.EnableKeyword("_EMISSION");
        material.SetTexture("_EmissionMap", textura);
        material.SetColor("_EmissionColor", new Color(0.07f, 0.07f, 0.07f));
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);

        var viejo = cuadro.transform.Find("Retrato_Lienzo");
        if (viejo != null) Object.DestroyImmediate(viejo.gameObject);

        // esquinas del lienzo en el cuadro (x,z locales; y negativa = hacia la sala), ya torcidas como el marco
        const float y = -0.0058f;
        var abajoIzq = new Vector3(0.309f, y, -0.165f);
        var abajoDer = new Vector3(-0.195f, y, -0.291f);
        var arribaDer = new Vector3(-0.309f, y, 0.165f);
        var arribaIzq = new Vector3(0.195f, y, 0.291f);
        var malla = new Mesh { name = "Lienzo_Retrato" };
        malla.vertices = new[] { abajoIzq, arribaIzq, arribaDer, abajoDer };
        malla.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        var normal = Vector3.down;
        bool alReves = Vector3.Dot(Vector3.Cross(arribaIzq - abajoIzq, arribaDer - abajoIzq), normal) < 0f;
        malla.triangles = alReves ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
        malla.normals = new[] { normal, normal, normal, normal };
        malla.RecalculateTangents();
        malla.RecalculateBounds();
        AssetDatabase.CreateAsset(malla, Carpeta + "/Lienzo_Retrato.asset");

        var lienzo = new GameObject("Retrato_Lienzo");
        lienzo.transform.SetParent(cuadro.transform, false);
        lienzo.AddComponent<MeshFilter>().sharedMesh = malla;
        lienzo.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    /// <summary>quita las piezas sueltas que iban pegadas sobre el lienzo (se quedan el marco, el lienzo y el clavo)</summary>
    static Mesh SinAdornos(Mesh origen)
    {
        var v = origen.vertices;
        var padre = new int[v.Length];
        for (int i = 0; i < v.Length; i++) padre[i] = i;
        int Raiz(int a) { while (padre[a] != a) a = padre[a] = padre[padre[a]]; return a; }
        var porPosicion = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 10000f);
            if (porPosicion.TryGetValue(k, out int j)) padre[Raiz(i)] = Raiz(j); else porPosicion[k] = i;
        }
        var t = origen.triangles;
        for (int i = 0; i < t.Length; i += 3) { padre[Raiz(t[i + 1])] = Raiz(t[i]); padre[Raiz(t[i + 2])] = Raiz(t[i]); }
        var cajas = new Dictionary<int, Bounds>();
        for (int i = 0; i < v.Length; i++)
        {
            int r = Raiz(i);
            if (cajas.TryGetValue(r, out var b)) { b.Encapsulate(v[i]); cajas[r] = b; } else cajas[r] = new Bounds(v[i], Vector3.zero);
        }

        var malla = Object.Instantiate(origen);
        malla.name = "Cuadro_Marco";
        for (int s = 0; s < origen.subMeshCount; s++)
        {
            var indices = origen.GetTriangles(s);
            var quedan = new List<int>();
            for (int i = 0; i < indices.Length; i += 3)
            {
                var b = cajas[Raiz(indices[i])];
                bool adorno = b.size.y < 0.015f && b.center.y < 0f;      // laminas finas por delante del lienzo
                if (!adorno) { quedan.Add(indices[i]); quedan.Add(indices[i + 1]); quedan.Add(indices[i + 2]); }
            }
            malla.SetTriangles(quedan, s);
        }
        AssetDatabase.CreateAsset(malla, Carpeta + "/Cuadro_Marco.asset");
        return malla;
    }
}
