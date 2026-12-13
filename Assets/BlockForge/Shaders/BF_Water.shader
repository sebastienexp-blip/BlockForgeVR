// BlockForge — eau réaliste : houle animée (somme de vagues), normales de vaguelettes, reflet du ciel
// (Fresnel), reflet du soleil, couleur selon l'angle (turquoise en surface, bleu profond au loin), écume sur les rives.
// Compatible VR (stéréo instanciée / multiview) ; aucune texture de profondeur nécessaire (léger pour le Quest).
Shader "BlockForge/Water"
{
    Properties
    {
        _ShallowColor ("Eau claire", Color) = (0.10, 0.48, 0.55, 0.42)
        _DeepColor ("Eau profonde", Color) = (0.02, 0.19, 0.34, 0.88)
        _WaveAmp ("Hauteur des vagues", Float) = 0.045
        _WaveSpeed ("Vitesse", Float) = 1
        _Gloss ("Brillance du soleil", Float) = 220
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }

        Pass
        {
            Name "Water"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                float _WaveAmp;
                float _WaveSpeed;
                float _Gloss;
            CBUFFER_END

            half4 _BF_SkyZenith;
            half4 _BF_SkyHorizon;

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
                half   fog        : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Houle : 4 vagues directionnelles ; renvoie la hauteur et la pente (dérivées x, z)
            float3 Waves(float2 p, float t)
            {
                float3 r = 0;
                const float2 d0 = float2(0.8, 0.6), d1 = float2(-0.5, 0.85), d2 = float2(0.25, -0.97), d3 = float2(-0.9, -0.3);
                const float4 k = float4(0.9, 1.4, 2.3, 3.7);      // fréquences
                const float4 a = float4(1.0, 0.6, 0.32, 0.18);     // amplitudes relatives
                const float4 s = float4(1.1, 1.5, 1.9, 2.6);       // vitesses
                float ph;
                ph = dot(d0, p) * k.x + t * s.x; r.x += a.x * sin(ph); r.yz += a.x * k.x * cos(ph) * d0;
                ph = dot(d1, p) * k.y + t * s.y; r.x += a.y * sin(ph); r.yz += a.y * k.y * cos(ph) * d1;
                ph = dot(d2, p) * k.z + t * s.z; r.x += a.z * sin(ph); r.yz += a.z * k.z * cos(ph) * d2;
                ph = dot(d3, p) * k.w + t * s.w; r.x += a.w * sin(ph); r.yz += a.w * k.w * cos(ph) * d3;
                return r;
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
                    float3 w = Waves(ws.xz, t);
                    ws.y += w.x * _WaveAmp * (1.0 - v.color.r * 0.6);   // calme près des rives
                }
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag (Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y * _WaveSpeed;
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                half3 n = normalize(i.normalWS);
                bool top = n.y > 0.5;
                if (top)
                {
                    // pente de la houle + vaguelettes fines (2 échelles qui défilent)
                    float3 w = Waves(i.positionWS.xz, t) * _WaveAmp;
                    float3 r1 = Waves(i.positionWS.xz * 3.1 + float2(t * 0.35, t * 0.2), t * 1.7) * 0.022;
                    float3 r2 = Waves(i.positionWS.zx * 7.3 - float2(t * 0.5, -t * 0.4), t * 2.3) * 0.009;
                    float2 slope = w.yz + r1.yz + r2.yz;
                    n = normalize(half3(-slope.x, 1.0, -slope.y));
                }
                if (!front) n = -n;                 // vue depuis sous l'eau

                float ndv = saturate(dot(n, V));
                half fresnel = 0.03 + 0.97 * pow(1.0 - ndv, 5.0);

                float4 sc = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(sc);
                half shadow = lerp(0.55, 1.0, sun.shadowAttenuation);

                // couleur de l'eau : turquoise vue de dessus, bleu profond en vue rasante
                half depthLook = saturate(1.0 - ndv * 1.25);
                half4 water = lerp(_ShallowColor, _DeepColor, depthLook);
                half3 ambient = SampleSH(half3(0, 1, 0));
                half3 lit = water.rgb * (ambient * 0.9 + sun.color * saturate(dot(n, sun.direction)) * 0.55 * shadow);

                // reflet du ciel (sonde ambiante dans la direction réfléchie, ciel un peu plus clair)
                half3 R = reflect(-V, n);
                R.y = abs(R.y);
                half3 skyGrad = lerp(_BF_SkyHorizon.rgb, _BF_SkyZenith.rgb, sqrt(saturate(R.y)));
                half3 sky = (dot(skyGrad, 1) > 0.01) ? skyGrad : SampleSH(R) * 1.25;
                sky *= half3(0.78, 0.88, 0.97);
                half3 col = lerp(lit, sky, fresnel * (front ? 0.55 : 0.2));

                // reflet du soleil
                half3 H = normalize(sun.direction + V);
                half spec = pow(saturate(dot(n, H)), _Gloss) * 3.0 * sun.shadowAttenuation;
                col += sun.color * spec;

                // écume des rives : bande irrégulière qui respire
                half foamNoise = sin(i.positionWS.x * 5.1 + t * 1.3) * sin(i.positionWS.z * 4.3 - t * 1.1) * 0.5 + 0.5;
                half foam = saturate(i.color.r * (0.45 + 0.55 * foamNoise) - 0.15) * (top ? 1.0 : 0.6);
                col = lerp(col, half3(0.9, 0.95, 0.97) * (ambient + sun.color * 0.6), foam * 0.75);

                half alpha = saturate(lerp(water.a, 0.97, fresnel) + spec + foam * 0.5);
                if (!front) alpha = min(alpha, 0.6);
                col = MixFog(col, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
