// Night over the real room. Drawn before everything else, it writes black with a partial alpha, so the
// headset shows the passthrough picture darker, except in a soft pool where the phone's light falls
// (_Hit = where its middle lands, _Reach = the pool's radius there). Virtual things draw on top as usual.
Shader "Ri/Night"
{
    Properties
    {
        _Dark ("Darkness", Range(0, 1)) = 0.6
        _Lit ("Phone Light", Range(0, 1)) = 0
        _Reach ("Pool Radius (m)", Float) = 0.8
        _Hit ("Pool Centre (world)", Vector) = (0, 0, 0, 0)
        _Lit2 ("Other Light", Range(0, 1)) = 0
        _Reach2 ("Other Pool Radius (m)", Float) = 0.8
        _Hit2 ("Other Pool Centre (world)", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Night"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            Blend Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Hit;
                float4 _Hit2;
                float _Reach;
                float _Reach2;
                half _Dark;
                half _Lit;
                half _Lit2;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 posWS : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            // A big sphere-like box around the eyes: only the direction matters.
            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                return o;
            }

            // 1 in the middle of a pool of light, 0 outside it.
            float Pool(float3 eye, float3 dir, float3 hit, float reach)
            {
                float3 toHit = hit - eye;
                float dist = max(length(toHit), 0.1);
                float along = dot(dir, toHit / dist);
                float across = sqrt(saturate(1.0 - along * along)) * dist;      // how far this pixel is from the pool's centre
                return along > 0.0 ? 1.0 - smoothstep(reach * 0.35, reach, across) : 0.0;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 eye = GetCameraPositionWS();
                float3 dir = normalize(input.posWS - eye);
                float light = max(_Lit * Pool(eye, dir, _Hit.xyz, _Reach), _Lit2 * Pool(eye, dir, _Hit2.xyz, _Reach2));
                return half4(0, 0, 0, _Dark * (1.0 - 0.9 * light));
            }
            ENDHLSL
        }
    }
}
