// Stylized studio lighting: readable, glossy molecules even without room lighting in MR.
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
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
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
