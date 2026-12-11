// Steel chain links along a line, shared by the chain shaders (ChainWrap, ChainField, ChainLine). The including shader
// declares the matching properties. Links sit every pitch along the line and alternate: even ones face-on (an oval of
// wire around a hole), odd ones edge-on (a bar through the holes of the links beside it, drawn over them). A wave along
// the line moves each link whole, so links stay rigid and shift against each other. Steel, not light: the result is
// premultiplied.
#ifndef CHAIN_LINKS_INCLUDED
#define CHAIN_LINKS_INCLUDED

fixed4 _SteelColor;
fixed4 _LightColor;
fixed4 _ShadowColor;
float _PixelsPerUnit;
float _LinkPitch;
float _LinkLength;
float _LinkWidth;
float _Wire;
float _BarWidth;
float _SeamDarkness;

// A pixel position snapped to the pixel grid (_PixelsPerUnit 0: smooth).
float2 ChainPixel(float2 p)
{
    return _PixelsPerUnit > 0 ? (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit : p;
}

// One link at local (along, across) from its centre, in world units. x: 1 on the metal, else 0. yz: the surface's
// tilt as a direction in (along, across), for lighting (zero where it faces the camera). w: 0 at its edges, 1 inside.
float4 ChainLink(float2 local, float faceOn)
{
    float halfWidth = faceOn > 0.5 ? _LinkWidth * 0.5 : _BarWidth * 0.5;
    float straight = max(_LinkLength * 0.5 - halfWidth, 0);
    float2 q = float2(sign(local.x) * max(abs(local.x) - straight, 0), local.y);
    float fromCentre = length(q);
    float2 outward = q / max(fromCentre, 1e-4);
    float d = fromCentre - halfWidth;                       // negative inside the outline

    if (faceOn > 0.5)
    {
        float wire = max(_Wire, 1e-3);
        // -1 at the wire's inner edge (facing the hole), 1 at its outer edge.
        float wireTilt = (d + wire * 0.5) / (wire * 0.5);
        return float4(step(-wire, d) * step(d, 0), outward * wireTilt, 1 - abs(wireTilt));
    }
    // A bar: flat along its middle, rounding off toward its edges.
    float barTilt = 1 + d / max(halfWidth, 1e-3);
    return float4(step(d, 0), outward * barTilt, 1 - barTilt);
}

// A wave along the line: wave.x high and wave.y long (world units; a negative length runs it the other way), shifted
// by wave.z radians, and growing from nothing over the first wave.w units of the line (0: full height throughout).
// Returns how far across the line it is at `along`, and its slope there.
float2 ChainWave(float along, float4 wave)
{
    if (wave.x == 0)
        return float2(0, 0);
    float k = 6.2831853 / (abs(wave.y) > 0.01 ? wave.y : 0.01);
    float s, c;
    sincos(k * along + wave.z, s, c);
    float grow = wave.w > 0 ? saturate(along / wave.w) : 1;
    float growSlope = wave.w > 0 && along > 0 && along < wave.w ? 1 / wave.w : 0;
    return wave.x * float2(grow * s, grow * k * c + growSlope * s);
}

// The chain at `along` world units down the line and `across` from its centre line (positive: the outward side),
// waving as the two waves together describe (ChainWave). tangent and outward are those two directions on screen, for
// lighting. Links first to last exist; count > 0 closes the chain into a loop of count links (count even), so link
// indices wrap. Returns premultiplied steel.
fixed4 ChainAt(float along, float across, float pitch, float first, float last, float count,
               float2 tangent, float2 outward, float4 wave, float4 wave2)
{
    float nearest = round(along / pitch);

    float4 best = 0;
    float bestFaceOn = 1;
    float2 bestDirection = float2(1, 0);
    // The edge-on link wins where two overlap: it passes over the face-on link's end. A tilted link reaches past its
    // half pitch, so the links on both sides are checked.
    for (int i = -1; i <= 1; i++)
    {
        float index = nearest + i;
        float wrapped = count > 0 ? index - count * floor(index / count) : index;
        if (count <= 0 && (index < first || index > last))
            continue;
        // Even links face on; floor keeps negative indices alternating too.
        float faceOn = wrapped - 2 * floor(wrapped / 2) < 0.5 ? 1 : 0;
        // The link rides the wave whole: moved across to it at its centre and turned along its slope there.
        float2 bend = ChainWave(index * pitch, wave) + ChainWave(index * pitch, wave2);
        float2 direction = normalize(float2(1, bend.y));
        float2 offset = float2(along - index * pitch, across - bend.x);
        float2 local = float2(dot(offset, direction), dot(offset, float2(-direction.y, direction.x)));
        float4 link = ChainLink(local, faceOn);
        if (link.x > 0 && (best.x <= 0 || faceOn < bestFaceOn))
        {
            best = link;
            bestFaceOn = faceOn;
            bestDirection = direction;
        }
    }
    if (best.x <= 0)
        return 0;

    // Fake bevel, lit from the top left: the link's tilt turned from its own directions back to the line's.
    float2 tilt = best.y * bestDirection + best.z * float2(-bestDirection.y, bestDirection.x);
    float2 normal = tilt.x * tangent + tilt.y * outward;
    float lit = dot(normal, normalize(float2(-0.45, 0.9)));
    float3 rgb = lerp(_ShadowColor.rgb, _SteelColor.rgb, saturate(0.7 + 0.45 * lit));
    rgb = lerp(rgb, _LightColor.rgb, saturate(lit * 2 - 1.1));
    rgb *= lerp(1 - _SeamDarkness, 1, saturate(best.w * 3));
    return fixed4(rgb, 1);
}

// The same with a single wave.
fixed4 ChainAt(float along, float across, float pitch, float first, float last, float count,
               float2 tangent, float2 outward, float4 wave)
{
    return ChainAt(along, across, pitch, first, last, count, tangent, outward, wave, float4(0, 0, 0, 0));
}

#endif
