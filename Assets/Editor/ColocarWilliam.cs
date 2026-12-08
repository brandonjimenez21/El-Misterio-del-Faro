using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Coloca a William (blender/scripts/william_final.py) por fuera de los vidrios de la linterna, junto a la columna de su nota.</summary>
public static class ColocarWilliam
{
    const string Modelo = "Assets/Models/Faro/William_Final.fbx";
    const string Textura = "Assets/Textures/Personajes/William_c.png";
    const string RutaMaterial = "Assets/Materials/Faro/M_William_Final.mat";

    // eje de la linterna, suelo, rumbo (grados desde el norte: medio pano, entre la columna de la nota y el montante) y distancia al eje (vidrio a 4,9 m)
    static readonly Vector3 Eje = new Vector3(6.77f, 46.56f, -89.2f);
    const float Rumbo = 7.3f, Radio = 6.8f, AlturaCara = 1.6f;
    // 0 = de pie en la pasarela de fuera, a la altura de George (a 6,8 m del eje el muro bajo ya casi no lo tapa)
    const float Elevacion = 0f;

    [MenuItem("Faro/Importar/Colocar a William")]
    public static void Colocar()
    {
        var cabana = GameObject.Find("Faro_Cabana");
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
        var textura = AssetDatabase.LoadAssetAtPath<Texture2D>(Textura);
        var sombreado = Shader.Find("Faro/WilliamMitad");
        if (cabana == null || fbx == null || textura == null || sombreado == null) { Debug.LogError("[Final] Falta la cabana, el modelo, la textura o el sombreador."); return; }

        var material = AssetDatabase.LoadAssetAtPath<Material>(RutaMaterial);
        if (material == null)
        {
            material = new Material(sombreado);
            AssetDatabase.CreateAsset(material, RutaMaterial);
        }
        material.shader = sombreado;
        material.SetTexture("_BaseMap", textura);
        EditorUtility.SetDirty(material);

        var previo = cabana.transform.Find("William_Final_Grupo");
        if (previo != null) Object.DestroyImmediate(previo.gameObject);
        var grupo = new GameObject("William_Final_Grupo");
        grupo.transform.SetParent(cabana.transform, true);

        Vector3 hacia = Quaternion.AngleAxis(Rumbo, Vector3.up) * Vector3.forward;
        Vector3 pies = Eje + hacia * Radio + Vector3.up * Elevacion;

        var cuerpo = new GameObject("William_Cuerpo");
        cuerpo.transform.SetParent(grupo.transform, false);
        // de cara a la sala
        cuerpo.transform.SetPositionAndRotation(pies, Quaternion.LookRotation(-hacia));
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(fbx, cabana.scene);
        modelo.transform.SetParent(cuerpo.transform, false);
        modelo.transform.localPosition = Vector3.zero;
        foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
        {
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        var cara = new GameObject("Cara").transform;
        cara.SetParent(grupo.transform, false);
        cara.SetPositionAndRotation(pies + Vector3.up * AlturaCara - hacia * 0.1f, Quaternion.LookRotation(-hacia));

        var escena = grupo.AddComponent<EscenaWilliam>();
        escena.william = cuerpo;
        escena.cara = cara;
        escena.material = material;
        escena.eje = Eje;
        escena.radio = Radio;
        cuerpo.SetActive(false);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(cabana.scene);
        Debug.Log("[Final] William colocado en " + pies.ToString("F2"));
    }
}
