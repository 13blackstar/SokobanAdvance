Shader "Custom/StylizedTerrain"
{
    Properties
    {
        [Header(Base Colors)]
        _BaseColor ("Main Color", Color) = (0.48, 0.32, 0.22, 1)
        _SecondaryColor ("Strata / Layer Color", Color) = (0.36, 0.23, 0.16, 1)
        _SpeckleColor ("Pebble / Grain Color", Color) = (0.62, 0.45, 0.33, 1)

        [Header(Pattern Scale)]
        _StrataScale ("Strata Frequency (Vân tầng ngang)", Float) = 2.5
        _StrataWarp ("Strata Wave (Độ uốn lượn tầng)", Range(0, 2)) = 0.65
        _SpeckleScale ("Grain Scale (Kích thước hạt sỏi)", Float) = 7.0
        _SpeckleThreshold ("Grain Amount (Mật độ hạt)", Range(0.5, 0.98)) = 0.78

        [Header(Surface and Depth)]
        _BumpStrength ("Surface Relief (Độ gồ ghề bắt sáng)", Range(0, 1.5)) = 0.45
        _Smoothness ("Smoothness", Range(0, 1)) = 0.18
        _DepthDarken ("Abyss Darkening (Độ tối dần xuống đáy)", Range(0, 1)) = 0.55
        _DepthStartY ("Darken Start Y", Float) = 0.0
        _DepthEndY ("Darken End Y", Float) = -10.0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogCoord : TEXCOORD2;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondaryColor;
                half4 _SpeckleColor;
                float _StrataScale;
                float _StrataWarp;
                float _SpeckleScale;
                float _SpeckleThreshold;
                float _BumpStrength;
                half _Smoothness;
                float _DepthDarken;
                float _DepthStartY;
                float _DepthEndY;
            CBUFFER_END

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise3D(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);

                float n000 = Hash31(i + float3(0, 0, 0));
                float n100 = Hash31(i + float3(1, 0, 0));
                float n010 = Hash31(i + float3(0, 1, 0));
                float n110 = Hash31(i + float3(1, 1, 0));
                float n001 = Hash31(i + float3(0, 0, 1));
                float n101 = Hash31(i + float3(1, 0, 1));
                float n011 = Hash31(i + float3(0, 1, 1));
                float n111 = Hash31(i + float3(1, 1, 1));

                float nx00 = lerp(n000, n100, f.x);
                float nx10 = lerp(n010, n110, f.x);
                float nx01 = lerp(n001, n101, f.x);
                float nx11 = lerp(n011, n111, f.x);

                float nxy0 = lerp(nx00, nx10, f.y);
                float nxy1 = lerp(nx01, nx11, f.y);

                return lerp(nxy0, nxy1, f.z);
            }

            // Hàm tính độ cao bề mặt để vừa pha màu vừa tạo độ nhám ánh sáng
            float EvaluateRelief(float3 posWS, out float strataMask, out float speckleMask)
            {
                float warp = Noise3D(posWS * 1.4) * _StrataWarp;
                float strataWave = sin((posWS.y + warp) * _StrataScale * 6.28318);
                strataMask = smoothstep(-0.35, 0.55, strataWave);

                float grain = Noise3D(posWS * _SpeckleScale);
                speckleMask = smoothstep(_SpeckleThreshold, _SpeckleThreshold + 0.08, grain);

                return strataMask * 0.5 + speckleMask * 0.5;
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.fogCoord = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float strataMask, speckleMask;
                float h0 = EvaluateRelief(IN.positionWS, strataMask, speckleMask);

                // Tính độ nghiêng bề mặt giả lập (Procedural Bump) để bắt sáng Directional Light
                float eps = 0.035;
                float sDummy, spDummy;
                float hx = EvaluateRelief(IN.positionWS + float3(eps, 0, 0), sDummy, spDummy);
                float hy = EvaluateRelief(IN.positionWS + float3(0, eps, 0), sDummy, spDummy);
                float hz = EvaluateRelief(IN.positionWS + float3(0, 0, eps), sDummy, spDummy);

                float3 grad = float3(hx - h0, hy - h0, hz - h0) / eps;
                float3 normalWS = normalize(IN.normalWS - grad * (_BumpStrength * 0.12));

                // Phối trộn 3 lớp màu: màu nền, vân tầng ngang và hạt sỏi
                half3 albedo = lerp(_SecondaryColor.rgb, _BaseColor.rgb, strataMask);
                albedo = lerp(albedo, _SpeckleColor.rgb, speckleMask);

                // Tối dần tự nhiên khi cột kéo dài xuống vực sâu
                float depthFactor = saturate((_DepthStartY - IN.positionWS.y) / max(0.1, _DepthStartY - _DepthEndY));
                albedo *= lerp(1.0, 1.0 - _DepthDarken, depthFactor);

                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(IN.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                inputData.fogCoord = IN.fogCoord;
                inputData.bakedGI = SampleSH(normalWS);

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.specular = half3(0.15, 0.15, 0.15);
                surfaceData.smoothness = _Smoothness;
                surfaceData.occlusion = 1.0;
                surfaceData.alpha = 1.0;

                half4 color = UniversalFragmentBlinnPhong(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                return color;
            }
            ENDHLSL
        }

        // Giữ khả năng đổ bóng của cột xuống các bậc sàn thấp hơn
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}