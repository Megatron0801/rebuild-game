// Lit surface whose parts come together, or apart, one after another. Only used while a building
// is being restored. BuildingImporter stores each part's centre and turn in TEXCOORD2 and how it
// moves in TEXCOORD3 (x: 0 pops into place, 1 grows upwards, 2 switches; y: foot height).
Shader "Rebuild/Assemble"
{
    Properties
    {
        [MainTexture] _BaseMap("Colour", 2D) = "white" {}
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        [MainColor] _BaseColor("Tint", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor("Emission", Color) = (0, 0, 0, 0)
        _Metallic("Metallic", Range(0, 1)) = 0
        _Smoothness("Smoothness", Range(0, 1)) = 0.15
        _Progress("Progress", Range(0, 1)) = 1
        _Window("Share of the time one part takes", Range(0.001, 0.5)) = 0.24
        [Toggle] _Vanish("Taken apart", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Metallic;
            half _Smoothness;
            float _Progress;
            float _Window;
            float _Vanish;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 tangentOS : TANGENT;
            float2 uv : TEXCOORD0;
            float4 part : TEXCOORD2;
            float2 motion : TEXCOORD3;
        };

        // The old part is gone before the new one arrives, so the two never overlap.
        float3 Move(float3 position, float4 part, float2 motion)
        {
            float t = saturate((_Progress * (1 + _Window) - part.w) / _Window);
            t = _Vanish > 0.5 ? saturate(t * 2) : saturate(t * 2 - 1);
            float shown = _Vanish > 0.5 ? 1 - t * t : 1 + 2.4 * pow(t - 1, 3) + 1.4 * pow(t - 1, 2);
            if (motion.x > 1.5) return _Vanish > 0.5 ? (t < 1 ? position : part.xyz) : (t > 0 ? position : part.xyz);
            if (motion.x > 0.5)
            {
                shown = _Vanish > 0.5 ? 1 - t : t * t * (3 - 2 * t);
                position.y = motion.y + (position.y - motion.y) * shown;
                return shown <= 0 ? part.xyz : position;
            }
            if (t <= 0 && _Vanish < 0.5) return part.xyz;
            position = part.xyz + (position - part.xyz) * max(shown, 0);
            position.y += (1 - t) * (1 - t) * 0.9 * (1 - _Vanish) - t * 0.25 * _Vanish;
            return position;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS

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
                output.positionWS = TransformObjectToWorld(Move(input.positionOS.xyz, input.part, input.motion));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                VertexNormalInputs frame = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = frame.normalWS;
                output.tangentWS = half4(frame.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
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
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;
                surface.metallic = _Metallic;
                surface.smoothness = _Smoothness;
                surface.normalTS = relief;
                surface.emission = _EmissionColor.rgb;
                surface.occlusion = 1;
                surface.alpha = 1;
                return half4(UniversalFragmentPBR(data, surface).rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float3 _LightDirection;

            float4 Vertex(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(Move(input.positionOS.xyz, input.part, input.motion));
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(input.normalOS), _LightDirection)));
            }

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            float4 Vertex(Attributes input) : SV_POSITION { return TransformObjectToHClip(Move(input.positionOS.xyz, input.part, input.motion)); }
            half4 Fragment(float4 position : SV_POSITION) : SV_Target { return position.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(Move(input.positionOS.xyz, input.part, input.motion));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
