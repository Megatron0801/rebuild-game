// A quiet glow along the edge of pieces that can be lifted now. Drawn on top of their own material.
Shader "Rebuild/Rim"
{
    Properties
    {
        [HDR] _Colour("Colour", Color) = (1, 0.85, 0.55, 1)
        _Power("Sharpness", Range(0.5, 6)) = 2.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float _Calm;

            CBUFFER_START(UnityPerMaterial)
                half4 _Colour;
                half _Power;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vertex(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half edge = pow(1 - saturate(dot(normalize(input.normalWS), GetWorldSpaceNormalizeViewDir(input.positionWS))), _Power);
                half pulse = 0.6 + 0.4 * (1 - _Calm) * sin(_Time.y * 3.2);
                return half4(_Colour.rgb * ((edge + 0.1) * pulse), 0);
            }
            ENDHLSL
        }
    }
}
