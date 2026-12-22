// What you see through the blown-open hole: a dark, smoky space behind the wall with flickering
// fire light from below. Opaque, so it covers the passthrough image inside the hole; everywhere
// else the real wall (Ri/DepthOnly) is in front of it and hides it.
Shader "Ri/BreachVoid"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.05, 0.05, 0.06, 1)
        _FireColor ("Fire Colour", Color) = (0.9, 0.35, 0.08, 1)
        _SmokeColor ("Smoke Colour", Color) = (0.25, 0.24, 0.23, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Void"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _FireColor;
                half4 _SmokeColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float vnoise(float2 p)
            {
                float2 i = floor(p); float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.uv;
                float t = _Time.y;
                float smoke = vnoise(uv * 4.0 + float2(t * 0.15, -t * 0.3)) * 0.6 + vnoise(uv * 9.0 + float2(-t * 0.2, -t * 0.5)) * 0.4;
                float flicker = 0.7 + 0.3 * sin(t * 13.0) * sin(t * 7.3 + 1.0);
                float fire = saturate(1.0 - uv.y * 1.6) * flicker * (0.5 + 0.5 * vnoise(float2(uv.x * 6.0, t * 2.0)));
                half3 c = lerp(_BaseColor.rgb, _SmokeColor.rgb, smoke * 0.5);
                c += _FireColor.rgb * fire * 0.6;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
