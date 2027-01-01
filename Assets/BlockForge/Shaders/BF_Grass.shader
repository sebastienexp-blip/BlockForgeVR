// BlockForge — herbe en vraies lames 3D : vent par rafales, lames écartées par les pieds, lumière à travers les brins,
// ombres portées et ombres de nuages. Les brins rapetissent au loin au lieu de disparaître d'un coup.
Shader "BlockForge/Grass"
{
    Properties { _Fade ("début, fin du fondu", Vector) = (9, 14, 0, 0) }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+5" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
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
                float4 _Fade;
            CBUFFER_END
            float4 _BF_Flora;
            float4 _BF_Push[6];       // xyz position, w rayon : pieds du joueur, créatures proches
            float _BF_Wind;           // 0 calme … 1 tempête
            struct A { float3 positionOS : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };  // color.rgb fleur (a = 1) ; uv : hauteur 0-1, graine, racine xz
            struct V { float4 positionCS : SV_POSITION; float3 col : TEXCOORD0; float3 ws : TEXCOORD1; float fog : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = v.uv.x, seed = v.uv.y; float3 root = float3(v.uv.z, ws.y, v.uv.w);
                // rafales : une onde de bruit qui traverse les prés
                float gust = BFC_S(root.xz * 0.021 - _Time.y * float2(0.035, 0.022)).r;
                float amp = (0.05 + 0.20 * gust * gust * 2.2) * (0.6 + 1.6 * _BF_Wind);
                float ph = _Time.y * (1.6 + seed * 1.3) + seed * 6.28 + dot(root.xz, float2(0.9, 0.6));
                float2 bend = float2(0.8, 0.55) * amp * (0.6 + 0.5 * sin(ph)) + float2(0.35, -0.5) * amp * 0.3 * sin(ph * 2.3);
                for (int k = 0; k < 6; k++)
                {
                    float3 q = root - _BF_Push[k].xyz; float r = _BF_Push[k].w; float d = length(q.xz);
                    float w = saturate(1.0 - d / max(r, 0.001)) * saturate(1.4 - abs(q.y) * 0.9);
                    bend += q.xz / max(d, 0.05) * w * 0.34; ws.y -= t * w * 0.10;
                }
                float tt = t * t;
                ws.xz += bend * tt * 0.75; ws.y -= dot(bend, bend) * tt * 0.35;
                float dist = length(_WorldSpaceCameraPos.xz - root.xz);
                float sc = saturate((_Fade.y - dist) / (_Fade.y - _Fade.x));
                ws.xz = lerp(root.xz, ws.xz, 0.35 + 0.65 * sc);
                ws.y = lerp(ws.y - t * 0.42, ws.y, sc);
                o.ws = ws; o.positionCS = TransformWorldToHClip(ws); o.fog = ComputeFogFactor(o.positionCS.z);
                float3 g = BFGrass(root.xz) * lerp(0.55, 1.55, t) * (0.82 + 0.36 * seed);
                g = lerp(g, _BF_Flora.rgb * lerp(0.35, 1.35, t) * (0.8 + 0.4 * seed), _BF_Flora.a);
                float3 alb = lerp(g, v.color.rgb, v.color.a);
                float3 L = _MainLightPosition.xyz, Vd = normalize(_WorldSpaceCameraPos - ws);
                float trans = pow(saturate(dot(-Vd, L)), 4.0) * t * 0.9;                   // lumière à travers les brins
                float sh = BFCloudShadow(ws);
                float4 sc4 = TransformWorldToShadowCoord(ws); float att = MainLightRealtimeShadow(sc4);
                float3 sun = _MainLightColor.rgb * (sh * att);
                o.col = alb * (BFAMB(half3(0, 1, 0)) * (0.55 + 0.45 * t) + sun * (saturate(L.y * 0.85 + 0.15) * (0.62 + 0.38 * t) + trans));
                o.col += alb * v.color.rgb * ((1.0 - v.color.a) * (0.5 + 0.6 * t) * 1.5 / (1.0 + 2.6 * dot(_MainLightColor.rgb, float3(0.3, 0.5, 0.2)) * saturate(L.y * 2.0)));   // lampes proches, la nuit
                return o;
            }
            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return float4(MixFog(i.col, i.fog), 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
