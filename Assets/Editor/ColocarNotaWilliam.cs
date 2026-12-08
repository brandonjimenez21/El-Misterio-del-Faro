using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Coloca la nota del tio William (blender/scripts/nota_william.py) en la columna de la linterna y la hace legible con E.</summary>
public static class ColocarNotaWilliam
{
    const string Modelo = "Assets/Models/Faro/Nota_William.fbx";
    const string Pagina = "Assets/Textures/Pistas/Nota_William.png";
    const string Materiales = "Assets/Materials/Faro/";

    [MenuItem("Faro/Importar/Colocar la nota de William")]
    public static void Colocar()
    {
        var cabana = GameObject.Find("Faro_Cabana");
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
        var importador = (TextureImporter)AssetImporter.GetAtPath(Pagina);
        if (cabana == null || fbx == null || importador == null) { Debug.LogError("[Faro] Falta la cabana, el modelo o la pagina de la nota."); return; }

        // sin ajustar a potencia de dos: si no, la hoja se ve estirada al leerla
        importador.npotScale = TextureImporterNPOTScale.None;
        importador.alphaIsTransparency = true;
        importador.wrapMode = TextureWrapMode.Clamp;
        importador.SaveAndReimport();
        var pagina = AssetDatabase.LoadAssetAtPath<Texture2D>(Pagina);

        var papel = Material_("M_Nota_William", new Color(0.4f, 0.37f, 0.33f), 0.02f);
        papel.SetTexture("_BaseMap", pagina);
        papel.SetFloat("_AlphaClip", 1f);
        papel.SetFloat("_Cutoff", 0.5f);
        papel.EnableKeyword("_ALPHATEST_ON");
        papel.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        var hierro = AssetDatabase.LoadAssetAtPath<Material>(Materiales + "M_Trampilla_Hierro.mat");

        var previo = cabana.transform.Find("Nota_William_Grupo");
        if (previo != null) Object.DestroyImmediate(previo.gameObject);
        var nuevo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, cabana.scene);
        nuevo.name = "Nota_William_Grupo";
        nuevo.transform.SetParent(cabana.transform, true);
        foreach (var r in nuevo.GetComponentsInChildren<MeshRenderer>(true))
        {
            bool hoja = r.name == "Nota_William";
            r.sharedMaterial = hoja ? papel : hierro;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!hoja) continue;
            var lectura = r.GetComponent<LecturaInteractuable>();
            if (lectura == null) lectura = r.gameObject.AddComponent<LecturaInteractuable>();
            lectura.imagen = pagina;
            lectura.textoInteraccion = "Pulsa E para leer la nota";
            lectura.margen = 1.1f;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cabana.scene);
        Debug.Log("[Faro] Nota de William colocada.");
    }

    static Material Material_(string nombre, Color color, float liso)
    {
        var ruta = Materiales + nombre + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", liso);
        EditorUtility.SetDirty(m);
        return m;
    }
}
