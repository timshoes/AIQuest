// Soft round particles with no texture (smoke, flashes, sparks, tracers). Colour comes from
// _BaseColor times the particle's vertex colour. Blend is set per material: alpha blend for smoke,
// additive for flashes. _StencilComp Equal limits a material to what is seen through an opened
// wall (the Tokyo street lights and traffic); the default, Always, draws everywhere. Alpha is accumulated separately so passthrough compositing stays correct.
Shader "Ri/SoftParticle"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (1, 1, 1, 1)
        _Softness ("Softness", Range(0.05, 1)) = 0.6
        _Noise ("Noise", Range(0, 1)) = 0.4
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp (Equal = only through an opened wall)", Float) = 8
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Particle"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            Stencil { Ref 1 Comp [_StencilComp] }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Softness;
                half _Noise;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 posWS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.uv = input.uv;
                o.color = input.color;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float r = length(input.uv - 0.5) * 2.0;
                float a = saturate((1.0 - r) / max(_Softness, 0.05));
                float n = hash(floor(input.uv * 8.0) + floor(input.posWS.xz * 3.0));
                a *= lerp(1.0, 0.6 + 0.4 * n, _Noise);
                half4 c = _BaseColor * input.color;
                c.a *= a;
                return c;
            }
            ENDHLSL
        }
    }
}
