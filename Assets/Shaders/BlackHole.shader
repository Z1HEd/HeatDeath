// The Black Hole missile's hole, from opening to the end of its blast, on a 1-unit circle sprite as wide as its pull
// (user's pick, 2026-12-28; previews/black-hole.html is the same picture with sliders):
// - the hole: light is followed back from the eye around it, so its tilted disc of glowing gas shows bent above and
//   below the black centre;
// - the picture behind it, ships included, bent around it and darker the closer it gets. That picture is everything on
//   the sorting layers up to Effects (_CameraSortingLayerTexture, made while a ScreenDistortion exists), so the hole
//   itself is on the Distortion layer above them;
// - streaks that appear at the edge of the pull and fall in, faster and hotter as they go;
// - the blast: the disc's threads of gas flung out, a flat wave, a flash, embers.
// Lengths are in the look's own units: the pull reaches 3, the blast 1.5, and the whole look scales with the sprite.
// Pixels keep their size. BlackHole.cs sets the moment it's at; _Seed (0 to 1) gives each its own tilt, gas, and streaks.
// It draws only the pixels it changes, so two holes close together don't cut each other off.
Shader "Custom/BlackHole"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _PixelsPerUnit ("Pixels Per Unit", Float) = 50
        _Size ("Hole Size", Range(0.3, 1)) = 0.65
        _Streaks ("Streaks", Range(0, 1)) = 0.5
        _Brightness ("Brightness", Range(0.5, 1)) = 1
        _Distortion ("Distortion", Range(0, 2)) = 1
        [PerRendererData] _Seed ("Random Seed (0 to 1)", Float) = 0
        [PerRendererData] _Age ("Seconds Since It Opened", Float) = 1
        [PerRendererData] _Open ("How Far Open (0 to 1)", Float) = 1
        [PerRendererData] _Fall ("How Far Fallen In (0 to 1)", Float) = 0
        [PerRendererData] _Blast ("Seconds Since The Blast (below 0: not yet)", Float) = -1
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
        Blend One Zero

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
                float4 vertex  : SV_POSITION;
                float3 at      : TEXCOORD0; // xy: look units from the centre; z: world units per look unit
                float4 screen  : TEXCOORD1; // on the picture behind: xy the hole's centre, zw one look unit
            };

            sampler2D _CameraSortingLayerTexture;
            float _PixelsPerUnit;
            float _Size;
            float _Streaks;
            float _Brightness;
            float _Distortion;
            float _Seed;
            float _Age;
            float _Open;
            float _Fall;
            float _Blast;

            static const float REACH = 2.97;  // where the streaks appear
            static const float CORE = 0.6;    // the black centre's radius at Hole Size 1
            static const float BLAST = 1.5;
            // The glow from cool to hot, sampled from NASA's black hole picture (user's reference), as sRGB.
            static const float3 GLOW[7] =
            {
                float3(0, 0, 0), float3(0.35, 0.04, 0.02), float3(0.55, 0.07, 0.02), float3(0.72, 0.12, 0.02),
                float3(0.86, 0.25, 0.02), float3(0.96, 0.45, 0.04), float3(0.99, 0.60, 0.16)
            };

            float2 OnScreen(float2 world)
            {
                float4 screen = ComputeScreenPos(mul(UNITY_MATRIX_VP, float4(world, 0, 1)));
                return screen.xy / screen.w;
            }

            v2f vert(appdata_t IN)
            {
                float unitSize = length(unity_ObjectToWorld._m00_m10_m20) / 6; // the sprite is 6 look units across
                float2 centre = unity_ObjectToWorld._m03_m13;

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at = float3(IN.vertex.xy * 6, unitSize);
                OUT.screen.xy = OnScreen(centre);
                OUT.screen.zw = OnScreen(centre + unitSize) - OUT.screen.xy;
                return OUT;
            }

            // The colours are blended as sRGB, as in the preview, while the picture behind is linear.
            float3 ToSRGB(float3 rgb) { return pow(max(rgb, 0), 1 / 2.2); }
            float3 ToLinear(float3 rgb) { return pow(max(rgb, 0), 2.2); }

            float3 Behind(v2f IN, float2 p)
            {
                float2 uv = IN.screen.xy + p * IN.screen.zw;
                return ToSRGB(tex2Dlod(_CameraSortingLayerTexture, float4(uv, 0, 0)).rgb);
            }

            // Sine-free hash (as LightningCommon's), 0 to 1.
            float Hash(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            // Stays 0 to n for negative values too, unlike fmod.
            float Wrap(float value, float n) { return value - n * floor(value / n); }

            float2 Rotate(float2 p, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // Value noise around a circle: y wraps every `around` cells. The seed moves it to another stretch, so every
            // hole has its own gas.
            float RingNoise(float2 p, float around)
            {
                p.x += _Seed * 100;
                float2 i = floor(p), f = frac(p), u = f * f * (3 - 2 * f);
                float y0 = Wrap(i.y, around), y1 = Wrap(i.y + 1, around);
                return lerp(lerp(hash21(float2(i.x, y0)), hash21(float2(i.x + 1, y0)), u.x),
                            lerp(hash21(float2(i.x, y1)), hash21(float2(i.x + 1, y1)), u.x), u.y);
            }

            // 0: no glow, 1: the hottest, in whole steps.
            float3 Heat(float v) { return GLOW[(int)floor(saturate(v) * 6 + 0.5)] * _Brightness; }

            // 1 on a line, 0 off it, at least about a pixel wide.
            float Stroke(float away, float halfWidth, float pixel) { return step(away, max(0.62 * pixel, halfWidth)); }

            // ---- Streaks: each fades in at the edge and falls in, in one piece, turning, faster and faster. ----
            static const float LANES = 30;       // places around the edge where streaks appear, two in each
            static const float SPIN = 1.4;       // radians per second, the same for all
            static const float WHIRL = 0.9;      // extra turn by the time they reach the hole
            static const float FALL_TIME = 0.85; // seconds from the edge to the centre
            static const float FALL_POWER = 1.8; // how sharply the fall speeds up
            static const float LAG = 0.13;       // how far the tail falls behind the head: turns the streak inward

            float StreaksAt(float r, float angle, float rim, float inner, float age, float pixel)
            {
                if (r > rim + 0.03 || r < inner)
                    return 0;
                float best = 0, cell = UNITY_TWO_PI / LANES, depth = max(0, 1 - r / rim);
                float x = angle - SPIN * age - WHIRL * depth * depth * depth; // the angle among the turning streaks
                for (int i = 0; i < 8; i++)
                {
                    float k = floor(x / cell) + i / 2, pair = i % 2;
                    float s = Wrap(k, LANES) * 3.1 + pair * 57 + _Seed * 100;
                    float span = 0.36 + 0.2 * Hash(s + 4);
                    float along = ((k + Hash(s + 3)) * cell - x) / span; // 0 at the streak's head, 1 at its tail
                    float life = FALL_TIME * (1 + 0.3 * Hash(s + 1));
                    float lives = age / (life * (1 + LAG)) + Hash(s + 2), streakAge = frac(lives) * (1 + LAG);
                    if (along < 0 || along > 1 || Hash(s * 1.7 + floor(lives) * 13.7 + 5) > 0.55 * _Streaks)
                        continue;
                    float fallen = saturate(streakAge - along * LAG);
                    float off = r - rim * (1 - pow(fallen, FALL_POWER));
                    // Off the line by this much, not just closer in: the streak lies at a slant.
                    float slant = rim * FALL_POWER * pow(fallen, FALL_POWER - 1) * LAG / span;
                    float apart = abs(off) / length(float2(1 + slant * 3 * WHIRL * depth * depth / rim, slant / r));
                    float fade = 1 - along;
                    best = max(best, fade * smoothstep(0, 0.35, streakAge)
                        * Stroke(apart, lerp(0.004, 0.0105, fade), pixel));
                }
                return best;
            }

            // ---- The hole: glowing gas, sheared as it circles, brighter on the side that comes toward us. ----
            static const float GAS_IN = 2.5, GAS_OUT = 6; // in radii of the hole itself; its shadow is 2.6

            float Gas(float r, float angle, float age)
            {
                float f = (r - GAS_IN) / (GAS_OUT - GAS_IN);
                if (f < 0 || f > 1)
                    return 0;
                float turn = (angle - 7 * pow(GAS_IN / r, 1.5) * age) / UNITY_TWO_PI;
                float n = 0.55 * RingNoise(float2(r * 3, turn * 5), 5)
                        + 0.3 * RingNoise(float2(r * 7 + 9, turn * 11), 11)
                        + 0.15 * RingNoise(float2(r * 15 + 31, turn * 23), 23);
                float toward = 1 - 0.22 * cos(angle);
                return smoothstep(0, 0.1, f) * pow(1 - f, 1.1) * (0.12 + 2.1 * n * n) * toward * toward * 1.15;
            }

            // Follows the light back from the eye, bent by the hole, and adds the gas wherever it crosses the disc.
            // rgb: what's behind the hole, already bent.
            void DrawHole(float2 p, float age, float pixel, inout float3 rgb)
            {
                float2 q = p * (2.6 / CORE);
                float b = length(q);
                if (b > 8.5)
                    return;
                float3 pos = float3(q, 8), vel = float3(0, 0, -1);
                // The disc lies this far (radians) from edge-on.
                static const float ELEVATION = 0.2;
                float3 up = float3(0, cos(ELEVATION), sin(ELEVATION)), front = float3(0, -sin(ELEVATION), cos(ELEVATION));
                float heat = 0, through = 1, side = dot(pos, up), crossings = 0;
                bool caught = false;
                [loop] for (int i = 0; i < 56; i++)
                {
                    float r = length(pos), dt = clamp(0.17 * (r - 0.6), 0.05, 0.9);
                    vel -= 1.5 * b * b * pos / (r * r * r * r * r) * dt;
                    float3 next = pos + vel * dt;
                    float nextSide = dot(next, up);
                    // Only the disc itself and its bent image: further ones all lie in the thin ring below.
                    if (side * nextSide < 0)
                    {
                        crossings++;
                        float3 hit = lerp(pos, next, side / (side - nextSide));
                        float v = Gas(length(hit), atan2(-dot(hit, front), hit.x), age);
                        if (crossings <= 2 && v > 0.02)
                        {
                            float a = saturate(v * 1.7);
                            heat += through * a * v;
                            through *= 1 - a;
                        }
                    }
                    pos = next;
                    side = nextSide;
                    caught = length(pos) < 1.05;
                    if (caught || pos.z < -8)
                        break;
                }
                // The thin ring of light that circled the hole before it got away.
                float ring = step(abs(b - 2.6), 0.62 * pixel * 2.6 / CORE);
                float3 light = Heat(heat) + through * ring * Heat(0.5);
                rgb = light + rgb * (caught ? 0 : through * (1 - ring));
            }

            // Where the light seen at p comes from: the hole bends it around itself and drags it along with the disc,
            // so a hull under the disc wraps around the hole.
            float2 Bent(float2 p, float shadow)
            {
                float r = max(length(p), 0.001), fade = saturate(1 - pow(r / (shadow * 4.5), 2));
                fade *= fade * _Distortion;
                return Rotate(p, -1.1 * shadow / r * fade) / r * (r - 1.9 * shadow * shadow / r * fade);
            }

            // ---- The blast: the disc's threads of gas flung out, breaking up as they cool. t: seconds since. ----
            static const float COOLING = 0.7;

            float Eased(float t, float over)
            {
                float left = 1 - saturate(t / over);
                return 1 - left * left * left;
            }

            // Threads of gas around a circle, as in the disc. x: 0 at the centre, 1 at the front.
            float Threads(float x, float turn, float t)
            {
                turn += 0.1 / (x + 0.25) + t * 0.12; // still winding the way the disc did
                return 0.5 * RingNoise(float2(x * 13, turn * 5), 5)
                     + 0.32 * RingNoise(float2(x * 29 + 9, turn * 11), 11)
                     + 0.18 * RingNoise(float2(x * 61 + 31, turn * 23), 23);
            }

            void DrawBlast(float2 p, float t, float front, float pixel, inout float3 rgb)
            {
                float cool = t / COOLING;
                if (cool > 1)
                    return;
                float r = length(p), turn = atan2(p.y, p.x) / UNITY_TWO_PI, v = 0;
                // The shell: thickest at its front, thinning to nothing behind it.
                float x = r / max(front, 0.001);
                if (x < 1)
                {
                    float n = Threads(x, turn, t), patches = RingNoise(float2(x * 1.5 + 50, turn * 9 + t), 9);
                    v = pow(x, 1 + 7 * cool) * (0.1 + 2.6 * n * n) * (1.35 - cool) - cool * (0.25 + 0.9 * patches);
                }
                // The disc itself, let go: a flat wave that outruns the shell.
                float2 lying = float2(p.x, p.y / 0.2);
                float w = length(lying) / max(BLAST * Eased(t, 0.26), 0.001);
                if (w < 1)
                {
                    float n = Threads(w, atan2(lying.y, lying.x) / UNITY_TWO_PI, t);
                    v = max(v, pow(w, 2.5) * (0.3 + 2.4 * n * n) * (1 - smoothstep(0.12, 0.5, t)));
                }
                // The flash, with a flare along the disc.
                float flash = 0.16 + 2.2 * t;
                v += 1.7 * exp(-t * 15) * exp(-r * r / (flash * flash));
                v += 1.5 * exp(-t * 16) * exp(-abs(p.y) * 26) * exp(-abs(p.x) * 1.3);
                float a = saturate(v * 1.7) * step(0.09, v);
                rgb = Heat(v) * a + rgb * (1 - a);
                // The front: a thin bright circle to its full reach.
                float edge = Stroke(abs(r - front), 0.0105, pixel) * (1 - smoothstep(0.25, 0.6, t));
                rgb = max(rgb, Heat(1 - 0.9 * cool) * edge);
                // Embers: the streaks again, thrown back out.
                static const float EMBERS = 34;
                float lane = (turn + 0.05 * r) * EMBERS, k = floor(lane), s = k * 3.7 + 9 + _Seed * 100;
                float head = (0.6 + 0.4 * Hash(s)) * BLAST * Eased(t, COOLING), tail = 0.5 * (1 - cool) * head;
                float off = abs(lane - k - 0.2 - 0.6 * Hash(s + 1)) * UNITY_TWO_PI / EMBERS * r;
                if (Hash(s + 2) < 0.55 && r < head && r > head - tail)
                {
                    float fade = 1 - (head - r) / tail;
                    rgb = max(rgb, Heat(1 - 0.6 * cool) * Stroke(off, lerp(0.004, 0.0105, fade), pixel) * fade);
                }
            }

            float4 frag(v2f IN) : SV_Target
            {
                float pixel = 1 / (_PixelsPerUnit * IN.at.z); // one pixel of the look, in look units
                float2 p = (floor(IN.at.xy / pixel) + 0.5) * pixel;
                // The seed tilts the disc up to 45 degrees either way from level (user). What's behind it isn't tilted.
                float2 turned = Rotate(p, (_Seed - 0.5) * UNITY_HALF_PI);
                float r = length(p);
                float3 unchanged = Behind(IN, IN.at.xy), rgb = unchanged;
                if (_Blast >= 0)
                {
                    // The front pushes the picture outward as it passes.
                    float front = BLAST * Eased(_Blast, 0.4), off = (r - front) / 0.16;
                    float push = 0.22 * _Distortion * exp(-off * off) * smoothstep(0, 0.05, _Blast)
                        * (1 - smoothstep(0, 0.5, _Blast));
                    if (push > 0.004)
                        rgb = Behind(IN, p - p / max(r, 0.001) * push);
                    DrawBlast(turned, _Blast, front, pixel, rgb);
                }
                else
                {
                    // As it falls in, everything shrinks with it and turns faster.
                    float scale = max(_Size * _Open * (1 - _Fall), 0.001), shadow = CORE * scale;
                    float age = _Age + 0.35 * _Fall;
                    if (r < shadow * 4.5 && _Distortion > 0)
                        rgb = Behind(IN, Bent(p, shadow));
                    // Little light gets out down there.
                    rgb *= lerp(1, smoothstep(0.9, 2.5, r / shadow), min(1, _Distortion));

                    float rim = max(REACH * (1 - _Fall), 0.001);
                    float streak = StreaksAt(r, atan2(p.y, p.x), rim, 1.05 * shadow, age, pixel) * min(1, _Open * 1.5);
                    // Streaks heat up on their way in: dark red at the edge, orange as they reach the hole.
                    float closeness = saturate((rim - r) / max(rim - shadow, 0.001));
                    rgb = max(rgb, Heat(streak * lerp(0.25, 0.85, closeness * closeness)));
                    DrawHole(turned / scale, age, pixel / scale, rgb);
                }
                clip(any(abs(rgb - unchanged) > 0.002) ? 1 : -1);
                return float4(ToLinear(rgb), 1);
            }
            ENDCG
        }
    }
}
