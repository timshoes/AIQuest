// A window in a real wall onto a far-away story world. Drawn on a quad just inside the wall plane;
// each pixel shows the backdrop in the direction you look through it, so it reads as a view into
// the distance (correct parallax for anything "infinitely far", like a skyline). Depth-tested
// normally, so real furniture in front of the wall (written by Ri/DepthOnly) still covers it.
//
// The backdrop is procedural: a dusk sky and three layers of city towers seen from a high floor
// (the "50th floor" brief). _Open animates the aperture from a slit to the full window, with a
// glowing edge. _Horizon sets how far below eye level the skyline sits (higher floor = lower).
Shader "Ri/WindowBackdrop"
{
    Properties
    {
        _Open ("Open", Range(0, 1)) = 1
        _EdgeColor ("Edge Colour", Color) = (1, 0.8, 0.45, 1)
        _SkyTop ("Sky Top", Color) = (0.08, 0.10, 0.28, 1)
        _SkyHorizon ("Sky Horizon", Color) = (0.95, 0.52, 0.30, 1)
        _CityColor ("City Colour", Color) = (0.07, 0.07, 0.12, 1)
        _WindowLight ("Window Light", Color) = (1, 0.82, 0.45, 1)
        _Horizon ("Horizon (radians below eye)", Range(0, 0.4)) = 0.12
        _Yaw ("Backdrop Yaw (degrees)", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "Window"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Open;
                half4 _EdgeColor;
                half4 _SkyTop;
                half4 _SkyHorizon;
                half4 _CityColor;
                half4 _WindowLight;
                float _Horizon;
                float _Yaw;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.uv = input.uv;
                return output;
            }

            // One layer of towers: returns 1 inside a building, and the window pattern in .y
            float2 Towers(float az, float el, float layer, float width, float minH, float maxH)
            {
                float cell = floor(az / width);
                float h = lerp(minH, maxH, Hash1(cell + layer * 31.7));
                float top = -_Horizon + h;
                float inside = step(el, top);
                // Window grid inside the building: columns by azimuth, rows by elevation.
                float fx = frac(az / width);
                float col = floor(fx * 6.0), row = floor((el + 1.0) * 260.0 / (1.0 + layer));
                float lit = step(0.62, Hash1(cell * 13.0 + col * 7.0 + row * 3.1 + layer));
                float gap = step(0.15, frac(fx * 6.0)) * step(0.3, frac((el + 1.0) * 260.0 / (1.0 + layer)));
                return float2(inside, lit * gap);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Aperture: an expanding rounded rectangle from the centre of the quad.
                float2 c = abs(input.uv - 0.5) * 2.0;           // 0 at centre, 1 at edge
                float open = saturate(_Open);
                float2 halfSize = float2(open, saturate(open * 1.4 - 0.05));
                float2 q = c - halfSize + 0.06;
                float dist = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - 0.06;
                clip(-dist);
                float edge = 1.0 - smoothstep(0.0, 0.05, -dist);

                // Backdrop by view direction.
                float3 dir = normalize(input.positionWS - GetCameraPositionWS());
                float yaw = radians(_Yaw);
                float2 xz = float2(dir.x * cos(yaw) - dir.z * sin(yaw), dir.x * sin(yaw) + dir.z * cos(yaw));
                float az = atan2(xz.x, xz.y);                  // -PI..PI
                float el = asin(clamp(dir.y, -1.0, 1.0));      // radians above eye level

                float t = saturate((el + _Horizon) / 0.9);
                half3 col = lerp(_SkyHorizon.rgb, _SkyTop.rgb, pow(t, 0.6));
                // Sun low on the horizon.
                float sun = exp(-80.0 * (pow(az - 0.4, 2.0) + pow(el + _Horizon - 0.06, 2.0)));
                col += half3(1.0, 0.75, 0.45) * sun * 1.5;

                // Three tower layers, far to near: darker and hazier far away.
                for (int i = 0; i < 3; i++)
                {
                    float layer = (float)i;
                    float width = 0.05 + 0.035 * layer;
                    float2 tw = Towers(az + layer * 1.3, el, layer, width, 0.01 + 0.02 * layer, 0.06 + 0.07 * layer);
                    half3 haze = lerp(_SkyHorizon.rgb, _CityColor.rgb, 0.45 + 0.25 * layer);
                    half3 b = lerp(haze, _WindowLight.rgb, tw.y * (0.35 + 0.3 * layer));
                    col = lerp(col, b, tw.x);
                }
                // Street glow far below.
                col += _WindowLight.rgb * 0.25 * saturate(1.0 - (el + _Horizon + 0.6) * 3.0);

                col = lerp(col, _EdgeColor.rgb, edge);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
