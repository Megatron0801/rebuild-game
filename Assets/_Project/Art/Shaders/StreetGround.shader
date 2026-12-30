// The street going on past the modelled plot: lawn, pavement and cobbles by position, fading into the haze.
Shader "Rebuild/Street Ground"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-100" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half4 _StreetLawn, _StreetPaving, _StreetRoad;

            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(0.1031, 0.1137));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x), lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
            }

            // Rows of stones, every second row shifted: x is the joint, y the stone's own shade.
            half2 Stones(float2 p, float2 size)
            {
                p /= size;
                float2 soft = fwidth(p) + 0.04;
                float row = floor(p.y);
                p.x += 0.5 * fmod(abs(row), 2) + Hash(float2(row, 3)) * 0.3;
                float2 inside = abs(frac(p) - 0.5);
                half joint = max(smoothstep(0.46 - soft.x, 0.5, inside.x), smoothstep(0.46 - soft.y, 0.5, inside.y));
                return half2(joint, Hash(floor(p) + 17));
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 p = input.positionWS.xz;
                half2 cobble = Stones(p, float2(0.42, 0.3)), slab = Stones(p, float2(1.1, 0.8));
                half3 road = _StreetRoad.rgb * (0.84 + 0.3 * cobble.y) * (1 - 0.45 * cobble.x);
                half3 paving = _StreetPaving.rgb * (0.9 + 0.18 * slab.y) * (1 - 0.35 * slab.x);
                half3 lawn = _StreetLawn.rgb * (0.78 + 0.3 * Noise(p * 1.3) + 0.14 * Noise(p * 9));
                half edge = p.y + 0.06 * (Noise(p * 3) - 0.5);
                // Lawn, pavement, road and the pavement on the other side.
                half3 colour = lerp(lawn, paving, smoothstep(2.9, 3.05, edge));
                colour = lerp(colour, road, smoothstep(5.55, 5.65, edge));
                colour = lerp(colour, paving, smoothstep(10.4, 10.5, edge));
                colour *= 0.92 + 0.16 * Noise(p * 0.5);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 light = SampleSH(half3(0, 1, 0)) + sun.color * (saturate(sun.direction.y) * sun.shadowAttenuation);
                // The street runs on further than the plots beside it.
                float beyond = length(max(abs(p - float2(0, 3.5)) - float2(7, 8.5), 0) * float2(0.8, 1));
                half alpha = 1 - smoothstep(0.5, 7.5, beyond + 1.2 * (Noise(p * 0.6) - 0.5));
                return half4(colour * light, alpha);
            }
            ENDHLSL
        }
    }
}
