Shader "FirepowerLoop/Weather/GroundFog"
{
    Properties
    {
        _FogColor ("Fog Color", Color) = (0.67, 0.74, 0.71, 1)
        _FogStrength ("Fog Strength", Range(0, 1)) = 0
        _FogTime ("Battle Time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-80" "RenderType" = "Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FogColor;
                float _FogStrength;
                float _FogTime;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 localPosition : TEXCOORD0;
            };

            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS);
                output.localPosition = positionOS.xz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 缓慢横移的宽雾带叠加低频扰动，边缘隐入地表。
                float2 p = input.localPosition;
                float wind = p.x * 0.15 - _FogTime * 0.23;
                float ribbon = sin(p.y * 0.73 + sin(wind) * 1.3);
                float cloud = sin(wind * 1.7 + p.y * 0.19) * 0.5 + 0.5;
                float haze = smoothstep(-0.15, 0.95, ribbon) * (0.28 + cloud * 0.72);
                float edge = 1.0 - smoothstep(28.0, 36.0, max(abs(p.x), abs(p.y)));
                return half4(_FogColor.rgb, (0.032 + haze * 0.18) * edge * _FogStrength);
            }
            ENDHLSL
        }
    }
}
