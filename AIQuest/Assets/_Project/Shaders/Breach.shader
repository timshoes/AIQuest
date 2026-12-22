// A hole blown in a real wall (or a broken window). One quad on the wall plane, two materials:
//   Mask (Queue Geometry-20): writes stencil 1 inside the ragged aperture, no colour, no depth.
//          Ri/DepthOnly and Ri/RoomVisible skip stencil-1 pixels, so the wall stops hiding what
//          is behind it there: the void behind the hole and enemies coming through it.
//          Pixels marked by Ri/StencilMark (furniture in front of the wall) are left alone.
//   Edge (Queue Transparent): draws the charred rim and glowing embers around the aperture.
// _Shape 0 = ragged blast hole, 1 = rectangle (a window frame). _Open 0..1 grows the aperture.
// _Seed varies the ragged outline. Both materials must share _Shape, _Seed and _Open values
// (set together from code with a MaterialPropertyBlock).
Shader "Ri/Breach"
{
    Properties
    {
        _Open ("Open", Range(0, 1)) = 1
        _Shape ("Shape (0 blast, 1 rectangle)", Float) = 0
        _Seed ("Seed", Float) = 3.1
        _Rough ("Edge Roughness", Range(0, 0.4)) = 0.18
        _Aperture ("Aperture size (uv half extents)", Vector) = (0.36, 0.42, 0, 0)
        _CharColor ("Char Colour", Color) = (0.05, 0.04, 0.035, 0.95)
        _EmberColor ("Ember Colour", Color) = (1, 0.42, 0.1, 1)
        _Band ("Char Band Width", Range(0, 0.3)) = 0.12
        _Mode ("Mode (0 mask, 1 edge)", Float) = 0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [Enum(UnityEngine.Rendering.ColorWriteMask)] _ColorMask ("Color Mask", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("Stencil Pass", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-20" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Breach"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            ColorMask [_ColorMask]
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            // Bit 1 (value 2) is set by Ri/StencilMark on real furniture: never cut a hole there,
            // so furniture standing in front of an opened wall keeps hiding what is behind it.
            Stencil { Ref 1 ReadMask 2 WriteMask 1 Comp Equal Pass [_StencilPass] }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Open;
                float _Shape;
                float _Seed;
                half _Rough;
                float4 _Aperture;
                half4 _CharColor;
                half4 _EmberColor;
                half _Band;
                float _Mode;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = input.uv;
                return o;
            }

            float hash11(float n) { return frac(sin(n) * 43758.5453); }
            float noise1(float x)
            {
                float i = floor(x); float f = frac(x);
                float u = f * f * (3.0 - 2.0 * f);
                return lerp(hash11(i + _Seed * 17.0), hash11(i + 1.0 + _Seed * 17.0), u);
            }

            // Signed distance-like value: < 0 inside the aperture, > 0 outside (in uv units).
            float aperture(float2 uv)
            {
                if (_Open <= 0.001) return 1.0;   // closed: everything is outside
                float2 p = uv - 0.5;
                float2 ext = _Aperture.xy * saturate(_Open);
                if (_Shape > 0.5)
                {
                    float2 d = abs(p) - ext;
                    return max(d.x, d.y);
                }
                // Ragged ellipse: radius wobbles with angle.
                float ang = atan2(p.y, p.x);
                float wob = (noise1(ang * 3.0) - 0.5) * 2.0 * _Rough + (noise1(ang * 11.0 + 5.0) - 0.5) * _Rough * 0.6;
                float r = length(p / max(ext, 1e-4));
                return (r - (1.0 + wob)) * min(ext.x, ext.y);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float d = aperture(input.uv);
                if (_Mode < 0.5)
                {
                    clip(-d - 1e-5);    // mask: only inside the hole
                    return 0;
                }
                // Edge: a charred band just outside the hole, embers at its inner rim.
                clip(d);
                float band = _Band * (_Shape > 0.5 ? 0.25 : 1.0);
                float t = saturate(d / max(band, 1e-4));
                clip(1.0 - t);
                float ember = saturate(1.0 - d / (band * 0.18)) * (0.6 + 0.4 * sin(_Time.y * 7.0 + input.uv.x * 40.0));
                half4 c = _CharColor;
                c.a *= (1.0 - t * t);
                c.rgb = lerp(c.rgb, _EmberColor.rgb, ember * 0.8);
                c.a = max(c.a, ember * 0.9);
                return c;
            }
            ENDHLSL
        }
    }
}
