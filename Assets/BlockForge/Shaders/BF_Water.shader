// BlockForge — eau « haut de gamme » pour Quest 3 (sans texture de profondeur ni réflexion plane coûteuses) :
//  • absorption physique selon la vraie profondeur (stockée par sommet) et l'angle de vue : transparente au bord,
//    bleu-vert profond au large (le rouge est absorbé en premier, comme dans la réalité) ;
//  • houle de Gerstner (4 vagues) + couches de vaguelettes en mouvement ;
//  • reflet du ciel (dégradé horizon → zénith) avec Fresnel de Schlick, disque et scintillement du soleil ;
//  • diffusion de lumière dans la crête des vagues ;
//  • écume procédurale animée : fine et déchiquetée le long des rives, moutons sur les crêtes ;
//  • impacts de pluie ; vue depuis dessous (réflexion totale, fenêtre de Snell).
Shader "BlockForge/Water"
{
    Properties
    {
        _ScatterColor ("Couleur diffusée", Color) = (0.03, 0.30, 0.36, 1)
        _DeepColor ("Couleur du fond lointain", Color) = (0.015, 0.13, 0.22, 1)
        _Absorb ("Absorption RVB (par m)", Vector) = (0.55, 0.16, 0.11, 0)
        _WaveAmp ("Hauteur des vagues", Float) = 0.055
        _WaveSpeed ("Vitesse", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back      // le maillage contient les deux sens : la bonne face est choisie selon le côté

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            #include "BF_Clouds.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ScatterColor;
                half4 _DeepColor;
                float4 _Absorb;
                float _WaveAmp;
                float _WaveSpeed;
            CBUFFER_END

            half4 _BF_SkyZenith;
            half4 _BF_SkyHorizon;
            float _BF_Rain;
            float _BF_LandSink;       // vue de l'espace : la mer lointaine (alpha 0) laisse la place à celle de la planète

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3  normalWS   : TEXCOORD1;
                half4  color      : TEXCOORD2;
                float  crest      : TEXCOORD3;
                half   fog        : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), u.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.13 + 7.1) * 0.3 + Noise(p * 4.37 - 3.3) * 0.15; }

            void Gerstner(float2 p, float2 dir, float k, float a, float speed, float t, inout float3 disp, inout float3 tx, inout float3 tz)
            {
                float f = k * (dot(dir, p) - speed * t);
                float s = sin(f), c = cos(f);
                const float q = 0.55;
                disp += float3(q * a * dir.x * c, a * s, q * a * dir.y * c);
                tx += float3(-q * dir.x * dir.x * k * a * s, dir.x * k * a * c, -q * dir.x * dir.y * k * a * s);
                tz += float3(-q * dir.x * dir.y * k * a * s, dir.y * k * a * c, -q * dir.y * dir.y * k * a * s);
            }

            float3 Waves(float2 p, float t, float amp, out float3 n)
            {
                float3 d = 0, tx = float3(1, 0, 0), tz = float3(0, 0, 1);
                Gerstner(p, float2(0.8, 0.6),       1.05, 1.00 * amp, 1.3, t, d, tx, tz);
                Gerstner(p, float2(-0.503, 0.864),  1.70, 0.55 * amp, 1.6, t, d, tx, tz);
                Gerstner(p, float2(0.301, -0.954),  2.90, 0.28 * amp, 2.1, t, d, tx, tz);
                Gerstner(p, float2(-0.949, -0.316), 4.30, 0.15 * amp, 2.6, t, d, tx, tz);
                n = normalize(cross(tz, tx));
                return d;
            }

            // Vaguelettes : deux couches de bruit en texture qui glissent l'une sur l'autre (rapide, et les mips évitent le scintillement au loin)
            float2 Ripple(float2 p, float t, float sc)
            {
                float2 a = p * sc + float2(t * 0.011, t * 0.007), b = p * sc * 1.73 - float2(t * 0.009, -t * 0.013);
                const float e = 0.006;
                float h0 = BFC_S(a).g, hx = BFC_S(a + float2(e, 0)).g, hz = BFC_S(a + float2(0, e)).g;
                float g0 = BFC_S(b).g, gx = BFC_S(b + float2(e, 0)).g, gz = BFC_S(b + float2(0, e)).g;
                return float2(hx - h0, hz - h0) + float2(gx - g0, gz - g0) * 0.8;
            }

            float2 RainRipples(float2 p, float t)
            {
                float2 g = floor(p * 3.0), f = frac(p * 3.0) - 0.5;
                float h = Hash21(g);
                float ph = frac(t * 1.3 + h);
                float2 o = float2(frac(h * 13.7), frac(h * 7.3)) - 0.5;
                float2 d = f - o * 0.6;
                float r = length(d);
                float ring = sin((r - ph * 0.5) * 60.0) * saturate(1.0 - ph) * saturate(1.0 - abs(r - ph * 0.5) * 12.0);
                return d / max(r, 1e-3) * ring;
            }

            Varyings vert (Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float t = _Time.y * _WaveSpeed;
                if (v.color.g > 0.5)
                {
                    float3 n;
                    float calm = saturate(v.color.b * 10.0 / 1.5);
                    float3 d = Waves(ws.xz, t, _WaveAmp * calm, n);
                    ws += d;
                    o.crest = d.y / max(_WaveAmp, 1e-4);
                }
                ws -= normalize(ws - _BF_Planet.xyz) * (_BF_LandSink * 64.0 * (1.0 - v.color.a));
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y * _WaveSpeed;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 n = normalize(i.normalWS);
                bool front = dot(n, V) >= 0.0;      // au-dessus de la surface (sinon : vue depuis l'eau)
                if (!front) n = -n;
                bool top = n.y > 0.5;
                float depth = i.color.b * 10.0;
                float calm = saturate(depth / 1.5);
                if (top)
                {
                    float3 wn;
                    Waves(i.positionWS.xz, t, _WaveAmp * calm, wn);
                    float dist = length(_WorldSpaceCameraPos - i.positionWS);
                    float nearK = saturate(1.35 - dist / 55.0);
                    float2 rip = Ripple(i.positionWS.xz, t, 0.0135) * 0.95;                       // clapot large, visible jusqu'à l'horizon
                    rip += Ripple(i.positionWS.zx, t * 1.7, 0.094) * (0.62 * nearK);
                    wn = normalize(lerp(float3(0, 1, 0), wn, saturate(1.25 - dist / 110.0)));
                    if (_BF_Rain > 0.01) rip += (RainRipples(i.positionWS.xz, t) + RainRipples(i.positionWS.zx * 1.37 + 5.1, t * 1.21)) * 0.22 * _BF_Rain;
                    rip *= lerp(0.35, 1.0, saturate(1.6 - dist / 420.0));
                    n = normalize(float3(wn.x - rip.x, wn.y, wn.z - rip.y));
                }

                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(sc);
                half sunShadow = lerp(0.35, 1.0, sun.shadowAttenuation);
                half3 ambient = BFAMB(half3(0, 1, 0));
                half3 skyZ = _BF_SkyZenith.rgb, skyH = _BF_SkyHorizon.rgb;
                if (dot(skyZ, half3(1, 1, 1)) < 0.01) { skyZ = ambient * 1.2; skyH = BFAMB(half3(1, 0.1, 0)) * 1.2; }

                if (!front)
                {
                    float3 nb = n;
                    half cosI = saturate(dot(nb, V));
                    half snell = smoothstep(0.62, 0.72, cosI);
                    half3 under = _ScatterColor.rgb * (ambient + sun.color * 0.4) * 1.4;
                    half3 colU = lerp(under, skyH * 1.1 + sun.color * pow(saturate(dot(-V, sun.direction)), 64.0) * 2.0, snell);
                    colU = MixFog(colU, i.fog);
                    return half4(colU, 1.0);
                }

                half ndv = saturate(dot(n, V));
                half fresnel = 0.02 + 0.98 * pow(1.0 - ndv, 5.0);

                // absorption : trajet optique dans l'eau
                // dessus : colonne d'eau vue sous un angle ; côtés (chutes, bords) : environ un bloc d'épaisseur
                float path = top ? depth / max(abs(V.y), 0.12) : 1.0 / max(ndv, 0.35);
                float3 T = exp(-_Absorb.xyz * path);
                half Tavg = dot(T, float3(0.3333, 0.3333, 0.3333));
                half3 light = ambient * 0.85 + sun.color * saturate(sun.direction.y) * 0.6 * sunShadow;
                half3 scatter = lerp(_ScatterColor.rgb, _DeepColor.rgb, saturate(depth / 8.0)) * light;
                half sss = pow(saturate(dot(V, -sun.direction) * 0.5 + 0.5), 4.0) * saturate(i.crest * 0.6 + 0.4) * calm;
                scatter += half3(0.05, 0.32, 0.27) * sun.color * sss * 0.6 * sunShadow;
                half3 body = scatter * (1.0 - T);

                // reflets
                float3 R = reflect(-V, n); R.y = abs(R.y);
                half3 sky = lerp(skyH, skyZ, pow(saturate(R.y), 0.3)) * half3(0.85, 0.95, 1.05);
                // nuages reflétés
                float2 cuv = (i.positionWS.xz + R.xz * (max(_BF_CloudH.x - i.positionWS.y, 6.0) / (R.y + 0.14))) * _BF_Cloud.y + _BF_Cloud.zw;
                float cth = 1.0 - _BF_Cloud.x, cn = SAMPLE_TEXTURE2D_LOD(_BF_CloudTex, sampler_BF_CloudTex, cuv, 2.0).r;
                half cloudR = smoothstep(cth - 0.03, cth + _BF_CloudH.z + 0.08, cn) * smoothstep(0.03, 0.25, R.y) * (1.0 - _BF_SpaceG);
                sky = lerp(sky, lerp(_BF_CloudShade.rgb, _BF_CloudLit.rgb, 0.6), cloudR * 0.75);
                half sunAlign = saturate(dot(R, sun.direction));
                half cloudSh = BFCloudShadow(i.positionWS);
                sunShadow *= cloudSh;
                half3 sunRefl = sun.color * (pow(sunAlign, 900.0) * 18.0 + pow(sunAlign, 90.0) * 0.6) * (sun.shadowAttenuation * cloudSh * cloudSh);
                half glint = step(0.985, Noise(i.positionWS.xz * 18.0 + t * 2.0)) * pow(sunAlign, 20.0) * 3.0 * calm;
                sunRefl += sun.color * glint * sun.shadowAttenuation;

                // écume
                half shore = smoothstep(0.55, 1.0, i.color.r) * saturate(1.2 - depth * 0.9);
                float2 fp = i.positionWS.xz;
                half foamTex = BFC_S(fp * 0.19 + float2(t * 0.015, -t * 0.011)).g * 0.62 + BFC_S(fp * 0.47 - float2(t * 0.022, t * 0.017)).g * 0.38;
                foamTex = saturate((foamTex - 0.5) * 1.9 + 0.5);
                half band = shore * (0.75 + 0.25 * sin(t * 1.6 + fp.x * 1.3 + fp.y * 0.9));
                half foam = smoothstep(1.0 - band, 1.0 - band + 0.12, foamTex) * band;
                half crestFoam = smoothstep(0.93, 1.0, i.crest) * smoothstep(0.62, 0.85, foamTex) * calm * 0.35;
                foam = saturate(max(foam, crestFoam));
                half3 foamCol = half3(0.92, 0.96, 0.97) * (ambient * 0.9 + sun.color * saturate(sun.direction.y) * 0.75 * sunShadow);

                half3 col = body * (1.0 - fresnel) + sky * fresnel + sunRefl;
                half alpha = saturate(1.0 - Tavg * (1.0 - fresnel));
                col = lerp(col, foamCol, foam);
                alpha = max(alpha, foam);
                // brouillard (prémultiplié)
                col = MixFogColor(col, unity_FogColor.rgb * alpha, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
