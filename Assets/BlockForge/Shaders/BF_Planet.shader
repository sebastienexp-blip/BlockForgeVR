// BlockForge — planète vue de l'espace : texture (ou palette procédurale), océans brillants, nuages et leur ombre,
// terminateur doux, lumières des villes, liseré d'atmosphère, lave incandescente.
Shader "BlockForge/Planet"
{
    Properties
    {
        _BaseMap ("Surface", 2D) = "gray" {}
        _CloudMap ("Nuages", 2D) = "black" {}
        _ColA ("Couleur basse", Color) = (0,0,0,1)
        _ColB ("Couleur moyenne", Color) = (0.5,0.5,0.5,1)
        _ColC ("Couleur haute", Color) = (1,1,1,1)
        _SeaCol ("Océan", Color) = (0.02,0.1,0.25,1)
        _CloudCol ("Couleur des nuages", Color) = (1,1,1,1)
        _Atmo ("Atmosphère", Color) = (0.4,0.65,1,1)
        _K ("palette, mer, nuages, lave", Vector) = (0,0,0,0)
        _K2 ("villes, proche(terre), relief, visibilité de jour", Vector) = (0,0,0.5,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "BF_Clouds.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_CloudMap); SAMPLER(sampler_CloudMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _ColA, _ColB, _ColC, _SeaCol, _CloudCol, _Atmo, _K, _K2;
            CBUFFER_END
            float4 _BF_Zen, _BF_Hor;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            V vert (A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float4 frag (V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.n), L = _BF_SunDirG.xyz;
                float3 toCam = _WorldSpaceCameraPos - i.ws; float dist = length(toCam); float3 Vd = toCam / dist;
                float3 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float lum = dot(t, float3(0.3, 0.59, 0.11));
                float sea = 0.0;
                float3 alb = t;
                // palette procédurale : la luminance de la texture choisit la couleur
                if (_K.x > 0.5)
                {
                    float h = sqrt(saturate(lum));                       // perceptuel
                    alb = h < 0.5 ? lerp(_ColA.rgb, _ColB.rgb, h * 2.0) : lerp(_ColB.rgb, _ColC.rgb, h * 2.0 - 1.0);
                    sea = smoothstep(_K.y, _K.y - 0.05, h);
                    alb = lerp(alb, _SeaCol.rgb * (0.7 + h), sea);
                }
                else sea = saturate((t.b - t.r * 1.25 - 0.004) * 30.0) * _K.y;
                // détail de près
                float2 dt = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, i.uv * float2(38.0, 19.0)).rg;
                alb *= 1.0 + (dt.x + dt.y - 1.0) * 0.45 * (1.0 - sea);
                // relief : gradient de la luminance
                float3 dpx = ddx(i.ws), dpy = ddy(i.ws); float3 r1 = cross(dpy, N), r2 = cross(N, dpx); float det = dot(dpx, r1);
                float hgt = lum * _K2.z * 900.0 * (1.0 - sea);
                float3 g = (ddx(hgt) * r1 + ddy(hgt) * r2) / (abs(det) < 1e-5 ? 1e-5 : det);
                float gl = length(g); g *= min(1.0, 0.9 / max(gl, 1e-4));
                float3 Nb = normalize(N - g * 0.6);

                float ndlG = dot(N, L);
                float day = smoothstep(-0.10, 0.22, ndlG);
                float ndl = saturate(dot(Nb, L)) * day;
                // nuages
                float cm = 0.0, cs = 0.0;
                if (_K.z > 0.001)
                {
                    float2 cuv = i.uv + float2(_Time.y * 0.00035, 0.0);
                    cm = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cuv).r;
                    cs = SAMPLE_TEXTURE2D(_CloudMap, sampler_CloudMap, cuv + float2(0.0022, 0.0016)).r;
                    float near = _K2.y * (1.0 - smoothstep(_BF_CloudH.y * 0.66, _BF_CloudH.y, length(i.ws.xz - _BF_Planet.xz))) * step(0.0, N.y);
                    cm *= _K.z * (1.0 - near); cs *= _K.z * (1.0 - near);
                }
                float3 sun = _BF_SunColG.rgb;
                float3 c = alb * sun * (ndl * 1.25 * (1.0 - cs * 0.55)) + alb * 0.012;
                float3 H = normalize(L + Vd);
                c += sun * (pow(saturate(dot(N, H)), 70.0) * 0.85 * sea * day * (1.0 - cm));
                c = lerp(c, _CloudCol.rgb * sun * (saturate(ndlG * 0.9 + 0.1) * day * 1.15) + 0.004, saturate(cm * 1.15));
                // lave et villes
                c += t * (_K.w * smoothstep(0.10, 0.45, t.r - t.b) * 2.2);
                float city = saturate((dt.y - 0.66) * 7.0) * saturate((SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, i.uv * float2(7.0, 3.5)).r - 0.5) * 6.0);
                c += float3(1.0, 0.62, 0.25) * (city * (1.0 - sea) * (1.0 - smoothstep(-0.16, 0.05, ndlG)) * (1.0 - cm) * 1.3 * _K2.x);
                // atmosphère
                float ndv = saturate(dot(N, Vd));
                float rim = pow(1.0 - ndv, 3.0);
                float3 at = _Atmo.rgb * smoothstep(-0.28, 0.35, ndlG);
                at = lerp(at, at * float3(1.5, 0.7, 0.45), smoothstep(0.25, -0.1, ndlG) * 0.8);
                c = lerp(c, at, saturate(rim * 0.9 + 0.10) * _Atmo.a * saturate(0.25 + rim));
                // vue depuis l'atmosphère : la planète du joueur se fond dans la brume, les autres dans le bleu du ciel
                float3 hz = lerp(_BF_Hor.rgb, _BF_Zen.rgb, saturate(-Vd.y) * 0.7);
                float air = 1.0 - _BF_SpaceG;
                float vis = _K2.y > 0.5 ? 1.0 - air * saturate(dist / 3500.0) : _BF_SpaceG + air * _K2.w * (0.35 + 0.65 * day);
                c = lerp(hz, c, saturate(vis));
                return float4(c, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
