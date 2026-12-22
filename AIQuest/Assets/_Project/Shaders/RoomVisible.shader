// The room mesh made visible (Editor play mode, where there is no passthrough): plain grey with
// simple main-light shading. Same stencil rule as Ri/DepthOnly, so a blown-open hole shows up in
// the Editor too.
Shader "Ri/RoomVisible"
{
    Properties
    {
        _BaseColor ("Base Colour", Color) = (0.55, 0.55, 0.58, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "RoomVisible"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Off
            Stencil { Ref 1 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                Light l = GetMainLight();
                half ndl = abs(dot(normalize(input.normalWS), l.direction));
                half3 c = _BaseColor.rgb * (0.45 + 0.55 * ndl);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
