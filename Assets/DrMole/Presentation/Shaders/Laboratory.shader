// Baked diffuse room lighting; haze applies only to these environment materials.
// No depth texture, additional-light loop, screen pass or lens-stencil writes.
Shader "DrMole/Laboratory"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base color", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _UseVertexColor ("Linear vertex colors", Float) = 1
        _Emission ("Quiet luminous surface", Range(0,1)) = 0
        _HazeColor ("Distant air", Color) = (.73,.80,.84,1)
        _HazeStart ("Haze start meters", Float) = 2
        _HazeRange ("Haze range meters", Float) = 4
        _HazeStrength ("Maximum haze", Range(0,.15)) = .06
        [HideInInspector][NoScaleOffset] unity_Lightmaps ("unity_Lightmaps", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_LightmapsInd ("unity_LightmapsInd", 2DArray) = "" {}
        [HideInInspector][NoScaleOffset] unity_ShadowMasks ("unity_ShadowMasks", 2DArray) = "" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Back ZWrite On
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _HazeColor;
            half _UseVertexColor, _Emission, _HazeStrength;
            float _HazeStart, _HazeRange;
        CBUFFER_END
        // The baked probe basis rotates with the authored room, not the user's head.
        float4x4 _LaboratoryWorldToLocal;
        half3 LaboratoryAlbedo(float2 uv, half4 color)
        {
            return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb
                * lerp(half3(1,1,1), color.rgb, _UseVertexColor);
        }
        ENDHLSL
        Pass
        {
            Name "LaboratoryForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 lightmapUV : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 lightmapUV : TEXCOORD3;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.lightmapUV = input.lightmapUV * unity_LightmapST.xy + unity_LightmapST.zw;
                output.color = input.color;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 normal = normalize(input.normalWS);
                half3 lighting;
                #if defined(LIGHTMAP_ON)
                    lighting = SampleLightmap(input.lightmapUV, normal);
                #else
                    half3 roomNormal = normalize(mul((float3x3)_LaboratoryWorldToLocal, normal));
                    Light key = GetMainLight();
                    lighting = max(SampleSH(roomNormal), half3(.12,.14,.16))
                        + key.color * (saturate(dot(normal, key.direction)) * .25h);
                #endif
                // Keep enamel bevels readable on the mobile LDR target. Compress bright
                // diffuse irradiance before multiplying by the artist's palette color.
                half3 highlight = max(lighting - .75h, 0);
                lighting = min(lighting, .75h) + (.25h * highlight) / (.25h + highlight);
                half3 albedo = LaboratoryAlbedo(input.uv, input.color);
                half3 result = albedo * lerp(lighting, half3(1,1,1), _Emission);
                half haze = saturate((distance(GetCameraPositionWS(), input.positionWS) - _HazeStart)
                    / max(_HazeRange, .01)) * _HazeStrength;
                return half4(lerp(result, _HazeColor.rgb, haze), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex metaVert
            #pragma fragment metaFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            struct MetaAttributes { float4 positionOS:POSITION; float2 uv:TEXCOORD0; float2 uv1:TEXCOORD1; float2 uv2:TEXCOORD2; half4 color:COLOR; };
            struct MetaVaryings { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            MetaVaryings metaVert(MetaAttributes input)
            {
                MetaVaryings output;
                output.positionCS = MetaVertexPosition(input.positionOS, input.uv1, input.uv2, unity_LightmapST, unity_DynamicLightmapST);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.color = input.color;
                return output;
            }
            half4 metaFrag(MetaVaryings input):SV_Target
            {
                MetaInput meta = (MetaInput)0;
                meta.Albedo = LaboratoryAlbedo(input.uv, input.color);
                meta.Emission = meta.Albedo * _Emission * .3h;
                return MetaFragment(meta);
            }
            ENDHLSL
        }
    }
}
