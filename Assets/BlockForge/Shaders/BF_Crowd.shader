// BlockForge — foule de l'arène : tout un secteur de gradins en un seul dessin. Les spectateurs se balancent, lèvent les bras,
// se dressent et font la ola directement dans la carte graphique (aucun calcul par personnage côté processeur).
Shader "BlockForge/Crowd"
{
    Properties { _Solo ("excitation propre", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define BFC_S(uv) SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, uv, 0)
            #include "BF_Clouds.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Solo;
            CBUFFER_END
            float4 _BF_Crowd;    // x excitation, y angle de la ola, z force de la ola, w huées
            float4 _BF_CrowdC;   // xy centre de l'arène (x, z)
            // uv : graine, part qui se soulève (0 pieds … 1 buste), cos et sin de l'orientation · uv2 : épaule (xyz), bras (-1, 0, 1)
            struct A { float3 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float4 uv : TEXCOORD0; float4 uv2 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; half3 col : TEXCOORD0; float fog : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float seed = v.uv.x, lift = v.uv.y, t = _Time.y;
                float3 fwd = float3(v.uv.w, 0, v.uv.z), right = float3(v.uv.z, 0, -v.uv.w);
                float3 p = v.positionOS.xyz, n = v.normalOS;
                float3 w0 = TransformObjectToWorld(p);
                float ang = atan2(w0.z - _BF_CrowdC.y, w0.x - _BF_CrowdC.x);
                float d = abs(frac((ang - _BF_Crowd.y) * 0.1591549 + 0.5) - 0.5) * 6.2831853;
                float ola = _BF_Crowd.z * smoothstep(0.62, 0.05, d);
                float e = saturate(max(max(smoothstep(seed * 0.62, seed * 0.62 + 0.35, _BF_Crowd.x), ola), _Solo));
                float boo = _BF_Crowd.w * step(seed, 0.8);
                if (abs(v.uv2.w) > 0.5)
                {
                    float3 q = p - v.uv2.xyz; float df = dot(q, fwd), ds = dot(q, right), dy = q.y;
                    float up = 2.75 + 0.28 * sin(t * (7.5 + seed * 4.0) + seed * 40.0 + v.uv2.w * (ola > 0.3 ? 0.0 : 1.3));
                    float clap = 1.35 + 0.16 * sin(t * (11.0 + seed * 5.0) + seed * 30.0);
                    float a = 0.62 + 0.05 * sin(t * 0.8 + seed * 20.0);
                    a = lerp(a, clap, saturate(e * 3.0)); a = lerp(a, up, saturate(e * 2.0 - 0.7));
                    a = lerp(a, 2.0 + 0.7 * sin(t * (9.0 + seed * 4.0) + seed * 50.0), boo * step(0.0, v.uv2.w));
                    float sa, ca; sincos(a, sa, ca);
                    float2 r = float2(df * ca - dy * sa, df * sa + dy * ca);
                    ds -= v.uv2.w * r.x * 0.30 * (1.0 - saturate(e * 2.0 - 0.7)) ;                 // mains qui se rejoignent pour applaudir
                    p = v.uv2.xyz + fwd * r.x + right * ds + float3(0, r.y, 0);
                    float nf = dot(n, fwd), ny = n.y; n = right * dot(n, right) + fwd * (nf * ca - ny * sa) + float3(0, nf * sa + ny * ca, 0);
                }
                else if (v.uv2.w > 0.1) p.y = v.uv2.y + (p.y - v.uv2.y) * (1.0 + 3.0 * saturate(e * 1.5 + boo) * (0.7 + 0.3 * sin(t * (8.0 + seed * 5.0) + seed * 60.0)));
                float st = saturate(e * 1.6 - 0.45);
                p.y += lift * st * (0.34 + 0.13 * abs(sin(t * (5.2 + seed * 2.5) + seed * 25.0)));
                p += right * (lift * sin(t * (0.7 + seed * 0.7) + seed * 31.0) * 0.022) + fwd * (lift * (st * 0.10 + boo * 0.09));
                float3 ws = TransformObjectToWorld(p); float3 N = TransformObjectToWorldNormal(n);
                o.positionCS = TransformWorldToHClip(ws); o.fog = ComputeFogFactor(o.positionCS.z);
                float3 L = _MainLightPosition.xyz; float att = MainLightRealtimeShadow(TransformWorldToShadowCoord(ws)) * BFCloudShadow(ws);
                float3 sun = _MainLightColor.rgb * (att * saturate(dot(N, L) * 0.85 + 0.15));
                float day = dot(_MainLightColor.rgb, float3(0.3, 0.5, 0.2)) * saturate(L.y * 2.0);
                o.col = v.color.rgb * (BFAMB(N) * (0.72 + 0.28 * lift) + sun + float3(1.0, 0.72, 0.42) * (v.color.a * 1.7 * (0.65 + 0.35 * saturate(N.y + 0.4)) / (1.0 + 2.6 * day)));
                return o;
            }
            half4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(MixFog(i.col, i.fog), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
