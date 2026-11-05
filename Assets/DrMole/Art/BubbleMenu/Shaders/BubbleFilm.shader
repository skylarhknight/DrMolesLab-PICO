// A single front-face soap-film shell: no camera texture, scene depth, refraction, or bloom required.
Shader "DrMole/BubbleFilm"
{
    Properties
    {
        _Tint ("Film tint", Color) = (0.76, 0.92, 1, 1)
        _Glow ("Rim glow", Range(0, 1)) = 0.08
        _Opacity ("Film opacity", Range(0, 1)) = 0.82
        _WobbleAmplitude ("Surface wobble", Range(0, 0.025)) = 0.012
        _SurfaceTime ("Surface time (driven by BubbleVisual)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "BubbleFilm"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Glow;
                half _Opacity;
                float _WobbleAmplitude;
                float _SurfaceTime;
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
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                // Slow, low-order surface modes: at most 1.2% of the radius at the default
                // amplitude. A per-bubble clock freezes the shape for reduced motion.
                float3 direction = normalize(input.positionOS.xyz);
                float a = 0.5 * sin(_SurfaceTime * 1.05 + 0.4);
                float b = 0.3 * sin(_SurfaceTime * 0.73 + 1.2);
                float c = 0.2 * cos(_SurfaceTime * 0.91 + 0.7);
                float wave = a * (direction.x * direction.x - direction.y * direction.y)
                    + b * (3.0 * direction.z * direction.z - 1.0) * 0.5
                    + c * 2.0 * direction.x * direction.y;
                float radius = 1.0 + _WobbleAmplitude * wave;
                float3 gradient = float3(2.0 * a * direction.x + 2.0 * c * direction.y,
                    -2.0 * a * direction.y + 2.0 * c * direction.x, 3.0 * b * direction.z);
                gradient -= direction * dot(direction, gradient);
                float3 normalOS = normalize(input.normalOS - _WobbleAmplitude * gradient / radius);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz * radius);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half Band(float radius, float center, float width, float feather)
            {
                return 1.0h - smoothstep(width, width + feather, abs(radius - center));
            }

            // Accumulate paint-like reflection layers without filling in the clear center.
            void Coat(inout half4 film, half3 color, half alpha)
            {
                film.rgb = film.rgb * (1.0h - alpha) + color * alpha;
                film.a = film.a * (1.0h - alpha) + alpha;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half3 n = normalize(input.normalWS);
                half3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(n, v));
                half grazing = 1.0h - facing;
                half rim = grazing * grazing;
                float3 normalVS = mul((float3x3)GetWorldToViewMatrix(), n);
                float angle = atan2(normalVS.y, normalVS.x);
                float radius = sqrt(saturate(1.0 - facing * facing));
                float feather = 0.007 + fwidth(radius) * 0.8;

                // Broken pastel ribbons and curved white reflections, inspired by illustrated
                // soap film. Their surface coordinates follow the deformed normals in each eye.
                half upperArc = smoothstep(0.30, 0.65, cos(angle - 2.13));
                half lowerArc = smoothstep(0.45, 0.78, cos(angle + 0.95));
                half arcs = max(upperArc, lowerArc * 0.78h);
                float bend = sin(angle * 3.0 + 0.7) * 0.014 + sin(angle * 5.0) * 0.005;
                half tintStrength = saturate(_Glow * 1.4h);
                half3 cyan = lerp(half3(0.34h, 0.87h, 1.0h), _Tint.rgb, tintStrength);
                half3 pink = lerp(half3(1.0h, 0.57h, 0.77h), _Tint.rgb, tintStrength);
                half3 yellow = lerp(half3(0.94h, 0.98h, 0.47h), _Tint.rgb, tintStrength);
                half baseAlpha = 0.006h + rim * (0.10h + _Glow * 0.20h);
                half4 film = half4(_Tint.rgb * baseAlpha, baseAlpha);
                Coat(film, cyan, Band(radius, 0.835 + bend, 0.025, feather * 2.0) * arcs * 0.65h);
                Coat(film, pink, Band(radius, 0.897 + bend, 0.023, feather * 1.5) * arcs * 0.68h);
                Coat(film, yellow, Band(radius, 0.945 + bend * 0.5, 0.016, feather) * arcs * 0.65h);

                half brokenRim = 0.25h + 0.75h * smoothstep(-0.5, 0.65, sin(angle * 3.0 + 0.6));
                half whiteLip = Band(radius, 0.991, 0.006, feather * 0.4) * brokenRim * 0.72h;
                half upperGlint = Band(radius, 0.765 + sin(angle * 2.0) * 0.028,
                    0.025 + upperArc * 0.009, feather) * smoothstep(0.87, 0.96, cos(angle - 2.0));
                half lowerGlint = Band(radius, 0.86, 0.014, feather)
                    * smoothstep(0.94, 0.985, cos(angle + 0.72));
                half dots = (1.0h - smoothstep(0.009, 0.024, length(normalVS.xy - float2(-0.73, -0.55))))
                    + (1.0h - smoothstep(0.006, 0.017, length(normalVS.xy - float2(0.73, 0.54))));
                Coat(film, half3(1.0h, 0.99h, 0.98h), saturate(whiteLip + upperGlint * 0.94h + lowerGlint * 0.85h + dots));
                half3 color = film.rgb / max(film.a, 0.001h);
                color += rim * _Glow * _Tint.rgb * 0.28h;
                return half4(color, saturate(film.a * _Opacity * _Tint.a));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
