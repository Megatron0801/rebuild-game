// Sky behind a street: a vertical gradient that is haziest where the ground fades out.
Shader "Rebuild/Backdrop"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Background" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite Off
            ZTest Always
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            half4 _StreetSkyTop, _StreetSkyHaze;

            struct Varyings { float4 positionCS : SV_POSITION; };

            // The quad covers the screen wherever it stands.
            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = float4(positionOS.xy * 2, UNITY_RAW_FAR_CLIP_VALUE, 1);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                half height = smoothstep(0.55, 1.05, uv.y + 0.05 * sin(uv.x * 4 + 1));
                return half4(lerp(_StreetSkyHaze.rgb, _StreetSkyTop.rgb, height), 1);
            }
            ENDHLSL
        }
    }
}
