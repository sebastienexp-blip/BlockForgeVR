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

// density, éclairage
float2 BFCloud(float2 uv)
{
    float n  = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, uv).r;
    float2 u2 = uv * 3.3 + float2(0.17, -0.09);
    float de = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, u2).g;
    float d3 = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, uv * 9.1).g;
    float v = n + (de - 0.5) * 0.30 + (d3 - 0.5) * 0.10;
    float th = 1.0 - _BF_Cloud.x;
    float den = smoothstep(th, th + _BF_CloudH.z, v);
    float2 s = _BF_LightDirG.xz;
    float n2 = SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, uv + s * 0.022).r
             + (SAMPLE_TEXTURE2D(_BF_CloudTex, sampler_BF_CloudTex, u2 + s * 0.03).g - 0.5) * 0.30;
    float core = saturate((v - th) * 2.6);
    float li = saturate(0.62 + (v - n2) * 2.6 - core * 0.55);
    return float2(den, li);
}
#endif
