using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pone en la escena la trampilla nueva (Trampilla_Faro.fbx, hecha con blender/scripts/trampilla_v4.py): escala dentro del hueco,
/// forro y brocal. Apaga las piezas antiguas y sube la placa hasta el brocal. Se puede ejecutar las veces que haga falta.
/// </summary>
public static class ColocarTrampilla
{
    const string Modelo = "Assets/Models/Faro/Trampilla_Faro.fbx";
    const string RutaMaterial = "Assets/Materials/Faro/M_Trampilla_Hierro.mat";
    const string RutaTextura = "Assets/Textures/Faro/Hierro_Oxidado.png";
    const float PlacaArriba = 46.67f;

    [MenuItem("Faro/Importar/Colocar la trampilla nueva")]
    public static void Colocar()
    {
        var cabana = GameObject.Find("Faro_Cabana");
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
        var placa = GameObject.Find("Trampilla_Placa");
        if (cabana == null || fbx == null || placa == null) { Debug.LogError("[Faro] Falta la cabana, el modelo o la placa de la trampilla."); return; }

        var material = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterial);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, RutaMaterial);
        }
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(RutaTextura));
        material.SetFloat("_Metallic", 0.45f);
        material.SetFloat("_Smoothness", 0.28f);
        EditorUtility.SetDirty(material);

        var previo = cabana.transform.Find("Trampilla_Faro");
        if (previo != null) Object.DestroyImmediate(previo.gameObject);
        var nuevo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, cabana.scene);
        nuevo.name = "Trampilla_Faro";
        // el FBX se exporta en coordenadas del mundo; despues se cuelga de la cabana sin moverlo
        nuevo.transform.SetParent(cabana.transform, true);
        foreach (var r in nuevo.GetComponentsInChildren<MeshRenderer>(true))
        {
            r.sharedMaterial = material;
            if (r.GetComponent<MeshCollider>() == null) r.gameObject.AddComponent<MeshCollider>();
        }

        foreach (var nombre in new[] { "Trampilla_Marco", "Escalera_Torre_Escala" })
            foreach (var t in cabana.GetComponentsInChildren<Transform>(true))
                if (t.name == nombre) { t.gameObject.SetActive(false); PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject); }

        float sube = PlacaArriba - placa.GetComponent<Renderer>().bounds.max.y;
        if (Mathf.Abs(sube) > 0.002f)
            foreach (var nombre in new[] { "Trampilla_Placa", "Trampilla_Herrajes" })
            {
                var t = GameObject.Find(nombre).transform;
                t.position += Vector3.up * sube;
                PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cabana.scene);
        Debug.Log("[Faro] Trampilla nueva colocada.");
    }
}
