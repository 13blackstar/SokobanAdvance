Shader "Custom/MonumentGradient"
{
    Properties
    {
        _TopColor ("Top Color", Color) = (0.53, 0.81, 0.98, 1)
        _MidColor ("Middle Color", Color) = (0.78, 0.93, 0.88, 1)
        _BottomColor ("Bottom Color", Color) = (0.95, 0.96, 0.86, 1)
        _MidPoint ("Middle Position", Range(0.05, 0.95)) = 0.45
    }
    SubShader
    {
        Tags { "RenderType"="Background" "Queue"="Background" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _MidColor;
                half4 _BottomColor;
                half _MidPoint;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                OUT.positionHCS = TransformObjectToHClip(IN.positionOS.xyz);
                OUT.uv = IN.uv;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float t = saturate(IN.uv.y);
                half4 col;
                if (t < _MidPoint)
                {
                    col = lerp(_BottomColor, _MidColor, t / _MidPoint);
                }
                else
                {
                    col = lerp(_MidColor, _TopColor, (t - _MidPoint) / (1.0 - _MidPoint));
                }
                return col;
            }
            ENDHLSL
        }
    }
}