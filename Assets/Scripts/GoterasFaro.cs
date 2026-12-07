using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Goteras dentro de la cabaña y la torre: gotas sueltas que caen del techo, salpican en el suelo y suenan "plic".
/// Solo gotean las que estan cerca de la camara. Se crea sola al empezar.
/// </summary>
public class GoterasFaro : MonoBehaviour
{
    sealed class Gotera { public Vector3 arriba; public float caida, siguiente; }

    const float Gravedad = 9.8f, Alcance = 13f;
    readonly List<Gotera> goteras = new List<Gotera>();
    readonly List<(float hora, Vector3 punto)> impactos = new List<(float, Vector3)>();
    ParticleSystem gotas, salpicaduras;
    AudioClip plic;
    Transform cam;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Crear()
    {
        if (FindFirstObjectByType<LluviaSigueCamara>() != null) new GameObject("Goteras_Faro").AddComponent<GoterasFaro>();
    }

    void Start()
    {
        var clima = FindFirstObjectByType<LluviaSigueCamara>();
        var renderLluvia = clima.lluvia != null ? clima.lluvia.GetComponent<ParticleSystemRenderer>() : null;
        if (renderLluvia == null) { enabled = false; return; }

        gotas = CrearSistema("Gotas", renderLluvia.sharedMaterial, true, 1f);
        salpicaduras = CrearSistema("Salpicaduras_Gotera", renderLluvia.sharedMaterial, false, 1f);
        plic = CrearPlic();

        // puntos fijos (semilla constante) repartidos por la cabaña y por los tramos de la torre
        var azar = new System.Random(7);
        float R(float a, float b) => a + (float)azar.NextDouble() * (b - a);
        for (int i = 0; i < 9; i++) Anadir(new Vector3(-1.9f + R(-3.6f, 3.6f), 9.5f, -95.1f + R(-3.6f, 3.6f)), R(0f, 2f));
        for (int i = 0; i < 22; i++)
        {
            float angulo = R(0f, Mathf.PI * 2f), radio = R(1.4f, 3.8f);
            Anadir(new Vector3(6.6f + Mathf.Cos(angulo) * radio, 9.5f + i * 1.7f, -89.5f + Mathf.Sin(angulo) * radio), R(0f, 2f));
        }
    }

    /// <summary>busca el techo y el suelo sobre y bajo el punto; si no hay suelo, esa gotera no se crea</summary>
    void Anadir(Vector3 punto, float retraso)
    {
        if (!Physics.Raycast(punto, Vector3.down, out var suelo, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) return;
        float techo = punto.y + 6f;
        bool antes = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        if (Physics.Raycast(punto, Vector3.up, out var arriba, 12f, ~(1 << 2), QueryTriggerInteraction.Ignore)) techo = arriba.point.y - 0.05f;
        Physics.queriesHitBackfaces = antes;
        var inicio = new Vector3(punto.x, techo, punto.z);
        goteras.Add(new Gotera { arriba = inicio, caida = techo - suelo.point.y, siguiente = Time.time + retraso });
    }

    ParticleSystem CrearSistema(string nombre, Material material, bool estirada, float gravedad)
    {
        var go = new GameObject(nombre);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var principal = ps.main;
        principal.simulationSpace = ParticleSystemSimulationSpace.World;
        principal.gravityModifier = gravedad * Gravedad / Mathf.Abs(Physics.gravity.y);
        principal.maxParticles = 200;
        principal.startSpeed = 0f;
        var emision = ps.emission; emision.enabled = false;
        var forma = ps.shape; forma.enabled = false;
        var dibujo = ps.GetComponent<ParticleSystemRenderer>();
        dibujo.sharedMaterial = material;
        dibujo.renderMode = estirada ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        dibujo.velocityScale = 0.025f;
        dibujo.lengthScale = 3f;
        ps.Play();
        return ps;
    }

    void Update()
    {
        if (cam == null) { if (Camera.main != null) cam = Camera.main.transform; else return; }

        foreach (var g in goteras)
        {
            if (Time.time < g.siguiente) continue;
            g.siguiente = Time.time + Random.Range(0.7f, 2.8f);
            if ((g.arriba - cam.position).sqrMagnitude > Alcance * Alcance) continue;

            float duracion = Mathf.Sqrt(2f * g.caida / Gravedad);
            var gota = new ParticleSystem.EmitParams
            {
                position = g.arriba, velocity = Vector3.zero, startLifetime = duracion,
                startSize = 0.035f, startColor = new Color(0.75f, 0.85f, 0.95f, 0.85f)
            };
            gotas.Emit(gota, 1);
            impactos.Add((Time.time + duracion, g.arriba + Vector3.down * g.caida));
        }

        for (int i = impactos.Count - 1; i >= 0; i--)
        {
            if (Time.time < impactos[i].hora) continue;
            Vector3 p = impactos[i].punto + Vector3.up * 0.02f;
            for (int k = 0; k < 5; k++)
            {
                var chispa = new ParticleSystem.EmitParams
                {
                    position = p,
                    velocity = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.4f, 0.9f), Random.Range(-0.5f, 0.5f)),
                    startLifetime = 0.16f, startSize = 0.025f, startColor = new Color(0.75f, 0.85f, 0.95f, 0.6f)
                };
                salpicaduras.Emit(chispa, 1);
            }
            Sonar(p);
            impactos.RemoveAt(i);
        }
    }

    void Sonar(Vector3 punto)
    {
        if ((punto - cam.position).sqrMagnitude > 64f) return;
        var go = new GameObject("Plic");
        go.transform.position = punto;
        var fuente = go.AddComponent<AudioSource>();
        fuente.clip = plic;
        fuente.spatialBlend = 1f;
        fuente.rolloffMode = AudioRolloffMode.Linear;
        fuente.minDistance = 0.8f;
        fuente.maxDistance = 8f;
        fuente.volume = 0.3f;
        fuente.pitch = Random.Range(0.8f, 1.25f);
        fuente.Play();
        Destroy(go, 0.4f);
    }

    /// <summary>"plic" sintetizado: un tono corto que sube y se apaga</summary>
    static AudioClip CrearPlic()
    {
        const int frecuencia = 44100;
        var datos = new float[frecuencia * 12 / 100];
        float fase = 0f;
        for (int i = 0; i < datos.Length; i++)
        {
            float t = i / (float)frecuencia;
            fase += 2f * Mathf.PI * Mathf.Lerp(700f, 1500f, t / 0.12f) / frecuencia;
            datos[i] = Mathf.Sin(fase) * Mathf.Exp(-t * 45f) * Mathf.Clamp01(t * 600f);
        }
        var clip = AudioClip.Create("plic", datos.Length, 1, frecuencia, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
