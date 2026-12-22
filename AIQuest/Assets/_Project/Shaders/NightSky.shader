// The night sky over Tokyo, on a big sphere that follows the camera (TokyoCity.cs). Only drawn
// through an opened wall (stencil == 1), after the city, where nothing nearer was drawn.
// Navy zenith, a warm light-pollution band at the horizon that matches the city haze, a few
// stars, a moon, and faint clouds lit from below.
Shader "Ri/NightSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.02, 0.03, 0.08, 1)
        _Horizon ("Horizon Glow", Color) = (0.36, 0.22, 0.3, 1)
        _FogColor ("Haze Colour (below the horizon)", Color) = (0.16, 0.12, 0.2, 1)
        _MoonDir ("Moon Direction", Vector) = (0.3, 0.45, 0.8, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+450" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Sky"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Front
            Stencil { Ref 1 Comp Equal }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _FogColor;
                float4 _MoonDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            float hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float noise(float3 p)
            {
                float3 i = floor(p); float3 f = frac(p); f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 dir = normalize(input.posWS - GetCameraPositionWS());
                float el = dir.y;
                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(el * 2.2), 0.55));
                if (el < 0.0) col = lerp(_Horizon.rgb, _FogColor.rgb, saturate(-el * 8.0));

                // Stars, dimmed by the city glow near the horizon.
                float3 g = floor(dir * 260.0);
                float star = step(0.9965, hash(g)) * saturate((el - 0.12) * 4.0);
                col += star * (0.4 + 0.6 * hash(g + 3.0)) * half3(0.8, 0.85, 1.0);

                // Moon with a soft halo.
                float m = dot(dir, normalize(_MoonDir.xyz));
                col += half3(0.95, 0.93, 0.85) * smoothstep(0.99955, 0.9997, m);
                col += half3(0.25, 0.25, 0.3) * pow(saturate(m), 400.0);

                // Low clouds lit orange from the streets.
                float c = noise(dir * float3(6.0, 18.0, 6.0) + float3(_Time.y * 0.01, 0.0, 0.0));
                float cloud = smoothstep(0.55, 0.85, c) * saturate(el * 6.0) * saturate((0.5 - el) * 3.0);
                col = lerp(col, _Horizon.rgb * 0.9, cloud * 0.5);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
