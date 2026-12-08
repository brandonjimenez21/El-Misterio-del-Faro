// William en la escena final: media cara con luz y la otra media tan negra como la silueta de los sustos.
// Se dibuja despues de los vidrios (cola Transparent+30) para que su brillo no le lave la cara; los hierros si lo tapan.
// No depende de las luces de la escena (la lampara gira): la luz va pintada aqui, para que la cara se lea siempre igual.
// EscenaWilliam le pasa el centro de la cara, hacia donde queda la mitad iluminada y hacia donde mira.
Shader "Faro/WilliamMitad"
{
    Properties
    {
        _BaseMap ("Textura", 2D) = "white" {}
        _Revelado ("Cuanto se ha revelado (0 = silueta)", Range(0, 1)) = 1
        _Fuerza ("Fuerza de la luz", Range(0, 3)) = 1.15
        _Sombra ("Color de la sombra", Color) = (0.004, 0.005, 0.007, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Sombra;
                float _Revelado;
                float _Fuerza;
            CBUFFER_END
            float4 _WilliamCentro, _WilliamLado, _WilliamFrente;

            struct Entrada { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Salida { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 mundo : TEXCOORD2; };

            Salida vert(Entrada e)
            {
                Salida s;
                s.mundo = TransformObjectToWorld(e.pos.xyz);
                s.pos = TransformWorldToHClip(s.mundo);
                s.normal = TransformObjectToWorldNormal(e.normal);
                s.uv = e.uv;
                return s;
            }

            half4 frag(Salida s) : SV_Target
            {
                float3 n = normalize(s.normal);
                float3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, s.uv).rgb;
                float3 d = s.mundo - _WilliamCentro.xyz;
                // la raya de la sombra baja por el centro de la cara, algo irregular
                float lado = dot(d, _WilliamLado.xyz) + 0.004 * sin(d.y * 90) + 0.003 * sin(d.y * 233 + 1.7);
                float mitad = smoothstep(-0.012, 0.018, lado);
                // luz calida de la lampara desde un lado, un poco desde arriba
                float3 haciaLuz = normalize(_WilliamFrente.xyz * 1.0 + _WilliamLado.xyz * 0.7 + float3(0, 0.45, 0));
                float luz = saturate(dot(n, haciaLuz) * 0.8 + 0.2);
                float3 iluminado = color * float3(1.0, 0.82, 0.62) * (0.10 + luz * _Fuerza);
                // hacia abajo la figura se apaga un poco: lo que manda es la cara, pero se ve el cuerpo entero
                float alto = lerp(0.45, 1.0, smoothstep(-1.4, -0.15, d.y));
                float3 final = lerp(_Sombra.rgb, iluminado * alto, mitad * _Revelado);
                return half4(final, 1);
            }
            ENDHLSL
        }
    }
}
