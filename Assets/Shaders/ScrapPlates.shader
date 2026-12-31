// Scrap Plating's plates around the ship: 10 flat slabs of scrap in a circle, every other one for each of the 2 plates
// it can hold, so both together close the circle. A plate's slabs fly in as it's built, the front ones first, and a
// glint runs around them once they're in place. As it breaks they crack into shards in one blow, which jump apart only a
// little and fade (user, 2026-12-31: flying off took too much space, and crumbling looked like slowly turning to dust).
// Drawn on a sprite centred on the ship (PlatesVisual.cs). Each slab is one piece, because simple sprites are to replace
// this shader (user, 2026-12-31). The user picked the look, "Shared", and
// had the slabs made 30% thinner (2026-12-31).
// _Plate0 and _Plate1: seconds since that plate was built (below 0: there's none), seconds since it broke (below 0: it's
// whole), and a random number of its own from 0 to 1, which gives its slabs their seams, cut corners, and rust.
// Premultiplied, so it shows on light hulls too.
Shader "Custom/ScrapPlates"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Darkest", Color) = (0.102, 0.1059, 0.1216, 1)
        _MainColor ("Main", Color) = (0.4706, 0.4902, 0.5294, 1)
        _HotColor ("Brightest", Color) = (0.9294, 0.949, 0.9804, 1)
        _RustColor ("Rust", Color) = (0.5412, 0.2902, 0.1412, 1)
        _Distance ("Distance From The Ship's Middle", Range(0.6, 1.2)) = 0.86
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 50
        [PerRendererData] _Plate0 ("First Plate (built, broke, own)", Vector) = (1, -1, 0.3, 0)
        [PerRendererData] _Plate1 ("Second Plate", Vector) = (1, -1, 0.6, 0)
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            // Reads its scale from unity_ObjectToWorld, which batching replaces with identity.
            "DisableBatching"="True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise2D.cginc"

            struct appdata_t { float4 vertex : POSITION; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 at     : TEXCOORD0; // world units from the ship's centre
            };

            fixed4 _DeepColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            fixed4 _RustColor;
            float _Distance;
            float _PixelsPerUnit;
            float4 _Plate0;
            float4 _Plate1;

            static const int SLABS = 10;
            static const float HALF_DEPTH = 0.0665;
            // Seconds one slab takes to fly in, or to break and fade, and how much later than the front ones those at the
            // back start.
            static const float BUILDS = 0.35, BUILD_DELAY = 0.15, BREAKS = 0.35, BREAK_DELAY = 0.03;
            // How many shards a slab breaks into (Cracked goes through 4).
            static const float SHARDS = 4;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                return OUT;
            }

            float Random(float n)
            {
                n = frac(n * 0.1031);
                n *= n + 33.33;
                n *= n + n;
                return frac(n);
            }

            float2 Turned(float2 p, float angle)
            {
                float c = cos(angle), s = sin(angle);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // One slab in its own frame, +y out of the ship: how light it is (x, 0 to 1), whether there's any slab here (y),
            // and whether it's rusty (z). Longer on its outer side, with each corner cut off by another amount.
            float3 Slab(float2 q, float2 size, float own, float facing)
            {
                float pixel = 1 / _PixelsPerUnit;
                float2 a = abs(q);
                float cut = lerp(0.01, 0.05, Random(own + (q.x > 0 ? 1 : 2) + (q.y > 0 ? 10 : 0)));
                float wide = size.x - (size.y - q.y) * 0.41;
                float edge = min(min(wide - a.x, size.y - a.y), (wide + size.y - cut - a.x - a.y) * 0.707);
                if (edge < 0)
                    return 0;

                // Lit from the top left of the screen, whichever way it faces.
                float2 light = Turned(normalize(float2(-0.5, 0.85)), -facing);
                float2 side = a.x / size.x > a.y / size.y ? float2(sign(q.x), 0) : float2(0, sign(q.y));
                float lit = dot(side, light);
                float outline = step(edge, pixel), rim = step(edge, 2 * pixel) * (1 - outline);
                float seamAt = (Random(own + 7) - 0.5) * size.x * 0.8;

                float shade = 0.4 + 0.07 * (hash21(floor(q / (2 * pixel)) + own * 17) - 0.5);
                shade += q.x > seamAt ? 0.07 : -0.03;
                shade = lerp(shade, 0.17, step(abs(q.x - seamAt), 0.55 * pixel));
                shade = lerp(shade, lit > 0 ? 0.55 + 0.35 * lit : 0.26, rim);
                float2 fromRivet = abs(a - size * float2(0.58, 0.34));
                float rivet = step(max(fromRivet.x, fromRivet.y), 0.75 * pixel) * (1 - outline);
                shade = lerp(shade, 0.8, rivet);
                shade = lerp(shade, 0.04, outline);

                float rust = step(0.8, hash21(floor(q / (3 * pixel)) + own * 31));
                rust *= step(0.3, Random(own + 9 + step(seamAt, q.x))) * (1 - rim) * (1 - outline) * (1 - rivet);
                return float3(shade, 1, rust);
            }

            // How far along the slab the crack before shard k runs, at height y: slanted, each its own way. The first and
            // the last are past the slab's ends.
            float Crack(float k, float y, float width, float own)
            {
                if (k < 0.5 || k > SHARDS - 0.5)
                    return k < 0.5 ? -9 : 9;
                float along = (k + 0.4 * (Random(own + k * 3.7) - 0.5)) / SHARDS;
                return width * (2 * along - 1) + 0.9 * (Random(own + k * 5.3) - 0.5) * y;
            }

            // Where on the whole slab this point of a broken one was. All its shards are knocked loose at once: they jump
            // apart and out of the ship, turning, and stop almost at once. Between them there's nothing: a point off the
            // slab.
            float2 Cracked(float2 q, float2 size, float own, float gone)
            {
                float burst = 1 - pow(1 - gone, 6);
                for (int j = 0; j < 4; j++)
                {
                    float k = float(j), side = 2 * (k + 0.5) / SHARDS - 1;
                    float2 way = float2(0.07 * side + 0.05 * (Random(own + k * 2.3) - 0.5), 0.03 + 0.13 * Random(own + k * 4.1));
                    float2 middle = float2(side * size.x, 0);
                    float2 inside = Turned(q - middle - way * burst, 1.6 * (Random(own + k * 6.7) - 0.5) * burst) + middle;
                    if (inside.x > Crack(k, inside.y, size.x, own) && inside.x < Crack(k + 1, inside.y, size.x, own)
                        && Slab(inside, size, own, 0).y > 0)
                        return inside;
                }
                return 10;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = (floor(IN.at * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float2 size = float2(_Distance * tan(UNITY_PI / SLABS) - 0.012, HALF_DEPTH);
                float4 color = 0;
                for (int i = 0; i < SLABS; i++)
                {
                    int owner = i % 2;
                    float4 plate = owner == 0 ? _Plate0 : _Plate1;
                    // The first slab is straight ahead; how far around from it this one is, 0 to 1.
                    float around = min(i, SLABS - i) / (SLABS * 0.5);
                    float come = 1 - pow(1 - saturate((plate.x - BUILD_DELAY * around) / BUILDS), 2);
                    float gone = plate.y < 0 ? 0 : saturate((plate.y - BREAK_DELAY * around) / BREAKS);
                    if (plate.x < 0 || come <= 0 || gone >= 1)
                        continue;

                    float own = (1 + plate.z * 9) * 3 + i * 1.7;
                    float angle = UNITY_HALF_PI + i * UNITY_TWO_PI / SLABS;
                    float2 centre = float2(cos(angle), sin(angle)) * (_Distance + 0.45 * (1 - come));
                    float facing = angle - UNITY_HALF_PI + (Random(own + 1) - 0.5) * 1.5 * (1 - come);
                    float2 q = Turned(p - centre, -facing);
                    if (gone > 0)
                        q = Cracked(q, size, own, gone);
                    float3 slab = Slab(q, size, own, facing);
                    if (slab.y <= 0)
                        continue;

                    // The glint passes about half a second after the plate was built; a breaking slab flashes.
                    float late = (plate.x - BUILDS - 0.1 - 0.3 * around - 0.06 * q.x / size.x) / 0.05;
                    float glint = plate.y < 0 ? 0.7 * exp(-late * late) : 0.6 * exp(-20 * gone);
                    float shade = saturate(slab.x + glint);
                    float3 rgb = lerp(_DeepColor.rgb, _MainColor.rgb, saturate(shade * 2));
                    rgb = lerp(rgb, _HotColor.rgb, pow(saturate(shade * 2 - 1), 2.5));
                    rgb = lerp(rgb, _RustColor.rgb * (0.35 + shade), slab.z * (1 - glint) * 0.8);
                    float cover = come * (1 - smoothstep(0.3, 1, gone));
                    color = float4(rgb * cover, cover) + color * (1 - cover);
                }
                return color;
            }
            ENDCG
        }
    }
}
