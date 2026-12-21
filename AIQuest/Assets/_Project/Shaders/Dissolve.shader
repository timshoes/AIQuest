// Translucent unlit tint with a noise dissolve and a glowing edge. Used for furniture overlays
// (a table becoming a command console) and for the room debug boxes. _Dissolve 0 = fully shown,
// 1 = fully gone. Noise is computed in object space, so each overlay dissolves the same way
// wherever it is in the room. Tint per object with a MaterialPropertyBlock (_BaseColor, _Dissolve).
Shader "Ri/Dissolve"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.1, 0.85, 0.9, 0.5)
        _EdgeColor ("Edge Colour", Color) = (1, 0.85, 0.4, 1)
        _Dissolve ("Dissolve", Range(0, 1)) = 0
        _EdgeWidth ("Edge Width", Range(0, 0.3)) = 0.08
        _NoiseScale ("Noise Scale", Float) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Dissolve"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                half _Dissolve;
                half _EdgeWidth;
                float _NoiseScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 noisePos : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 viewDirWS : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float ValueNoise(float3 x)
            {
                float3 i = floor(x);
                float3 f = frac(x);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i + float3(0,0,0)), Hash(i + float3(1,0,0)), f.x),
                                 lerp(Hash(i + float3(0,1,0)), Hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0,0,1)), Hash(i + float3(1,0,1)), f.x),
                                 lerp(Hash(i + float3(0,1,1)), Hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                // Object space scaled by the object's size, so the noise grain is even on long boxes.
                float3 scale = float3(length(UNITY_MATRIX_M._m00_m10_m20), length(UNITY_MATRIX_M._m01_m11_m21), length(UNITY_MATRIX_M._m02_m12_m22));
                output.noisePos = input.positionOS.xyz * scale;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.viewDirWS = GetWorldSpaceViewDir(pos.positionWS);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float n = ValueNoise(input.noisePos * _NoiseScale) * 0.65 + ValueNoise(input.noisePos * _NoiseScale * 2.7) * 0.35;
                // Remap so _Dissolve 0 shows everything and 1 hides everything, edge included.
                float threshold = _Dissolve * (1.0 + _EdgeWidth);
                clip(n - threshold + _EdgeWidth * 0.0001);
                half edge = (_Dissolve > 0.001) ? step(n, threshold + _EdgeWidth) : 0;
                // A soft rim makes the box shape readable while staying see-through.
                half rim = 1.0 - saturate(dot(normalize(input.normalWS), normalize(input.viewDirWS)));
                half4 c = _BaseColor;
                c.rgb += rim * 0.25;
                c.a = saturate(c.a + rim * 0.2);
                return lerp(c, _EdgeColor, edge);
            }
            ENDHLSL
        }
    }
}
