// Marks real furniture in the stencil buffer (bit 1, value 2) before any wall is opened, so
// Ri/Breach never cuts a hole where furniture stands in front of the wall. Drawn on the
// furniture boxes from the room data. No colour, no depth. Queue 1970, before the Breach mask (1980).
Shader "Ri/StencilMark"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-30" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "StencilMark"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            ColorMask 0
            Stencil { Ref 2 WriteMask 2 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
