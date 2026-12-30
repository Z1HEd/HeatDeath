// War Cry's shout: in 5 or 6 directions, arcs fly out one behind another, thick in the middle and thin at their ends,
// like the lines drawn beside a shouting mouth. Drawn on the blast's 1-unit circle sprite, which Explosion.cs grows to
// the blast's reach, so the first arcs run along the edge of the hitbox; later ones stop shorter. Each push of air
// shifts the ships and stars behind it outward as it passes. The ship itself stays clear. _Seed gives every shout its
// own directions. The user picked the look (2026-12-30).
// Premultiplied, so it shows on light hulls too. Where it bends the picture, it draws the whole picture, bent.
Shader "Custom/ShoutWave"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Faint", Color) = (0.42, 0.015, 0.03, 1)
        _MainColor ("Main", Color) = (0.95, 0.06, 0.06, 1)
        _HotColor ("Brightest", Color) = (1, 0.6, 0.42, 1)
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
        _Bend ("How Far It Shifts The Picture (world units)", Range(0, 0.25)) = 0.19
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
            #include "PictureBehind.cginc"

            struct appdata_t { float4 vertex : POSITION; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 at     : TEXCOORD0; // xy: world units from the centre; z: the hitbox's radius now
                float4 screen : TEXCOORD1; // on the picture behind: xy the centre, zw one world unit
            };

            fixed4 _DeepColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _PixelsPerUnit;
            float _Bend;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on WarCryBlast.prefab).
            static const float GROWS = 0.2, FADES = 0.5;
            // How far the first arcs still drift while the shout fades, as a share of the radius.
            static const float DRIFT = 0.04;
            // Arcs one behind another in each direction, and the seconds between them.
            static const int ARCS = 4;
            static const float APART = 0.085;

            v2f vert(appdata_t IN)
            {
                float radius = length(unity_ObjectToWorld._m00_m10_m20) / 2;
                float2 centre = unity_ObjectToWorld._m03_m13;
                // Room for the drift, and for the picture bending a little ahead of the first arcs.
                IN.vertex.xy *= 1 + DRIFT + 0.35 / max(radius, 0.001);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at.xy = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                OUT.at.z = radius;
                OUT.screen.xy = OnScreen(centre);
                OUT.screen.zw = OnScreen(centre + 1) - OUT.screen.xy;
                return OUT;
            }

            // How far out the i-th arc has got: later ones start later and stop shorter, and all keep drifting.
            float ArcRadius(int i, float seconds, float full)
            {
                float flown = seconds - APART * i;
                float drift = (DRIFT + 0.09 * i) * (1 - exp(-4 * max(0, flown - GROWS)));
                return full * (1 - 0.21 * i) * saturate(flown / GROWS) * (1 + drift);
            }

            // How far the picture is shifted outward at this distance: most just inside each of the first three arcs, less
            // for the later ones, and not at all on the ship.
            float BendAt(float r, float seconds, float full, float age)
            {
                float bend = 0;
                for (int i = 0; i < 3; i++)
                {
                    float at = ArcRadius(i, seconds, full), off = (r - at + 0.12) / 0.24;
                    bend += exp(-off * off) * (1 - 0.25 * i) * step(0.001, at);
                }
                return _Bend * bend * pow(1 - age, 0.7) * smoothstep(0.6, 1.2, r);
            }

            float4 frag(v2f IN) : SV_Target
            {
                float pixel = 1 / _PixelsPerUnit;
                float2 p = (floor(IN.at.xy / pixel) + 0.5) * pixel;
                float r = length(p), turn = atan2(p.y, p.x) / UNITY_TWO_PI + 0.5;

                float seconds = GROWS * _Grown + FADES * _Faded;
                float age = saturate(seconds / (GROWS + FADES)); // 0 to 1
                float full = IN.at.z / max(_Grown, 0.01);

                // The direction this pixel lies in: where its arcs have their middle, and how wide they are.
                float directions = 5 + floor(_Seed * 1.99), lane = (turn + _Seed) * directions;
                float k = fmod(floor(lane), directions), own = _Seed * 100;
                float middle = 0.5 + 0.22 * (hash21(float2(k, own)) - 0.5);
                float halfWidth = lerp(0.26, 0.42, hash21(float2(k, own + 9)));
                float along = abs(frac(lane) - middle) / halfWidth;
                // 1 in an arc's middle, 0 at its ends and between the directions.
                float body = sqrt(saturate(1 - along * along));
                // The voice shakes: each direction's arcs jump back a little, 24 times a second.
                float shake = 1 - 0.02 * hash21(float2(k, own + 20 + floor(seconds * 24)));

                float glow = 0;
                for (int i = 0; i < ARCS; i++)
                {
                    float at = ArcRadius(i, seconds, full) * shake;
                    float thickness = pixel * lerp(0.35, 1.9 - 0.35 * i, body);
                    float arc = 1 - smoothstep(thickness - 0.3 * pixel, thickness + 0.3 * pixel, abs(r - at));
                    glow = max(glow, arc * (1 - 0.17 * i) * (0.45 + 0.55 * body));
                }
                glow *= step(along, 1) * pow(1 - age, 0.8) * smoothstep(0.45, 0.65, r);

                float3 rgb = lerp(_DeepColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                float cover = saturate(glow * 1.5);
                rgb *= cover;

                float away = length(IN.at.xy), bend = BendAt(away, seconds, full, age);
                if (bend < 0.004)
                    return float4(rgb, cover);
                float2 shifted = IN.at.xy * (1 - bend / away);
                return float4(PictureBehind(IN.screen.xy + shifted * IN.screen.zw) * (1 - cover) + rgb, 1);
            }
            ENDCG
        }
    }
}
