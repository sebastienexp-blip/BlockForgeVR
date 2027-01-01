// Nuages partagés entre le ciel (vu d'en bas) et la mer de nuages (vue d'en haut) : même bruit, mêmes coordonnées monde.
#ifndef BF_CLOUDS_INCLUDED
#define BF_CLOUDS_INCLUDED

TEXTURE2D(_BF_CloudTex); SAMPLER(sampler_BF_CloudTex);
float4 _BF_Cloud;       // x couverture, y échelle (1/m), z,w défilement du vent
float4 _BF_CloudH;      // x altitude de la couche, y rayon où la couche s'efface, z netteté, w quantité de cirrus
float4 _BF_CloudLit, _BF_CloudShade;
float4 _BF_SunDirG;     // direction vers le soleil (w = visibilité)
float4 _BF_LightDirG;   // direction vers l'astre qui éclaire (soleil ou lune)
float4 _BF_SunColG;
float4 _BF_Planet;      // centre de la planète (xyz), rayon (w)
float _BF_SpaceG;       // 0 au sol, 1 dans l'espace
// Lumière d'ambiance du monde, même si le joueur est dans une grotte : Unity baisse et teinte l'ambiance pour les objets proches
// (rgb : lumière des lampes autour de lui, w : rattrapage), le décor annule ces deux effets.
float4 _BF_Probe;
#define BFAMB(n) (max(half3(0, 0, 0), SampleSH(n) - (half3)_BF_Probe.rgb) * (half)_BF_Probe.w)

// Échantillonnage : par dérivées au pixel, explicite au sommet (les étoiles)
#ifndef BFC_S
#define BFC_S(uv) SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, uv)
#endif

/// Ombre des nuages au sol : 1 en plein soleil, plus sombre sous un nuage. Elle défile avec le vent.
float BFCloudShadow(float3 ws)
{
    float3 L = _BF_LightDirG.xyz;
    float k = saturate((_BF_CloudH.x - ws.y) * 0.02) * _BF_LightDirG.w * (1.0 - _BF_SpaceG);
    float2 uv = (ws.xz + L.xz / max(L.y, 0.25) * max(_BF_CloudH.x - ws.y, 0.0)) * _BF_Cloud.y + _BF_Cloud.zw;
    float n = BFC_S(uv).r + (BFC_S(uv * 3.3 + float2(0.17, -0.09)).g - 0.5) * 0.30;
    float th = 1.0 - _BF_Cloud.x;
    return 1.0 - 0.55 * k * smoothstep(th - 0.02, th + _BF_CloudH.z + 0.10, n);
}

/// Herbe et prairies : couleurs naturelles, avec de grandes taches plus sèches ou plus vertes (pas de répétition visible).
float3 BFGrass(float2 xz)
{
    float a = BFC_S(xz * 0.0137).r, b = BFC_S(xz * 0.061 + 0.37).g;
    float k = saturate((a * 0.65 + b * 0.5 - 0.36) * 2.6);
    return lerp(float3(0.135, 0.186, 0.050), float3(0.064, 0.148, 0.032), k);
}

// density, éclairage
float2 BFCloud(float2 uv)
{
    float n  = BFC_S(uv).r;
    float2 u2 = uv * 3.3 + float2(0.17, -0.09);
    float de = BFC_S(u2).g;
    float d3 = BFC_S(uv * 9.1).g;
    float v = n + (de - 0.5) * 0.30 + (d3 - 0.5) * 0.10;
    float th = 1.0 - _BF_Cloud.x;
    float den = smoothstep(th, th + _BF_CloudH.z, v);
    float2 s = _BF_LightDirG.xz;
    float n2 = BFC_S(uv + s * 0.022).r
             + (BFC_S(u2 + s * 0.03).g - 0.5) * 0.30;
    float core = saturate((v - th) * 2.6);
    float li = saturate(0.62 + (v - n2) * 2.6 - core * 0.55);
    return float2(den, li);
}
#endif
