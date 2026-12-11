// Chain Grappler's chain wound around a ship, drawn by ChainWrap on two 1-unit sprites scaled to fit the loose chain: one
// over the hull (_Front 1: the loops' upper halves) and one under it (_Front 0: their lower halves, which the hull's
// own sprite hides, so the chain goes behind the ship). Each loop crosses the hull on its own line (_StrandData from
// ChainWrap: angle, distance from the hull's centre, and where the line meets the hull's outline on either side).
// _Phase (set per renderer) runs from 0 to 1 over the closing. The loops wind on one after another: each one's
// leading end runs over the hull, wraps under it past the far edge, and comes back underneath. Loose, they reach
// past the outline, bulge apart, and wave. Over the last _SnapShare they snap tight: straight, from outline to
// outline, darker where they bend over the edge. Past 1 it counts close times since the lock: a glint, then they hold.
// Fades with the SpriteRenderer's alpha. Steel, not light: drawn with premultiplied alpha.
Shader "Custom/ChainWrap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [PerRendererData] _Phase ("Phase (0-1 closing; above 1, close times since the lock)", Float) = 2
        [PerRendererData] _Seed ("Seed (the waves' timing)", Float) = 0
        [PerRendererData] _Front ("Front (1: upper halves, over the hull; 0: lower halves, under it)", Float) = 1
        [PerRendererData] _Center ("Hull Centre (world units)", Vector) = (0, 0, 0, 0)
        [PerRendererData] _StrandCount ("Strands", Float) = 0
        _SteelColor ("Steel", Color) = (0.5, 0.53, 0.58, 1)
        _LightColor ("Highlight", Color) = (0.92, 0.95, 1, 1)
        _ShadowColor ("Shadow", Color) = (0.1, 0.11, 0.14, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50

        [Header(Links)]
        _LinkPitch ("Distance Between Links (world units)", Float) = 0.16
        _LinkLength ("Link Length (world units)", Float) = 0.22
        _LinkWidth ("Face-On Link Width (world units)", Float) = 0.14
        _Wire ("Wire Thickness (world units)", Float) = 0.04
        _BarWidth ("Edge-On Link Width (world units)", Float) = 0.06
        _SeamDarkness ("Edge Darkening", Range(0, 1)) = 0.5
        _EdgeShade ("Darkening Where A Tight Loop Bends Over The Hull's Edge", Range(0, 1)) = 0.5

        [Header(Motion)]
        _WindShare ("Share Of The Loose Time Each Loop Takes To Wind On", Range(0.1, 1)) = 0.5
        _SnapShare ("Share Of The Closing Spent Snapping Tight", Range(0.05, 1)) = 0.2
        _Overhang ("How Far Loose Loops Reach Past The Outline (world units)", Float) = 0.2
        _Bulge ("How Far A Loose Loop's Halves Bow Apart (world units)", Float) = 0.15
        _Wobble ("Wave Height On The Loose Loops (world units)", Float) = 0.04
        _WaveLength ("Wave Length (world units)", Float) = 0.6
        _WaveSpeed ("Waves Per Second", Float) = 3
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
            #include "ChainLinks.cginc"

            // Must match ChainWrap.MaxStrands.
            #define MAX_STRANDS 4

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 vertex     : SV_POSITION;
                fixed4 color      : COLOR;
                float2 fromCentre : TEXCOORD0; // world units, in the ship's own axes
            };

            float _Phase;
            float _Seed;
            float _Front;
            float4 _Center;
            float _StrandCount;
            // Per loop: x its angle (radians), y its distance from the centre across its line, z and w where its line
            // meets the outline on either side (world units along it from that point).
            float4 _StrandData[MAX_STRANDS];
            float _EdgeShade;
            float _WindShare;
            float _SnapShare;
            float _Overhang;
            float _Bulge;
            float _Wobble;
            float _WaveLength;
            float _WaveSpeed;

            v2f vert(appdata_t IN)
            {
                float scale = length(unity_ObjectToWorld._m00_m10_m20);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.fromCentre = IN.vertex.xy * scale;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = ChainPixel(IN.fromCentre) - _Center.xy;
                bool front = _Front > 0.5;

                // 1 while loose, falling ever faster to 0 over the snap.
                float snapStart = 1 - _SnapShare;
                float snap = saturate((_Phase - snapStart) / _SnapShare);
                float loose = 1 - snap * snap;
                // The loops wind on one after another; the last is done as the snap starts.
                float windTime = max(snapStart * _WindShare, 1e-3);
                float stagger = _StrandCount > 1 ? (snapStart - windTime) / (_StrandCount - 1) : 0;

                fixed4 result = 0;
                for (int i = 0; i < MAX_STRANDS; i++)
                {
                    if (i >= _StrandCount)
                        break;
                    float4 strand = _StrandData[i];
                    // How much of the loop is laid: 0 to 0.5 over the hull, 0.5 to 1 back underneath.
                    float laid = saturate((_Phase - i * stagger) / windTime);
                    if (laid <= 0)
                        continue;

                    float2 along = float2(cos(strand.x), sin(strand.x));
                    float2 across = float2(-along.y, along.x);
                    float start = strand.z - _Overhang * loose;
                    float end = strand.w + _Overhang * loose;
                    float middle = (start + end) * 0.5;
                    float halfLength = max((end - start) * 0.5, 1e-3);

                    float u = dot(p, along);
                    // -1 at the end it winds from, 1 where it wraps under.
                    float x = (u - middle) / halfLength;
                    if (abs(x) > 1)
                        continue;
                    if (front ? x > -1 + 4 * laid : x < 3 - 4 * laid)
                        continue;

                    // The halves bow apart in the middle and meet where the loop wraps around the edge.
                    float side = front ? 1 : -1;
                    float bow = _Bulge * loose;
                    float slope = -2 * side * bow * x / halfLength;
                    float v = dot(p, across) - strand.y - side * bow * (1 - x * x);
                    // Distance across the curve, not straight across the line, so the halves keep their width.
                    float acrossCurve = v / sqrt(1 + slope * slope);

                    // Links count from the end it winds from: over the hull, then back underneath.
                    float path = front ? u - start : (end - start) + (end - u);
                    // The wave runs along u, which is anchor + side * path: the same wave on both halves.
                    float waveLength = max(_WaveLength, 0.01);
                    float anchor = front ? start : 2 * end - start;
                    float4 wave = float4(_Wobble * loose, side * waveLength,
                        UNITY_TWO_PI * (anchor / waveLength - _Time.y * _WaveSpeed) + i * 2.1 + _Seed * UNITY_TWO_PI, 0);
                    fixed4 steel = ChainAt(path, acrossCurve, _LinkPitch, 0, 1e4, 0, side * along, across, wave);
                    // Tight, it bends over the hull's edge.
                    steel.rgb *= 1 - _EdgeShade * (1 - loose) * smoothstep(0.75, 1, abs(x));

                    // Over the hull, later loops lie on top; underneath, the earlier ones are nearer the hull.
                    if (steel.a > 0 && (front || result.a <= 0))
                        result = steel;
                }

                // A glint as it locks, over a quarter close time.
                float glint = step(1, _Phase) * saturate(1 - max(_Phase - 1, 0) * 4);
                result.rgb = lerp(result.rgb, _LightColor.rgb, glint * 0.5 * result.a);

                float alpha = result.a * saturate(IN.color.a);
                return fixed4(result.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
