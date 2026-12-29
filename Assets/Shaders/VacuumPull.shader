// The Vacuum Cannon's shell and blast. The shell is a small black ball with a pale violet rim. The blast's streaks go
// the way it moves enemies. Pushing, they fly out to its edge, and a ring opens up behind them. Pulling (Implosion),
// they fall like the Black Hole's from the edge into a small ring in the middle, and then the edge and the ring fall in
// too. Drawn on the 1-unit circle sprite, which Explosion.cs grows to the blast's reach, so the thin circle at
// the edge is the edge of the hitbox while it grows. _Seed makes every blast's streaks its own.
Shader "Custom/VacuumPull"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
        _Brightness ("Brightness", Range(0.3, 1.2)) = 1
        _Colour ("Colour (0: grey)", Range(0, 1)) = 0.4
        _CoreSize ("Core Size (share of the radius, 1: only the core)", Range(0, 1)) = 0.12
        [Toggle] _CoreFilled ("Core Filled With Black", Float) = 0
        _Streaks ("Streaks Per Unit Of The Edge", Float) = 6
        [PerRendererData] _Pulls ("Pulls Instead Of Pushing (0 or 1)", Float) = 1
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
        Blend SrcAlpha OneMinusSrcAlpha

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
            float _Colour;
            float _CoreSize;
            float _CoreFilled;
            float _Streaks;
            float _Pulls;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on VacuumExplosion.prefab).
            static const float GROWS = 0.2, FADES = 0.3;

            // Dark violet to nearly white (sRGB).
            static const float3 GLOW[7] =
            {
                float3(0, 0, 0), float3(0.17, 0.05, 0.32), float3(0.32, 0.12, 0.56), float3(0.5, 0.22, 0.82),
                float3(0.68, 0.36, 1), float3(0.83, 0.6, 1), float3(0.96, 0.88, 1)
            };

            v2f vert(appdata_t IN)
            {
                float radius = length(unity_ObjectToWorld._m00_m10_m20) / 2;
                // Room for the edge's drift and for whole pixels there.
                IN.vertex.xy *= 1.05 + 2 / (_PixelsPerUnit * max(radius, 0.001));

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at.xy = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                OUT.at.z = radius;
                return OUT;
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

            // ---- Streaks: each crosses the blast in one piece, turning. Pulled in from the edge, it gets faster and
            // faster, as the Black Hole's; pushed out from the middle, it's straighter, longer, and slows down a little.
            static const float SPIN = 1.4;       // radians per second, the same for all
            static const float WHIRL = 0.9;      // extra turn between the edge and the centre
            static const float CROSS_TIME = 0.3; // seconds between the edge and the centre
            static const float FALL_POWER = 1.8; // how sharply the fall speeds up

            // Between the radii `inner` and `rim`.
            float StreaksAt(float r, float angle, float rim, float inner, float seconds, float pixel)
            {
                if (r > rim || r < inner)
                    return 0;
                bool pulls = _Pulls > 0.5;
                float power = pulls ? FALL_POWER : 1.15;
                float lag = pulls ? 0.2 : 0.4; // how far the tail is behind the head: turns the streak along its way
                float whirl = pulls ? WHIRL : -WHIRL;
                // Two in each lane, so a bigger blast has more streaks.
                float lanes = max(5, floor(UNITY_PI * rim * _Streaks + 0.5));
                float best = 0, cell = UNITY_TWO_PI / lanes, depth = 1 - r / rim;
                float x = angle - SPIN * seconds - whirl * depth * depth * depth; // the angle among the turning streaks
                for (int i = 0; i < 8; i++)
                {
                    float k = floor(x / cell) + i / 2, pair = i % 2;
                    float s = Wrap(k, lanes) * 3.1 + pair * 57 + _Seed * 100;
                    float span = (0.36 + 0.2 * Hash(s + 4)) * (pulls ? 1 : 0.5);
                    float along = ((k + Hash(s + 3)) * cell - x) / span; // 0 at the streak's head, 1 at its tail
                    float life = CROSS_TIME * (1 + 0.3 * Hash(s + 1)) * (1 + lag);
                    float lives = seconds / life + Hash(s + 2), born = (floor(lives) - Hash(s + 2)) * life;
                    // One in five is missing. The last ones arrive as the blast ends.
                    if (along < 0 || along > 1 || Hash(s * 1.7 + floor(lives) * 13.7 + 5) > 0.8
                        || born > GROWS + FADES - 0.95 * life)
                        continue;
                    float age = frac(lives) * (1 + lag), crossed = saturate(age - along * lag);
                    float fallen = pulls ? crossed : 1 - crossed; // 0 at the edge, 1 at the centre
                    float off = r - rim * (1 - pow(fallen, power));
                    // Off the line by this much, not just closer in: the streak lies at a slant.
                    float slant = rim * power * pow(fallen, power - 1) * lag / span;
                    float apart = abs(off) / length(float2(1 + slant * 3 * WHIRL * depth * depth / rim, slant / r));
                    if (apart < 0.62 * pixel)
                        best = max(best, (1 - along)
                            * (pulls ? 0.45 + 0.55 * smoothstep(0, 0.35, age) : 1.15 - 0.5 * age));
                }
                return best;
            }

            // 0: nothing, 1: the brightest, in whole steps.
            fixed4 Heat(float v)
            {
                int shade = (int)floor(saturate(v) * 6 + 0.5);
                // Less colour, the same brightness.
                float3 rgb = lerp(dot(GLOW[shade], float3(0.3, 0.59, 0.11)), GLOW[shade], _Colour) * _Brightness;
                return fixed4(pow(saturate(rgb), 2.2), shade > 0);
            }

            // The blast that pushes: how bright it is here, 0 to 1.
            float Pushing(float r, float angle, float full, float seconds, float pixel)
            {
                float turn = angle / UNITY_TWO_PI;
                // The edge drifts on a little once it stands, and the ring keeps opening, so nothing holds still.
                float edge = full * _Grown * (1 + 0.05 * (1 - exp(-6 * FADES * _Faded)));
                float ring = 0.8 * full * (1 - exp(-4 * seconds));
                float v = r < full * _Grown ? StreaksAt(r, angle, full, ring, seconds, pixel) : 0;

                // Both circles are brighter on some stretches, and break up as they fade.
                float uneven = RingNoise(float2(3, turn * 6 - 0.6 * seconds), 6);
                if (abs(r - edge) < 0.55 * pixel)
                    v = max(v, (0.35 + 0.65 * uneven) * (1 - 0.5 * _Faded)
                               - 1.3 * _Faded * RingNoise(float2(50, turn * 9), 9));
                if (abs(r - ring) < 0.55 * pixel)
                    v = max(v, (0.75 + 0.25 * uneven) * (1 - _Faded)
                               - 0.5 * _Faded * RingNoise(float2(70, turn * 7), 7));
                return v;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float pixel = 1 / _PixelsPerUnit;
                float2 p = (floor(IN.at.xy / pixel) + 0.5) * pixel;
                float r = length(p), angle = atan2(p.y, p.x), turn = angle / UNITY_TWO_PI;

                float seconds = GROWS * _Grown + FADES * _Faded;
                float full = IN.at.z / max(_Grown, 0.01);
                if (_Pulls < 0.5)
                    return Heat(Pushing(r, angle, full, seconds, pixel));

                // Once the blast stands, its edge falls in like a streak, and the core shrinks away at the very end.
                float edge = IN.at.z * (1 - pow(_Faded, FALL_POWER));
                float core = _CoreSize * full * min(1, 1.6 * _Grown) * (1 - pow(_Faded, 2.5));

                // What's left of the core at the end is a bright dot.
                if (_Faded > 0 && core < 1.7 * pixel)
                    return Heat(r < 1.7 * pixel);
                // The core's rim shimmers.
                if (abs(r - core) < 0.6 * pixel && core > 0.5 * pixel)
                    return Heat(0.7 + 0.3 * RingNoise(float2(20, turn * 5 + 2 * _Time.y), 5));
                if (r < core)
                    return fixed4(0, 0, 0, _CoreFilled);

                float v = r < IN.at.z ? StreaksAt(r, angle, full, core, seconds, pixel) : 0;
                // The edge: a thin circle, brighter on some stretches, breaking up as it falls.
                if (abs(r - edge) < 0.55 * pixel && edge > core)
                    v = max(v, (0.35 + 0.65 * RingNoise(float2(3, turn * 6 - 0.6 * seconds), 6)) * (1 - 0.6 * _Faded)
                               - 0.9 * _Faded * RingNoise(float2(50, turn * 9), 9));
                return Heat(v);
            }
            ENDCG
        }
    }
}
