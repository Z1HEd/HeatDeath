// The grain nanites are drawn with on ships (StatusNanites) and in the cloud around one (NaniteCloud): metallic clumps
// drifting, a speckle per pixel that twitches to a new value, each nanite shimmering on its own rhythm, and a few that
// glint. They can be lit up. Both shaders list its properties.
#ifndef NANITES_INCLUDED
#define NANITES_INCLUDED

#include "Noise2D.cginc"

fixed4 _DarkColor;
fixed4 _LightColor;
fixed4 _GlintColor;
float _Contrast;
float _GrainScale;
float _GrainDrift;
float _ShimmerSpeed;
float _ShimmerAmount;
float _TwitchRate;
float _GlintShare;
float _GlintSpeed;
float _LightUp;
float _Seed;

// The noise gets coarse far from 0 (hash21 runs out of digits), so its clock starts over every few minutes.
float naniteClock()
{
    return fmod(_Time.y, 200);
}

// What a nanite's random numbers are made from: its pixel, moved to another place for each seed.
float2 naniteId(float2 pixel)
{
    return pixel + floor(_Seed * 3);
}

// How lit a nanite is under a light of 0 to 1: some more than others.
float naniteLit(float2 id, float light)
{
    return saturate(_LightUp * light * (0.75 + 0.5 * hash21(id + 9.1)));
}

// p: where it is, in world units. id: from naniteId. lit: from naniteLit, 0 without a light.
float3 naniteColor(float2 p, float2 id, float lit)
{
    float t = naniteClock();
    float own = hash21(id);
    float clumps = fbm2(p * _GrainScale + _Seed + float2(t, -t) * _GrainDrift);
    float speckle = hash21(id + floor(t * _TwitchRate + own * 7.3) * 1.37);
    float grain = saturate(clumps * 0.7 + speckle * 0.4);

    // Each nanite catches the light on its own rhythm.
    float shimmer = 0.5 + 0.5 * sin(t * _ShimmerSpeed * (0.5 + own) + own * 40);
    grain = saturate(grain * lerp(1, shimmer * 1.6, _ShimmerAmount));
    grain = saturate(0.42 + (grain - 0.42) * _Contrast);
    float3 rgb = lerp(_DarkColor.rgb, _LightColor.rgb, grain);

    // A few glint, each on its own flicker.
    float glint = step(1 - _GlintShare * _Contrast, speckle)
                * step(0.5, frac(t * _GlintSpeed * (0.5 + hash21(id + 3.7)) + speckle * 10));
    rgb = lerp(rgb, _GlintColor.rgb, glint * _Contrast);

    return lerp(rgb, _GlintColor.rgb, lit * (0.45 + 0.4 * own));
}

#endif
