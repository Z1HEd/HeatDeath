// Ball Lightning's orb on a 1-unit circle sprite. Its strike reach is half the sprite's size minus _Margin, so the
// sprite's scale is the only size: BallLightningOrb sets it from the weapon, and scaling the prefab previews another
// reach. In world units, so the parts keep their size whatever the reach:
// - electric tongues flickering outward from the centre, like the EMP's tongues turned outward;
// - jagged lightning bolts from the centre to the edge of the reach, kinked like the Tesla's own bolts, flickering on
//   and off; and small shocks that stop short of the edge;
// - a soft glow along the edge of the reach, brighter and dimmer along the ring, fading gradually inward. Its strength
//   wavers over time in an uneven, noisy way.
// Every random choice mixes in _Seed, which each orb sets to its own value, so orbs never flicker in step.
// Additive; colours come from the material (the strike bolts use the same ones). SpriteRenderer alpha fades it.
Shader "Custom/BallLightning"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Margin ("Sprite Beyond The Reach (world units)", Float) = 0.1
        [PerRendererData] _Seed ("Random Seed (set by each orb)", Float) = 0
        [HDR] _CoreColor ("Core", Color) = (0.9, 0.97, 1, 1)
        _GlowColor ("Glow (alpha = strength)", Color) = (0.3, 0.75, 1, 0.9)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50

        [Header(Centre Tongues)]
        _Tongues ("Tongues Around The Centre", Float) = 12
        _TongueCoverage ("Share Of Tongues Lit", Range(0, 1)) = 0.6
        _TongueRoot ("Where They Start (world units from the centre)", Float) = 0.03
        _TongueMinHeight ("Shortest Tongue (world units)", Float) = 0.1
        _TongueMaxHeight ("Longest Tongue (world units)", Float) = 0.32
        _TongueWidth ("Tongue Width At Its Root (world units)", Float) = 0.016
        _TongueGlowWidth ("Tongue Glow Width (world units)", Float) = 0.04
        _TongueKinks ("Tongue Kinks Per World Unit", Float) = 40
        _TongueWobble ("Tongue Zigzag At The Tip (world units)", Float) = 0.025
        _TongueJitter ("Seconds Between Tongue Shapes", Float) = 0.04

        [Header(Bolts)]
        _Bolts ("Bolt Slots", Float) = 2
        _BoltChance ("Share Of Time Each Slot Is Lit", Range(0, 1)) = 0.55
        _BoltWidth ("Core Width (world units)", Float) = 0.02
        _BoltGlow ("Glow Width (world units)", Float) = 0.07
        _Amplitude ("Kink Size (world units)", Float) = 0.12
        _Frequency ("Kinks Per World Unit", Float) = 6
        _Taper ("Straight Ends (world units)", Float) = 0.08
        _BoltJitter ("Seconds Between Bolt Shapes", Float) = 0.04
        _BoltWander ("Seconds Before A Bolt Moves", Float) = 0.25
        _Shocks ("Small Shock Slots", Float) = 5
        _ShockChance ("Share Of Time Each Shock Is Lit", Range(0, 1)) = 0.5
        _ShockMin ("Shortest Shock (share of the reach)", Range(0, 1)) = 0.2
        _ShockMax ("Longest Shock (share of the reach)", Range(0, 1)) = 0.55
        _ShockWidth ("Shock Core Width (world units)", Float) = 0.012
        _ShockGlow ("Shock Glow Width (world units)", Float) = 0.04
        _ShockInterval ("Seconds Each Shock Lasts", Float) = 0.07

        [Header(Rim)]
        _RimDepth ("Rim Glow Fade Inward (world units)", Float) = 0.45
        _RimSoftness ("Rim Outer Edge Softness (world units)", Float) = 0.06
        _RimStrength ("Rim Glow Strength", Range(0, 1)) = 0.3
        _RimVariation ("Brighter And Dimmer Along The Ring", Range(0, 1)) = 0.7
        _RimDrift ("Drift Speed Along The Ring", Float) = 0.5
        _GlowNoise ("How Much The Glow Wavers Over Time", Range(0, 1)) = 0.35
        _GlowNoiseSpeed ("How Fast The Glow Wavers", Float) = 1.5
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
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "LightningCommon.cginc"
            #include "Noise2D.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; };
            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 p      : TEXCOORD0; // world units from the centre
                float  reach  : TEXCOORD1; // world units: the strike reach
            };

            float _Margin;
            float _Seed;
            fixed4 _CoreColor;
            fixed4 _GlowColor;
            float _Tongues;
            float _TongueRoot;
            float _TongueCoverage;
            float _TongueMinHeight;
            float _TongueMaxHeight;
            float _TongueWidth;
            float _TongueGlowWidth;
            float _TongueKinks;
            float _TongueWobble;
            float _TongueJitter;
            float _Bolts;
            float _BoltChance;
            float _BoltWidth;
            float _BoltGlow;
            float _BoltJitter;
            float _BoltWander;
            float _Shocks;
            float _ShockChance;
            float _ShockMin;
            float _ShockMax;
            float _ShockWidth;
            float _ShockGlow;
            float _ShockInterval;
            float _RimDepth;
            float _RimSoftness;
            float _RimStrength;
            float _RimVariation;
            float _RimDrift;
            float _GlowNoise;
            float _GlowNoiseSpeed;

            v2f vert(appdata_t IN)
            {
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.p = IN.vertex.xy * scale;
                OUT.reach = max(scale * 0.5 - _Margin, 0.01);
                return OUT;
            }

            // One layer of tongues radiating from the centre: x = core, y = glow. Each spoke has a tongue rooted near the
            // centre that reaches outward, narrows toward its tip, and zigzags more the further out it gets; each
            // re-rolls on its own clock, so the centre flickers instead of changing all at once. The EMP's tongues,
            // turned outward.
            float2 tongues(float around, float r, float count, float heightScale, float layerSeed)
            {
                float position = around * count;
                float cell = floor(position);
                layerSeed += _Seed * 7.13;

                float clock = _Time.y / max(_TongueJitter, 1e-3) + hash11(cell + layerSeed);
                float id = cell + layerSeed + fmod(floor(clock / 2), 97) * 13.7;
                float shapeId = id + fmod(floor(clock), 97) * 7.3;

                float exists = step(hash11(id + 23.9), _TongueCoverage);
                float tall = hash11(id + 5.1);
                float height = lerp(_TongueMinHeight, _TongueMaxHeight, tall * tall) * heightScale;

                float out_ = r - _TongueRoot;
                // Sideways from the spoke's line, in world units at this distance from the centre.
                float spokeWidth = UNITY_TWO_PI * max(r, 1e-3) / count;
                float across = (position - cell - 0.5 - (hash11(id + 11.3) - 0.5) * 0.5) * spokeWidth;
                float alongTongue = saturate(out_ / max(height, 1e-4));
                float zigzag = boltNoise(out_ * _TongueKinks, shapeId) * _TongueWobble * alongTongue;
                float narrowing = 1 - alongTongue;

                float2 lit = strand(abs(across - zigzag), _TongueWidth * narrowing, _TongueGlowWidth * narrowing)
                           * step(0, out_) * step(out_, height);
                return lit * exists;
            }

            // A jagged bolt from the centre to a spot on the edge: x = core, y = glow. The spot moves every wander
            // interval; the kinks re-roll every jitter interval, each bolt on its own clocks.
            float2 bolt(float2 p, float index, float reach)
            {
                index += _Seed * 7.13;
                float wanderClock = _Time.y / max(_BoltWander, 1e-3) + hash11(index * 3.1) * 5;
                float spot = fmod(floor(wanderClock), 97) * 5.7 + index * 23.9;
                float angle = (index + hash11(spot)) / max(_Bolts, 1) * UNITY_TWO_PI;
                float2 along = float2(cos(angle), sin(angle));
                float2 across = float2(-along.y, along.x);

                float jitterClock = _Time.y / max(_BoltJitter, 1e-3) + hash11(index * 7.7) * 3;
                float shape = fmod(floor(jitterClock), 97) * 3.3 + index * 41.3;
                // Lit for some wander intervals and dark for others, so the number of bolts keeps changing.
                float lit = step(hash11(spot + 11.3), _BoltChance);
                float t = dot(p, along) - _TongueRoot;
                float d = strandDistance(t, dot(p, across), reach - _TongueRoot, shape);
                return strand(d, _BoltWidth, _BoltGlow) * lit;
            }

            // A small shock from the centre that stops short of the edge, flickering on and off.
            float2 shock(float2 p, float index, float reach)
            {
                index += _Seed * 7.13;
                float clock = _Time.y / max(_ShockInterval, 1e-3) + hash11(index * 5.9) * 6;
                float seed = fmod(floor(clock), 97) * 6.1 + index * 31.7;
                float lit = step(hash11(seed + 2.9), _ShockChance);
                float angle = hash11(seed) * UNITY_TWO_PI;
                float len = reach * lerp(_ShockMin, _ShockMax, hash11(seed + 5.3));
                float2 along = float2(cos(angle), sin(angle));
                float2 across = float2(-along.y, along.x);
                float d = strandDistance(dot(p, along) - _TongueRoot, dot(p, across), len, seed + 0.7);
                return strand(d, _ShockWidth, _ShockGlow) * lit;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.p;
                if (_PixelsPerUnit > 0)
                    p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                float reach = IN.reach;
                float r = length(p);
                float angle = atan2(p.y, p.x);
                float inside = 1 - smoothstep(reach - 0.01, reach, r);

                // The centre: tongues radiating outward, in a main layer and a denser, shorter one.
                float around = (angle + UNITY_PI) / UNITY_TWO_PI;
                float2 mainLayer = tongues(around, r, max(floor(_Tongues), 3), 1, 3.1);
                float2 denseLayer = tongues(around, r, max(floor(_Tongues * 1.7), 3), 0.6, 61.7);
                float tongueCore = max(mainLayer.x, denseLayer.x);
                float tongueGlow = saturate(mainLayer.y + denseLayer.y);

                float boltCore = 0;
                float boltGlow = 0;
                int bolts = (int)max(_Bolts, 1);
                for (int i = 0; i < bolts; i++)
                {
                    float2 lit = bolt(p, i, reach) * inside;
                    boltCore = max(boltCore, lit.x);
                    boltGlow += lit.y;
                }
                int shocks = (int)max(_Shocks, 0);
                for (int k = 0; k < shocks; k++)
                {
                    float2 lit = shock(p, k, reach);
                    boltCore = max(boltCore, lit.x * 0.8);
                    boltGlow += lit.y * 0.7;
                }

                // The rim: brightest at the edge of the reach with a soft outer edge, fading gradually inward. Its
                // brightness rises and falls along the ring in smooth, drifting stretches: whole-number waves around the
                // circle, so they meet without a seam.
                float outerEdge = 1 - smoothstep(reach - _RimSoftness, reach + _RimSoftness * 0.5, r);
                float inward = max(reach - r, 0);
                float rim = exp(-inward / max(_RimDepth * 0.4, 1e-3)) * outerEdge;
                float drift = _Time.y * _RimDrift + _Seed * 3.7;
                float alongRing = 0.5 + 0.3 * sin(angle * 3 + drift) + 0.2 * sin(angle * 5 - drift * 1.7 + 1.3);
                rim *= lerp(1, saturate(alongRing), _RimVariation);
                // Its strength wavers over time: two layers of smooth noise, so it never repeats evenly like a sine.
                float waverTime = _Time.y * _GlowNoiseSpeed + _Seed * 11.3;
                float waver = valueNoise2(float2(waverTime, 3.1)) * 0.65
                            + valueNoise2(float2(waverTime * 2.7, 17.3)) * 0.35;
                rim *= 1 - _GlowNoise * waver;

                float3 rgb = _CoreColor.rgb * max(tongueCore, boltCore)
                           + _GlowColor.rgb * _GlowColor.a * (tongueGlow + saturate(boltGlow) * 0.8)
                           + _GlowColor.rgb * rim * _RimStrength;
                return fixed4(rgb * IN.color.a, 1);
            }
            ENDCG
        }
    }
}
