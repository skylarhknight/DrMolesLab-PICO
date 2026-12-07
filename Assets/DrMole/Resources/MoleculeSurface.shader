// Stylized studio lighting: readable, glossy molecules even without room lighting in MR.
// F17 depth occlusion: with the global SOFT_OCCLUSION keyword (set by the platform depth adapters) a model behind a
// real surface or hand fades out where the headset reports environment depth. The math is the soft occlusion shared
// by the PICO and Meta SDK includes (same global names); _EnvironmentOcclusionEnabled is 0 until depth arrives, so
// the variant draws exactly like the plain one without depth (and never outputs NaN from unset reprojection globals). Premultiplied output: alpha 0 lets passthrough through.
Shader "DrMole/MoleculeSurface"
{
    Properties
    {
        _BaseColor ("Color", Color) = (1,1,1,1)
        _Smoothness ("Gloss", Range(0,1)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "MoleculeSurface"
            Tags { "LightMode"="UniversalForward" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SOFT_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
                #define DRMOLE_EYE unity_StereoEyeIndex
            #else
                #define DRMOLE_EYE 0
            #endif
            #if defined(SOFT_OCCLUSION)
                TEXTURE2D_ARRAY(_PreprocessedEnvironmentDepthTexture);
                SAMPLER(sampler_PreprocessedEnvironmentDepthTexture);
                float4 _PreprocessedEnvironmentDepthTexture_TexelSize;
                float4x4 _EnvironmentDepthReprojectionMatrices[2];
                float4 _EnvironmentDepthZBufferParams;
                float _EnvironmentOcclusionEnabled;

                // 1 = visible, 0 = hidden behind the real world.
                // Until depth frames arrive the reprojection globals are unset (all zero): w = 0 would make the
                // math NaN, and NaN output reads as passthrough on device. Skip occlusion entirely in that state.
                float EnvironmentOcclusion(float3 positionWS)
                {
                    if (_EnvironmentOcclusionEnabled <= 0.0) return 1.0;
                    float4 depthSpace = mul(_EnvironmentDepthReprojectionMatrices[DRMOLE_EYE], float4(positionWS, 1.0));
                    if (depthSpace.w <= 1e-5) return 1.0;
                    float2 uv = (depthSpace.xy / depthSpace.w + 1.0) * 0.5 - 0.5 * _PreprocessedEnvironmentDepthTexture_TexelSize.xy;
                    float linearDepth = _EnvironmentDepthZBufferParams.x / ((depthSpace.z / depthSpace.w) + _EnvironmentDepthZBufferParams.y);
                    float low = (_EnvironmentDepthZBufferParams.x / linearDepth - _EnvironmentDepthZBufferParams.y + 1.0) * 0.5;
                    const float kRange = 1.0 / 1.04 - 1.0;
                    float rangeInv = 1.0 / (low * kRange - kRange);
                    float4 t = SAMPLE_TEXTURE2D_ARRAY(_PreprocessedEnvironmentDepthTexture, sampler_PreprocessedEnvironmentDepthTexture, uv, DRMOLE_EYE);
                    float3 minMaxMid = float3(1.0 - t.x, 1.0 - t.y, t.z + 1.0 - t.x);
                    float3 alphas = saturate((minMaxMid - low) * rangeInv);
                    float alpha = alphas.z;
                    if (alphas.y - alphas.x > 0.03) alpha = lerp(alphas.x, alphas.y, smoothstep(0.2, 0.8, t.z / max(t.w, 1e-5)));
                    float visible = lerp(1.0, alpha, saturate(_EnvironmentOcclusionEnabled));
                    return isnan(visible) ? 1.0 : saturate(visible);
                }
            #endif
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                // Soft overhead fill and two studio highlights, independent of passthrough exposure.
                half3 key = normalize(half3(-0.45, 0.75, -0.65));
                half diffuse = saturate(dot(n, key) * 0.5h + 0.5h);
                half facing = saturate(dot(n, v));
                half3 color = _BaseColor.rgb * (0.38h + 0.62h * diffuse);
                half3 h = normalize(key + v);
                half spec = pow(saturate(dot(n, h)), lerp(30.0h, 180.0h, _Smoothness));
                half soft = pow(saturate(dot(n, h)), 18.0h);
                half rim = pow(1.0h - facing, 4.0h);
                color += spec * 0.9h + soft * 0.12h + rim * half3(0.08h, 0.11h, 0.14h);
                #if defined(SOFT_OCCLUSION)
                    half visible = (half)EnvironmentOcclusion(input.positionWS);
                    return half4(color * visible, visible);
                #else
                    return half4(color, 1);
                #endif
            }
            ENDHLSL
        }
    }
}
