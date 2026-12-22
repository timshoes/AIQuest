// A floor-to-ceiling hotel window pane, drawn just inside the opened wall: a faint blue-grey tint,
// stronger at grazing angles, with soft diagonal reflection streaks so the glass reads as glass.
// Transparent, drawn after everything else. Stays faint so the city behind it stays clear.
Shader "Ri/Glass"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.55, 0.7, 0.8, 0.07)
        _Reflect ("Reflection Strength", Range(0, 1)) = 0.35
        _Open ("Open", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Reflect;
                half _Open;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 posWS : TEXCOORD1; float3 normalWS : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = input.uv;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 v = normalize(GetCameraPositionWS() - input.posWS);
                float fres = pow(1.0 - abs(dot(normalize(input.normalWS), v)), 4.0);
                // Diagonal streaks that slide as you move (they depend on the view direction).
                float s = input.uv.x * 2.0 + input.uv.y * 1.2 + v.x * 0.8 + v.z * 0.8;
                float streak = smoothstep(0.0, 0.08, frac(s) - 0.82) * smoothstep(0.18, 0.1, frac(s) - 0.82);
                half4 c = _BaseColor;
                c.rgb += streak * _Reflect * 0.4;
                c.a = saturate(c.a + fres * 0.5 + streak * _Reflect * 0.12) * _Open;
                return c;
            }
            ENDHLSL
        }
    }
}
