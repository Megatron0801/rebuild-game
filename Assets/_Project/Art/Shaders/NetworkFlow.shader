// Water or power running along a line. The band fills from the middle outwards, or inwards from its edge.
Shader "Rebuild/NetworkFlow"
{
    Properties
    {
        [HDR] _Color("Colour", Color) = (0.2, 0.7, 1, 1)
        _Speed("Speed", Float) = 1.6
        _Fill("Fill", Range(0, 1)) = 1
        [Toggle] _Inward("Inward", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+10" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Speed, _Fill, _Inward;
            CBUFFER_END
            float _Calm;

            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vertex(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.uv = uv;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                // Along the flow, whichever way it runs.
                float along = _Inward > 0.5 ? 1 - input.uv.y : input.uv.y;
                clip(_Fill - along);
                float across = abs(input.uv.x * 2 - 1);
                float wave = 0.5 + 0.5 * sin((along - _Time.y * _Speed * (1 - _Calm)) * 12.566);
                half3 colour = _Color.rgb * (0.7 + 0.6 * wave * (1 - across * across));
                colour += 0.8 * _Color.rgb * smoothstep(0.12, 0, _Fill - along) * step(_Fill, 0.99);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
