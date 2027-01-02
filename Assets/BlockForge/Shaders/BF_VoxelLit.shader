// BlockForge — éclairage des blocs : atlas HD, occlusion ambiante par sommet (couleur R),
// soleil avec ombres, lumière ambiante, lumières ponctuelles (torches) et brouillard.
// Compatible VR (stéréo instanciée / multiview Quest) et SRP Batcher.
Shader "BlockForge/VoxelLit"
{
    Properties
    {
        _BaseMap ("Atlas", 2D) = "white" {}
        _BaseColor ("Couleur", Color) = (1,1,1,1)
        _AOStrength ("Occlusion ambiante", Range(0,1)) = 1
        _Wrap ("Lumière enveloppante", Range(0,1)) = 0.15
        _Bump ("Relief", Range(0,0.2)) = 0.05
        _Spec ("Brillance", Range(0,1)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _AOStrength;
            half _Wrap;
            half _Bump;
            half _Spec;
        CBUFFER_END
        float _BF_Rain;
        float4 _BF_Flora;    // couleur de la végétation de la planète (a = force)
        float4 _BF_Ground;   // teinte du sol
        float _BF_Dark;      // clarté minimale des lieux fermés (vision nocturne)
        // Teinte de la lumière d'un bloc : braise, lampe chaude, blanc froid, cyan, violet
        half3 BFHue(half h)
        {
            half3 c = lerp(half3(1.0, 0.26, 0.06), half3(1.0, 0.68, 0.34), saturate(h * 3.0h));
            c = lerp(c, half3(0.82, 0.94, 1.0), saturate(h * 3.0h - 1.0h));
            c = lerp(c, half3(0.34, 0.86, 1.0), saturate(h * 5.5h - 3.63h));
            return lerp(c, half3(0.66, 0.42, 1.0), saturate(h * 6.6h - 5.6h));
        }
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
            #define BFC_S(uv) SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, uv, 1.5)
            #include "BF_Clouds.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  color      : TEXCOORD3;
                half   fog        : TEXCOORD4;
                half4  glow       : TEXCOORD6;   // lumière des blocs voisins (rgb), bloc lumineux lui-même (a)
                half4  land       : TEXCOORD5;   // teinte de l'herbe à cet endroit, ombre des nuages (calculées par sommet : très léger)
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
                o.color = v.color;
                half bl = 1.0h - v.color.b; half flick = 1.0h + 0.05h * sin(_Time.y * 7.0 + p.positionWS.x * 2.1 + p.positionWS.z * 1.7) * saturate(1.0h - v.color.a * 2.2h);
                o.glow = half4(BFHue(v.color.a) * (bl * bl * flick), saturate((bl - 0.94h) * 20.0h));
                o.fog = ComputeFogFactor(p.positionCS.z);
                o.land = half4(BFGrass(p.positionWS.xz + p.positionWS.y * 0.7), BFCloudShadow(p.positionWS));
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                // Planètes : l'herbe et les feuillages prennent la couleur de la flore locale
                half veg0 = saturate((albedo.g - max(albedo.r, albedo.b)) * 14.0h), veg = veg0 * _BF_Flora.a;
                half lumV = dot(albedo.rgb, half3(0.25, 0.6, 0.15));
                // sur Terre : vert naturel, varié à grande échelle, au lieu du vert uniforme des textures
                float3 natural = i.land.rgb * clamp(lumV * 4.1, 0.25, 1.9);
                albedo.rgb = lerp(albedo.rgb, natural, veg0 * (1.0 - _BF_Flora.a) * 0.88);
                albedo.rgb = lerp(albedo.rgb, _BF_Flora.rgb * (lumV * 4.2h + 0.12h), veg);
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                // Relief par pixel (gradient de surface, méthode des dérivées) : la luminance de la texture sert de hauteur
                float dist = length(_WorldSpaceCameraPos - i.positionWS);
                float bump = _Bump * saturate(1.5 - dist / 24.0);
                if (bump > 0.001)
                {
                    float h = dot(albedo.rgb, float3(0.3, 0.59, 0.11));
                    bump *= 0.45 / (0.25 + h);        // même relief sur les blocs clairs (sable, neige, Lune) et sombres
                    float3 dpdx = ddx(i.positionWS), dpdy = ddy(i.positionWS);
                    float dhdx = ddx(h), dhdy = ddy(h);
                    float3 r1 = cross(dpdy, n), r2 = cross(n, dpdx);
                    float det = dot(dpdx, r1);
                    if (abs(det) > 1e-8)
                    {
                        float3 grad = (dhdx * r1 + dhdy * r2) / det;
                        n = normalize(n - grad * bump * 1.5);
                    }
                }
                // Pluie : les surfaces exposées au ciel deviennent sombres et brillantes
                half wet = _BF_Rain * saturate(i.normalWS.y) * saturate(i.color.r * 1.3 - 0.2);
                albedo.rgb *= lerp(1.0h, 0.62h, wet);
                half ao = lerp(1.0h, i.color.r, _AOStrength);
                ao = ao * ao * (3.0h - 2.0h * ao) * 0.35h + ao * 0.65h; // courbe douce

                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(sc);
                sun.color *= i.land.a;
                half ndl = saturate((dot(n, sun.direction) + _Wrap) / (1.0h + _Wrap));
                half3 direct = sun.color * (ndl * sun.shadowAttenuation * sun.distanceAttenuation);
                // Reflet spéculaire (Blinn-Phong normalisé) : léger à sec, marqué sous la pluie
                half gloss = lerp(24.0h, 110.0h, wet);
                half3 H = normalize(sun.direction + V);
                half spec = pow(saturate(dot(n, H)), gloss) * (gloss + 8.0h) / 25.0h * lerp(_Spec * 0.15h, 0.28h, wet);
                half3 specular = sun.color * spec * sun.shadowAttenuation * ndl;
                // Ciel visible : grottes, intérieurs et sous-bois sombres ; le soleil n'entre pas dans un lieu fermé
                half sky = i.color.g;
                direct *= smoothstep(0.0h, 0.16h, sky); specular *= saturate(sky * 4.0h);

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount(); half3 lamps = 0;
                for (uint li = 0u; li < count; li++)
                {
                    Light l = GetAdditionalLight(li, i.positionWS);
                    lamps += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction) * 0.8h + 0.2h));
                }
                direct += lamps / (1.0h + 2.2h * dot(direct, half3(0.3h, 0.5h, 0.2h)));     // une torche se voit peu en plein soleil
                #endif

                half3 ambient = BFAMB(n) * lerp((half)_BF_Dark, 1.0h, sky * (1.6h - 0.6h * sky)) + half3(0.012h, 0.014h, 0.020h) * (1.0h - sky);
                // Ciel reflété en rasant (Fresnel) sur les surfaces mouillées
                half fres = pow(1.0h - saturate(dot(n, V)), 5.0h) * wet * 0.5h;
                half3 lit = ambient * ao + direct * lerp(1.0h, ao, 0.45h);
                // Lumière des blocs : forte dans le noir, discrète en plein jour (l'œil s'adapte)
                half3 glow = i.glow.rgb * (lerp(1.0h, ao, 0.6h) * 1.55h / (1.0h + 2.6h * dot(lit, half3(0.3h, 0.5h, 0.2h)))); glow /= 1.0h + 0.55h * max(glow.r, max(glow.g, glow.b));   // pas de blanc brûlé
                half3 col = albedo.rgb * (lit + glow) + specular * ao + BFAMB(reflect(-V, n)) * (fres * sky);
                col += albedo.rgb * lerp(half3(1, 1, 1), i.glow.rgb, 0.35h) * i.glow.a * (0.66h / (1.0h + 1.5h * dot(lit, half3(0.3h, 0.5h, 0.2h))));
                half hi = max(col.r, max(col.g, col.b)); if (hi > 0.58h) col *= (0.58h + (hi - 0.58h) / (1.0h + (hi - 0.58h) * 2.1h)) / hi;     // hautes lumières douces : le sable au soleil garde son grain et sa couleur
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

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
