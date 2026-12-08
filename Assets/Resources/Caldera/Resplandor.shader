// Luz que se suma a lo que hay detras: resplandor redondo (siempre de cara a la camara) o hoja de un haz.
// Vive en Resources para que LuzDelFaro la cargue y entre en la compilacion.
Shader "Faro/Resplandor"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.8, 0.5, 1)
        _Cartel ("Resplandor redondo (1) o haz (0)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Cartel;
            CBUFFER_END

            struct Entrada { float4 pos : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct Salida { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float frente : TEXCOORD1; float cerca : TEXCOORD2; };

            Salida vert(Entrada e)
            {
                Salida s;
                s.uv = e.uv;
                s.frente = 1;
                float3 vista;
                if (_Cartel > 0.5)
                {
                    // el cuadrado se coloca de cara a la camara, con el tamano de la escala del objeto
                    float3 centro = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                    float tam = length(TransformObjectToWorldDir(float3(1, 0, 0), false));
                    vista = centro + float3(e.pos.xy * tam, 0);
                }
                else
                {
                    float3 mundo = TransformObjectToWorld(e.pos.xyz);
                    // de canto la hoja se veria como una raya: se desvanece
                    s.frente = abs(dot(TransformObjectToWorldNormal(e.normal), normalize(GetCameraPositionWS() - mundo)));
                    vista = TransformWorldToView(mundo);
                }
                s.cerca = saturate((-vista.z - 0.2) / 1.2);     // no ciega al pegarse a ella
                s.pos = TransformWViewToHClip(vista);
                return s;
            }

            half4 frag(Salida s) : SV_Target
            {
                float f;
                if (_Cartel > 0.5)
                {
                    float r = saturate(1 - length(s.uv * 2 - 1));
                    f = r * r * r;
                }
                else
                {
                    float lado = saturate(1 - abs(s.uv.y * 2 - 1));
                    float largo = 1 - s.uv.x;
                    f = lado * lado * largo * smoothstep(0.0, 0.5, s.frente);
                }
                return half4(_Color.rgb * f * s.cerca, 1);
            }
            ENDHLSL
        }
    }
}
