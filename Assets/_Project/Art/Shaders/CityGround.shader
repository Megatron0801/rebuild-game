// Streets of the city. The ruined and the restored mesh share this shader and one mask: around finished
// places only the restored one is drawn, elsewhere only the ruined one. The far edges fade into the sky.
Shader "Rebuild/City Ground"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        [Toggle] _After("Restored", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #define CITY_PLACES 12

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _After;
        CBUFFER_END
        float4 _CityHealed[CITY_PLACES];

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
        };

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

        // How far inside the healed part of the city a point lies, in metres; negative outside.
        float Healing(float2 p)
        {
            float inside = -100;
            for (int i = 0; i < CITY_PLACES; i++)
                if (_CityHealed[i].z > 0) inside = max(inside, _CityHealed[i].z - length(p - _CityHealed[i].xy));
            return inside + 0.5 * (Noise(p * 1.7) - 0.5) + 0.2 * (Noise(p * 7) - 0.5);
        }

        float Mask(float3 positionWS)
        {
            float healing = Healing(positionWS.xz);
            clip(_After > 0.5 ? healing : -healing - 0.00001);
            return healing;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            half4 _StreetSkyTop, _StreetSkyHaze;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half4 tangentWS : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = frame.normalWS;
                output.tangentWS = half4(frame.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float healing = Mask(input.positionWS);
                half3 relief = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv));
                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = normalize(mul(relief, half3x3(input.tangentWS.xyz, bitangent, input.normalWS)));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = 1;
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                surface.smoothness = 0.12;
                surface.normalTS = relief;
                surface.occlusion = 1;
                surface.alpha = 1;
                half3 colour = UniversalFragmentPBR(data, surface).rgb;
                // A thin bright seam where the city is being healed.
                colour += half3(0.5, 0.42, 0.2) * (_After * saturate(1 - healing * 9) * 0.5);

                // The model is 74 by 60 metres at a quarter of its size; its last metres melt into the backdrop.
                float2 p = input.positionWS.xz;
                float2 beyond = float2(abs(p.x) - 7.9, max(p.y - 6.0, -p.y - 8.0));
                half away = smoothstep(0, 1.15, length(max(beyond, 0)) + 0.35 * (Noise(p * 1.1) - 0.5) * step(0, max(beyond.x, beyond.y)));
                half2 uv = data.normalizedScreenSpaceUV;
                half3 sky = lerp(_StreetSkyHaze.rgb, _StreetSkyTop.rgb, smoothstep(0.55, 1.05, uv.y + 0.05 * sin(uv.x * 4 + 1)));
                return half4(lerp(colour, sky, away), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float3 _LightDirection;
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(output.positionWS, TransformObjectToWorldNormal(input.normalOS), _LightDirection)));
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Mask(input.positionWS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                Mask(input.positionWS);
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
