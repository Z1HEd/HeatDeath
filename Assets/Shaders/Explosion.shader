// A ring of threads bursting out of a white-hot flash, cooling to dark red as it grows: Overkill's blast. Missiles,
// mines, and Payback had it too until 2026-12-30 (PlainExplosion.shader now). Drawn on the blast's 1-unit circle sprite,
// which Explosion.cs grows to the blast's reach, so the ring's front is the edge of the hitbox. The user picked the look
// (2026-12-29). _Seed makes every blast's threads and sparks its own.
Shader "Custom/Explosion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
        _Brightness ("Brightness", Range(0.3, 1.2)) = 1
        _RedToOrange ("Red To Orange", Range(0, 1)) = 0.5
        _DarkRedness ("How Much Redder The Dark Parts Are", Range(0, 14)) = 3.5
        _ColourStrength ("Colour Strength (0 is grey)", Range(0, 1)) = 1
        _Contrast ("Contrast Between Dark And Bright Parts", Range(0, 1)) = 1
        _Colours ("Colours", Range(2, 7)) = 5
        _Flash ("Flash Strength", Range(0, 3)) = 2.3
        [PerRendererData] _Seed ("Random Seed (0 to 1)", Float) = 0
        [PerRendererData] _Grown ("How Far Grown (0 to 1)", Float) = 1
        [PerRendererData] _Faded ("How Far Faded (0 to 1)", Float) = 0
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
                float3 at     : TEXCOORD0; // xy: world units from the centre; z: the hitbox's radius now
            };

            float _PixelsPerUnit;
            float _Brightness;
            float _RedToOrange;
            float _DarkRedness;
            float _ColourStrength;
            float _Contrast;
            float _Colours;
            float _Flash;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on Explosion.prefab).
            static const float GROWS = 0.2, FADES = 0.42;
            // How far the ring still drifts while it fades, as a share of the radius.
            static const float DRIFT = 0.04;

            // The shades from black to white-hot: how bright and how strong the colour is.
            static const float2 SHADES[10] =
            {
                float2(0.00, 1.00), float2(0.24, 1.00), float2(0.42, 1.00), float2(0.63, 1.00), float2(0.83, 0.98),
                float2(0.97, 0.92), float2(1.00, 0.80), float2(1.00, 0.62), float2(1.00, 0.36), float2(1.00, 0.10)
            };

            // The brightness every shade moves toward as the contrast falls.
            static const float MIDDLE = 0.62;

            v2f vert(appdata_t IN)
            {
                float radius = length(unity_ObjectToWorld._m00_m10_m20) / 2;
                // Room for the drift and for whole pixels at the edge.
                IN.vertex.xy *= 1 + DRIFT + 2 / (_PixelsPerUnit * max(radius, 0.001));

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at.xy = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                OUT.at.z = radius;
                return OUT;
            }

            // Exact: the usual shortcut, a power of 2.2, crushes dark values, so muted colours lost their green and blue.
            float3 ToLinear(float3 rgb)
            {
                return float3(GammaToLinearSpaceExact(rgb.r), GammaToLinearSpaceExact(rgb.g), GammaToLinearSpaceExact(rgb.b));
            }

            // Darker shades are redder, brighter ones more orange. Blue never rises above green, or it would turn pink.
            float3 Shade(int i)
            {
                float hue = max(0, _RedToOrange * 30 + (i - 4) * _DarkRedness + max(0, i - 6) * 4) / 60;
                float red = lerp(MIDDLE, SHADES[i].x, _Contrast), blue = red * (1 - SHADES[i].y);
                float3 colour = float3(red, lerp(blue, red, hue), blue);
                return lerp(dot(colour, float3(0.3, 0.59, 0.11)), colour, _ColourStrength);
            }

            // 0: black, 1: hot, up to 1.29: white-hot, in hard steps.
            float3 Heat(float v)
            {
                float shade = floor(clamp(v, 0, 9.0 / 7.0) * _Colours + 0.5) / _Colours * 7;
                int i = (int)floor(shade);
                return min(lerp(Shade(i), Shade(min(i + 1, 9)), frac(shade)) * _Brightness, 1);
            }

            // Sine-free random number, 0 to 1.
            float Hash(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // Stays 0 to n for negative values too, unlike fmod.
            float Wrap(float value, float n) { return value - n * floor(value / n); }

            // Value noise around a circle: y wraps every `around` cells.
            float RingNoise(float2 p, float around)
            {
                p.x += _Seed * 100;
                float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
                float y0 = Wrap(i.y, around), y1 = Wrap(i.y + 1, around);
                return lerp(lerp(hash21(float2(i.x, y0)), hash21(float2(i.x + 1, y0)), u.x),
                            lerp(hash21(float2(i.x, y1)), hash21(float2(i.x + 1, y1)), u.x), u.y);
            }

            // Threads lying around the centre, in three sizes. x: outward; turn: around the centre.
            float Threads(float x, float turn)
            {
                return 0.46 * RingNoise(float2(x * 11, turn * 4), 4)
                     + 0.33 * RingNoise(float2(x * 27 + 9, turn * 7), 7)
                     + 0.21 * RingNoise(float2(x * 60 + 31, turn * 15), 15);
            }

            // Short sparks flying out inside the ring, slowing down, up to one in each lane around the centre.
            float Sparks(float r, float turn, float full, float seconds, float age, float pixel)
            {
                // Bigger blasts have more sparks instead of bigger ones. The odd number keeps a blast's radius from
                // lying right between two counts.
                float lanes = 41 * max(1, floor(full / 1.5 + 0.47));
                float lane = (turn + 0.5) * lanes, k = floor(lane), s = k * 3.7 + 57 + _Seed * 100;
                // In uneven groups.
                if (Hash(s + 2) > 1.5 * RingNoise(float2(25, k / lanes * 8), 8) - 0.12)
                    return 0;
                float head = full * lerp(0.45, 0.92, Hash(s)) * (1 - exp(-6 * seconds));
                float tail = full * 0.15 * (0.35 + 0.65 * Hash(s + 4)) * (1 - 0.75 * age) * min(1, 14 * seconds);
                float off = abs(lane - k - 0.25 - 0.5 * Hash(s + 1)) * UNITY_TWO_PI / lanes * r;
                if (r > head || r < head - tail || off > 0.55 * pixel)
                    return 0;
                return (1 - 0.8 * (head - r) / tail) * max(0, 1.15 - age * (1 + 0.5 * Hash(s + 5)));
            }

            float4 frag(v2f IN) : SV_Target
            {
                float pixel = 1 / _PixelsPerUnit;
                float2 p = (floor(IN.at.xy / pixel) + 0.5) * pixel;
                float r = length(p), turn = atan2(p.y, p.x) / UNITY_TWO_PI;

                float fading = FADES * _Faded, seconds = GROWS * _Grown + fading;
                float age = seconds / (GROWS + FADES); // 0 to 1
                float full = IN.at.z / max(_Grown, 0.01);
                float front = IN.at.z * (1 + DRIFT * (1 - exp(-6 * fading)));
                float strength = 1.35 * (1 - 0.52 * age) * (1 - pow(age, 2.2));

                // The ring: brightest at its front, while the middle opens up behind it. Once the front stands, the
                // threads keep flowing out through it, and the ring breaks up in patches.
                float v = 0, x = r / max(front, 0.001), hole = 0.9 * (1 - exp(-5.4 * seconds));
                if (x < 1 && x > hole)
                {
                    float threads = Threads(x - 0.3 * (1 - exp(-4 * fading)), turn);
                    v = pow((x - hole) / (1 - hole), 1.2) * (0.05 + 6 * threads * threads * threads) * strength;
                }
                v -= 0.575 * pow(age, 2.25) * RingNoise(float2(50, turn * 9 + seconds), 9);
                // The front itself: a thin circle, brighter on some stretches.
                if (abs(r - front) < 0.55 * pixel)
                    v = max(v, (0.45 + 0.75 * RingNoise(float2(3, turn * 6), 6)) * strength);
                v = max(v, 0.8 * Sparks(r, turn, full, seconds, age, pixel));

                // The brightest parts level off instead of all reaching the brightest shade. Everything cools as it
                // grows.
                v = 0.8 * (1 - exp(-1.1 * max(v, 0))) * (0.72 + 0.75 * exp(-9 * seconds));

                // The flash: a white-hot middle made of the same threads, filling the ring at first, then dying down.
                if (r < front)
                {
                    float reach = full * (0.16 + 1.6 * seconds), threads = Threads(r / full * 1.6 - 0.6 * seconds + 22, turn);
                    v = max(v, _Flash * exp(-pow(seconds / 0.12, 1.6)) * exp(-r * r / (reach * reach))
                               * (0.45 + 1.1 * threads));
                }

                // Both halves of the blend are worked out as sRGB, so half-covered pixels aren't too bright.
                float cover = saturate(3 * v) * step(0.05, v);
                return float4(ToLinear(Heat(v) * cover), 1 - ToLinear(1 - cover).r);
            }
            ENDCG
        }
    }
}
