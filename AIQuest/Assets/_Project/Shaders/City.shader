// The Tokyo city outside the hotel's glass walls: one combined mesh of towers, roads and signs,
// built by TokyoCity.cs. Seen only through an opened wall (stencil == 1, written by the Ri/Breach
// mask), so it never shows through the real ceiling, floor or other walls. Real geometry at real
// distance, so leaning toward the glass gives true parallax: the street is ~78 m below.
//
// Per vertex: colour (base), uv0 = facade coordinates in metres (along, up),
// uv1.x = building seed, uv1.y = kind: 0 plain (roofs), 1 tower facade with windows,
// 2 neon sign (emissive, flickers), 3 red aviation beacon (blinks), 4 road (lanes, street-light pools),
// 5 pavement / plaza, 6 garage floor (bay lines), 7 fluorescent strip (garage ceiling).
// The garage uses its own material on this shader with a brighter _Ambient and a darker haze.
Shader "Ri/City"
{
    Properties
    {
        _FogColor ("Haze Colour", Color) = (0.16, 0.12, 0.2, 1)
        _FogDensity ("Haze Density", Float) = 0.0028
        _MoonDir ("Moon Direction", Vector) = (0.3, 0.6, 0.5, 0)
        _WindowWarm ("Window Warm", Color) = (1.0, 0.78, 0.5, 1)
        _WindowCool ("Window Cool", Color) = (0.72, 0.86, 1.0, 1)
        _StreetLight ("Street Light", Color) = (1.0, 0.72, 0.4, 1)
        _Ambient ("Ambient", Color) = (0.16, 0.16, 0.24, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "City"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ZTest LEqual
            Cull Back
            Stencil { Ref 1 Comp Equal }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                float _FogDensity;
                float4 _MoonDir;
                half4 _WindowWarm;
                half4 _WindowCool;
                half4 _StreetLight;
                half4 _Ambient;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float3 posWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.posWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.uv0 = input.uv0;
                o.uv1 = input.uv1;
                return o;
            }

            float hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }

            half3 Windows(float2 uv, float seed, half3 wall, float upness)
            {
                if (upness > 0.5) return wall;                       // roofs have no windows
                float style = hash(float3(seed, 1.0, 2.0));
                float lit = lerp(0.25, 0.7, hash(float3(seed, 3.0, 4.0)));
                float floorH = 3.4;
                float colW = style < 0.33 ? 1.5 : (style < 0.66 ? 2.6 : 1.1);
                float2 cell = float2(floor(uv.x / colW), floor(uv.y / floorH));
                float2 f = float2(frac(uv.x / colW), frac(uv.y / floorH));
                float glass;
                if (style < 0.33)      glass = step(0.14, f.x) * step(f.x, 0.86) * step(0.22, f.y) * step(f.y, 0.82);   // punched windows
                else if (style < 0.66) glass = step(0.3, f.y) * step(f.y, 0.86);                                      // ribbon windows
                else                   glass = step(0.25, f.x) * step(f.x, 0.95) * step(0.1, f.y);                    // curtain wall
                // Whole floors tend to be lit together (offices), with gaps.
                float on = step(hash(float3(seed, cell.y * 0.37, floor(cell.x / 4.0))), lit) * step(0.12, hash(float3(cell, seed)));
                float warm = hash(float3(seed, cell.y, 9.0));
                half3 lightCol = warm > 0.45 ? _WindowWarm.rgb : _WindowCool.rgb;
                lightCol *= 0.55 + 0.6 * hash(float3(cell.x, cell.y, seed + 5.0));
                half3 dark = wall * 0.35 + half3(0.02, 0.025, 0.04);
                half3 pane = lerp(dark, lightCol, on);
                return lerp(wall, pane, glass);
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 n = normalize(input.normalWS);
                float kind = input.uv1.y;
                float seed = input.uv1.x;
                half3 base = input.color.rgb;

                // Night lighting: dim moonlight, sky ambient, warm glow from the streets on the lower floors.
                float3 moon = normalize(_MoonDir.xyz);
                float ndl = saturate(dot(n, moon));
                half3 ambient = _Ambient.rgb * (0.6 + 0.4 * saturate(n.y));
                half3 col = base * (ambient + ndl * half3(0.22, 0.24, 0.32));

                if (kind < 0.5)            // plain: roofs, ledges
                {
                }
                else if (kind < 1.5)       // tower facade
                {
                    col = Windows(input.uv0, seed, col, abs(n.y));
                    float street = saturate(1.0 - input.uv0.y / 18.0);   // shop-front glow at street level
                    col += _StreetLight.rgb * street * street * 0.35 * (1.0 - abs(n.y));
                }
                else if (kind < 2.5)       // neon sign
                {
                    float flick = step(0.04, hash(float3(seed, floor(_Time.y * 9.0), 1.0)));
                    float scan = 0.85 + 0.15 * sin(input.uv0.y * 40.0);
                    col = base * (1.6 * scan) * lerp(0.25, 1.0, flick);
                }
                else if (kind < 3.5)       // aviation beacon
                {
                    float blink = step(frac(_Time.y * 0.6 + seed), 0.18);
                    col = lerp(half3(0.25, 0.02, 0.02), half3(1.0, 0.12, 0.08) * 2.0, blink);
                }
                else if (kind < 4.5)       // road: along = uv.x, across = uv.y (0 at the centre line)
                {
                    float across = abs(input.uv0.y);
                    float dash = step(frac(input.uv0.x / 6.0), 0.5) * step(across, 0.08);
                    float edge = step(abs(across - 5.6), 0.07);
                    float lane = step(frac(input.uv0.x / 4.0), 0.55) * step(abs(across - 2.8), 0.05);
                    col = base * ambient + half3(0.55, 0.5, 0.4) * (dash * 0.8 + edge * 0.5 + lane * 0.35);
                    // Pools of light under street lamps every 22 m, on both kerbs, and a wet sheen.
                    float along = frac(input.uv0.x / 22.0) - 0.5;
                    float pool = exp(-(along * along) * 140.0) * exp(-(across - 6.4) * (across - 6.4) * 0.12);
                    col += _StreetLight.rgb * pool * 0.55;
                }
                else if (kind < 5.5)       // pavement / plaza
                {
                    float along = frac(input.uv0.x / 22.0) - 0.5;
                    col += _StreetLight.rgb * exp(-(along * along) * 120.0) * 0.25;
                }
                else if (kind < 6.5)       // garage floor: parking bays 2.6 m wide, pools under the strip lights
                {
                    float bay = step(frac(input.uv0.x / 2.6), 0.03) * step(frac(input.uv0.y / 16.0), 0.34);
                    float stain = hash(float3(floor(input.uv0 * 0.7), 4.0)) * 0.08;
                    float2 c = frac(input.uv0 / float2(5.2, 8.0)) - 0.5;
                    float pool = exp(-dot(c, c) * 9.0);
                    col = base * (ambient + pool * 0.45 - stain) + half3(0.75, 0.72, 0.5) * bay * 0.5;
                }
                else                        // fluorescent strip
                {
                    float flick = 0.85 + 0.15 * step(0.02, hash(float3(seed, floor(_Time.y * 12.0), 2.0)));
                    col = base * 1.4 * flick;
                }

                float dist = length(input.posWS - GetCameraPositionWS());
                float fog = 1.0 - exp(-dist * _FogDensity);
                col = lerp(col, _FogColor.rgb, saturate(fog * 0.9));
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
