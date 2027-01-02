// BlockForge — peau réaliste (légère pour Quest 3) :
//  • diffusion sous la peau « pré-intégrée » : la lumière déborde dans l'ombre en rouge (oreilles, nez, doigts),
//  • double reflet spéculaire (film huileux + couche plus mate) avec Fresnel de la peau (F0 = 0,028),
//  • lumière transmise à contre-jour et léger velouté sur les contours, ombres portées, lumières ponctuelles, brouillard.
Shader "BlockForge/Skin"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Couleur de peau", Color) = (0.8, 0.62, 0.52, 1)
        _Smoothness ("Lissé", Range(0,1)) = 0.45
        _Scatter ("Diffusion sous la peau", Range(0,1)) = 0.6
        _ScatterColor ("Couleur de diffusion", Color) = (0.85, 0.22, 0.12, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Smoothness;
            half _Scatter;
            half4 _ScatterColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half   fog        : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            // Diffusion pré-intégrée approchée : chaque canal « enveloppe » plus ou moins l'ombre
            half3 SkinDiffuse(half ndl, half scatter)
            {
                half3 wrap = half3(0.55, 0.22, 0.14) * scatter;
                half3 d = saturate((ndl + wrap) / (1.0h + wrap));
                return d * d * (3.0h - 2.0h * d) * 0.5h + d * 0.5h;
            }

            half Spec(half3 n, half3 h, half rough)
            {
                half a = rough * rough;
                half a2 = a * a;
                half nh = saturate(dot(n, h));
                half d = nh * nh * (a2 - 1.0h) + 1.0h;
                return a2 / (PI * d * d + 1e-4h);
            }

            half3 LightSkin(Light l, half3 albedo, half3 n, half3 V, half rough, half atten)
            {
                half ndl = dot(n, l.direction);
                half3 diff = SkinDiffuse(ndl, _Scatter) * lerp(half3(1.0h, 1.0h, 1.0h), half3(1.0h, 0.92h, 0.88h), _Scatter);
                half3 h = normalize(l.direction + V);
                half vh = saturate(dot(V, h));
                half F = 0.028h + 0.972h * pow(1.0h - vh, 5.0h);
                half s = (Spec(n, h, rough) * 0.85h + Spec(n, h, saturate(rough * 1.8h)) * 0.15h) * F * saturate(ndl) * 0.25h;
                // contre-jour : la lumière traverse les parties fines
                half back = pow(saturate(dot(V, -l.direction)), 6.0h) * 0.25h * _Scatter;
                return l.color * atten * (albedo * diff + s + _ScatterColor.rgb * albedo * back);
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                half3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rough = saturate(1.0h - _Smoothness);
                rough = max(rough, 0.25h);

                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(sc);
                half3 col = LightSkin(sun, albedo, n, V, rough, sun.shadowAttenuation * sun.distanceAttenuation);

                #if defined(_ADDITIONAL_LIGHTS)
                half lampK = 1.0h / (1.0h + 2.2h * dot(sun.color, half3(0.3h, 0.5h, 0.2h)) * sun.shadowAttenuation * saturate(n.y * 0.5h + 0.5h));     // lampes discrètes en plein soleil
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS);
                    col += LightSkin(l, albedo, n, V, rough, l.distanceAttenuation * lampK);
                }
                #endif

                half3 amb = SampleSH(n);
                // velouté : fin duvet qui éclaircit les contours
                half rim = pow(1.0h - saturate(dot(n, V)), 3.0h) * 0.18h;
                col += albedo * amb + amb * rim;
                col = MixFog(col, i.fog);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V vertShadow (A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 ld = normalize(_LightPosition - p);
                #else
                    float3 ld = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, n, ld));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }

            half4 fragShadow (V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            V vertDepth (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half fragDepth (V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
