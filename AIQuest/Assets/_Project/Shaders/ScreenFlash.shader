// A quad just in front of the eyes: a red vignette when the player is hit, a white flash for the
// blast. _Strength 0 = invisible. _Edge 1 = only at the edges (vignette), 0 = whole view (flash).
Shader "Ri/ScreenFlash"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.8, 0, 0, 1)
        _Strength ("Strength", Range(0, 1)) = 0
        _Edge ("Edge Only", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Flash"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Strength;
                half _Edge;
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

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float r = length(input.uv - 0.5) * 2.0;
                half edge = lerp(1.0, saturate((r - 0.35) / 0.65), _Edge);
                half4 c = _BaseColor;
                c.a *= edge * _Strength;
                return c;
            }
            ENDHLSL
        }
    }
}
