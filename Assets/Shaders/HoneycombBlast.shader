// A honeycomb of light laid over space as a thin circle runs outward; its cells go out one by one behind the circle, the
// middle first: Shield Burst's blast, and Shield Bomb's (user's pick, 2026-12-30). Drawn on the blast's 1-unit circle
// sprite, which Explosion.cs grows to the blast's reach, so the circle is the edge of the hitbox. The cells lie on one
// grid in the world, so two blasts at one spot (Shield Bomb sets off Shield Burst) share their lines instead of crossing
// them. _Seed picks which cells go out first. Premultiplied, so it shows on light hulls too.
Shader "Custom/HoneycombBlast"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FaintColor ("Faint Parts", Color) = (0.05, 0.17, 0.36, 1)
        _MainColor ("Main", Color) = (0.33, 0.68, 1, 1)
        _HotColor ("Brightest Parts", Color) = (0.92, 0.98, 1, 1)
        _Brightness ("Brightness", Range(0.4, 1.6)) = 1.2
        _CellSize ("Cell Width In A Blast 6 Across (world units)", Range(0.3, 1)) = 0.5
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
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
            // Reads its place and scale from unity_ObjectToWorld, which batching replaces with identity.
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
            #include "UnityCG.cginc"

            struct appdata_t { float4 vertex : POSITION; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float3 at     : TEXCOORD0; // xy: world units from the centre; z: the hitbox's radius now
            };

            fixed4 _FaintColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Brightness;
            float _CellSize;
            float _PixelsPerUnit;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on its prefab).
            static const float GROWS = 0.2, FADES = 0.45;
            // How far the circle still drifts while it fades, as a share of the radius.
            static const float DRIFT = 0.04;
            // How far the cells spread apart over time.
            static const float SPREAD = 0.1;
            // The second line inside some cells, this far from their sides in world units.
            static const float INNER_LINE = 0.09;
            // One repeat of the grid, with cells 1 wide. It holds two cells.
            static const float2 REPEAT = float2(1, 1.7320508);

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

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // The middle of the cell a point is in, with cells 1 wide.
            float2 CellMiddle(float2 p)
            {
                float2 a = REPEAT * (floor(p / REPEAT) + 0.5);
                float2 b = REPEAT * floor(p / REPEAT + 0.5);
                return dot(p - a, p - a) < dot(p - b, p - b) ? a : b;
            }

            // How far a point is from its cell's nearest side, given its offset from the cell's middle.
            float ToSide(float2 offset)
            {
                offset = abs(offset);
                return 0.5 - max(dot(offset, float2(0.5, 0.8660254)), offset.x);
            }

            // 1 on a line, given the distance to its middle and half its width, both in pixels.
            float Line(float away, float halfWidth) { return 1 - smoothstep(halfWidth - 0.3, halfWidth + 0.3, abs(away)); }

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = (floor(IN.at.xy * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float fading = FADES * _Faded, seconds = GROWS * _Grown + fading;
                float age = saturate(seconds / (GROWS + FADES)); // 0 to 1
                float reach = IN.at.z / max(_Grown, 0.01);       // the blast's radius once it has grown
                float front = IN.at.z * (1 + DRIFT * (1 - exp(-6 * fading)));

                float glow = Line((length(p) - front) * _PixelsPerUnit + 0.8, 0.8);
                if (length(p) <= front)
                {
                    // Bigger blasts have bigger cells, though not as much bigger. The grid spreads from the blast's centre.
                    float cell = _CellSize * sqrt(reach / 3), spread = 1 + SPREAD * (1 - exp(-3 * seconds));
                    float2 centre = unity_ObjectToWorld._m03_m13, onGrid = (p / spread + centre) / cell;
                    float2 middle = CellMiddle(onGrid);
                    float side = ToSide(onGrid - middle) * cell * spread * _PixelsPerUnit;
                    // Whole numbers, so every pixel of a cell gets the same.
                    float life = Hash(round(middle / REPEAT * 2) + _Seed * 40);

                    // How long ago the circle passed the cell's middle, as a share of the way it runs.
                    float passed = (front - length((middle * cell - centre) * spread)) / reach;
                    float left = saturate(1.25 - passed * (1.1 + 1.5 * life) - 1.1 * age * age * (0.4 + 1.1 * life));
                    float sides = Line(side, 0.62);
                    float inner = Line(side - INNER_LINE * _PixelsPerUnit, 0.4) * 0.35 * step(0.6, life);
                    glow = max(glow, max(max(sides, inner), 0.15 * left) * smoothstep(0, 0.45, left) * 1.1);
                }
                glow *= pow(1 - age, 0.8) * _Brightness;

                float3 rgb = lerp(_FaintColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                float cover = saturate(1.5 * glow) * step(0.03, glow);
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
