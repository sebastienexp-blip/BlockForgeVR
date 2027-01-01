// BlockForge — ciel réaliste : dégradé atmosphérique, halo du soleil, crépuscules, nuages éclairés, cirrus,
// lune avec cratères, voie lactée, passage progressif à l'espace. Une seule passe, 7 lectures de texture au plus.
Shader "BlockForge/Sky"
{
    Properties { _Dummy ("-", Float) = 0 }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BF_Clouds.hlsl"

            float4 _BF_Zen, _BF_Hor, _BF_DuskCol;   // DuskCol.a = force du crépuscule
            float4 _BF_MoonDirG;                    // w = visibilité de la lune
            float4 _BF_SkyK;                        // x nuit (étoiles), y gris, z visibilité du disque, w taille du soleil

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float y = d.y, up = saturate(y);
                float night = _BF_SkyK.x, gray = _BF_SkyK.y;
                float3 c = lerp(_BF_Hor.rgb, _BF_Zen.rgb, sqrt(up));

                float mu = dot(d, _BF_SunDirG.xyz), m01 = mu * 0.5 + 0.5, sm = saturate(mu);
                float m2 = m01 * m01;
                c += _BF_DuskCol.rgb * (_BF_DuskCol.a * m2 * m2 * exp(-up * 5.0) * 0.55);
                float sv = _BF_SunDirG.w;
                c += _BF_SunColG.rgb * (sv * (pow(sm, 7.0) * 0.10 + pow(sm, 48.0) * 0.16 + pow(sm, 420.0) * 0.5) * (1.0 - 0.8 * _BF_SpaceG));

                // Espace : fond noir, halo serré autour du soleil
                float3 sp = _BF_SunColG.rgb * (pow(sm, 260.0) * 0.55 + pow(sm, 24.0) * 0.05);
                c = lerp(c, sp, _BF_SpaceG);
                float disc = smoothstep(_BF_SkyK.w, _BF_SkyK.w + (1.0 - _BF_SkyK.w) * 0.45, mu);
                c += _BF_SunColG.rgb * (disc * 6.0 * _BF_SkyK.z);

                float stars = max(night * (1.0 - gray), _BF_SpaceG);
                UNITY_BRANCH
                if (stars > 0.01)
                {
                    // voie lactée
                    float bd = dot(d, float3(0.5026, 0.4222, -0.7539));
                    float band = exp(-bd * bd * 9.0);
                    // coordonnées le long de la bande (longitude galactique) : aucune déformation près de l'horizon
                    const float3 e1 = float3(0.7539, 0.0, 0.5026) / 0.9061, e2 = cross(float3(0.5026, 0.4222, -0.7539), e1);
                    float gl = atan2(dot(d, e1), dot(d, e2)) * 0.159155;
                    float g1 = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, float2(gl * 2.0, bd * 0.36 + 0.21), 0).r;
                    float g2 = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, float2(gl * 6.0, bd * 1.05), 1).g;
                    float g3 = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, float2(gl * 17.0, bd * 2.9 + 0.4), 0).g;
                    g2 = g2 * 0.72 + g3 * 0.28;
                    float mw = band * saturate(g1 * 1.5 - 0.35) * (0.55 + 0.9 * g2) * (1.0 - 0.75 * exp(-bd * bd * 160.0) * saturate(g2 * 2.2 - 0.4));
                    float3 mwc = lerp(float3(0.20, 0.215, 0.42), float3(0.42, 0.25, 0.30), saturate(g2 * 1.6 - 0.5) * band);
                    c += mwc * (mw * 0.40 * stars * lerp(saturate(y * 4.0 + 0.2), 1.0, _BF_SpaceG));
                }
                float mv = _BF_MoonDirG.w;
                UNITY_BRANCH
                if (mv > 0.01)
                {
                    float3 L = _BF_MoonDirG.xyz;
                    float md = dot(d, L);
                    float3 r = normalize(float3(L.z, 0.0, -L.x)), u = cross(L, r);
                    float2 m = float2(dot(d, r), dot(d, u)) / 0.047;
                    float r2 = dot(m, m);
                    c += float3(0.34, 0.45, 0.79) * (mv * (pow(saturate(md), 900.0) * 0.35 + pow(saturate(md), 60.0) * 0.07));
                    if (md > 0.0 && r2 < 1.06)
                    {
                        float nz = sqrt(saturate(1.0 - r2));
                        float li = saturate(m.x * 0.52 + m.y * 0.22 + nz * 0.83);
                        float cr = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, m * 0.11 + float2(0.3, 0.62), 0).r;
                        float c2 = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, m * 0.3, 1).g;
                        float al = 0.50 + 0.50 * smoothstep(0.32, 0.62, cr) + (c2 - 0.5) * 0.35;
                        float3 mc = float3(0.91, 0.89, 0.79) * (li * al * 1.05);
                        c = lerp(c, c * 0.25 + mc, smoothstep(1.03, 0.95, r2) * mv);
                    }
                }

                // nuages (on traverse la couche en montant : ils grandissent puis passent en dessous)
                float rel = _BF_CloudH.x - _WorldSpaceCameraPos.y;
                float below = saturate(rel * 0.08);
                float fade = smoothstep(0.015, 0.16, y) * below * (1.0 - _BF_SpaceG);
                float k = max(rel, 6.0) / (up + 0.14);
                float2 wp = _WorldSpaceCameraPos.xz + d.xz * k;
                float2 uv = wp * _BF_Cloud.y + _BF_Cloud.zw;
                float2 cu = d.xz / (up + 0.14);
                float ci = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, cu * float2(0.035, 0.11) + _BF_Cloud.zw * 0.4).b
                         * SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, cu * float2(0.06, 0.05) + 0.4).r;
                ci = smoothstep(0.24, 0.62, ci) * 0.42 * (1.0 - gray) * smoothstep(0.015, 0.16, y) * (1.0 - _BF_SpaceG) * _BF_CloudH.w;
                c = lerp(c, lerp(_BF_CloudLit.rgb, c, 0.15), ci);
                float2 cl = BFCloud(uv);
                float3 cc = lerp(_BF_CloudShade.rgb, _BF_CloudLit.rgb, cl.y);
                cc += _BF_SunColG.rgb * ((1.0 - cl.x) * pow(sm, 10.0) * 0.55 * sv);
                cc = lerp(_BF_Hor.rgb, cc, saturate(0.25 + fade * 0.9));
                c = lerp(c, cc, cl.x * fade * lerp(0.96, 1.0, gray));

                c = lerp(c, _BF_Hor.rgb * 0.92 * (1.0 - _BF_SpaceG), smoothstep(0.0, -0.06, y) * (1.0 - _BF_SpaceG));
                // tramage : pas de bandes dans les dégradés
                float dn = frac(52.9829189 * frac(dot(i.positionCS.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                return float4(max(c + dn / 400.0, 0.0), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
