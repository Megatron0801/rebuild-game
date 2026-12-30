// A window lit from inside: a picture that glows and needs no other light.
Shader "Rebuild/LitWindow"
{
    Properties
    {
        _MainTex("Picture", 2D) = "white" {}
        [HDR] _Tint("Tint", Color) = (1.7, 1.25, 0.8, 1)
        _Strength("Strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                half _Strength;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vertex(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.uv = uv * _MainTex_ST.xy + _MainTex_ST.zw;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                half3 colour = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;
                return half4(colour * _Tint.rgb * _Strength, 1);
            }
            ENDHLSL
        }
    }
}
