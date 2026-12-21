// Void Beam: a hollow beam, like a rift (user's pick, 2026-12-21: round 3's mix A in previews/void-beam-3.png). A
// pitch-black core with star streaks rushing out through it, as if the beam opened onto other space, inside a thin rim
// whose edges step out or in a pixel on a few short runs, crawling out and reshaping, with embers drifting off them. The burns'
// pulses run out along the rim (as LaserBeam's: one passing each point per burn) and widen its glow; the rim throbs.
// Premultiplied, so the core hides what's under it. Sizes come from the sprite's scale: LaserProjectile draws the
// sprite _Margin wider on each side than the beam, for the glow and embers. Rim colour and fade come from
// SpriteRenderer.color.
Shader "Custom/VoidBeam"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Margin ("Room Past The Beam For Glow And Embers (world units, each side)", Float) = 0.1
        _CapLength ("Parabolic Start Length (world units)", Float) = 0.5
        _PixelsPerUnit ("Pixels Per Unit", Float) = 50
        _PulseSpeed ("Pulse Speed (world units per second)", Float) = 12
        _PulseSpacing ("Pulse Spacing (world units)", Float) = 2.4
        _PulseLength ("Pulse Length (world units)", Float) = 0.6
        _Throb ("Rim Throb", Float) = 0.25
        _ThrobRate ("Throbs per second", Float) = 2.5
        _GlowStrength ("Glow Past The Rim", Float) = 0.28
        _EdgeSteps ("Share Of Edge Runs Stepped Out Or In", Range(0, 1)) = 0.2
        _EdgeRun ("Edge Run Length (pixels)", Float) = 8
        _EdgeCrawl ("Edge Crawl Speed (world units per second)", Float) = 3
        _EdgeChange ("Edge Reshapes Per Second (each run at its own moment)", Float) = 3
        _StreakSpeed ("Streak Speed (world units per second)", Float) = 8
        _StreakCell ("Streak Cell Length (world units)", Float) = 0.35
        _StreakShare ("Share Of Cells With A Streak", Range(0, 1)) = 0.6
        _EmberShare ("Share Of Rows Throwing An Ember", Range(0, 0.2)) = 0.03
        _EmberLife ("Ember Life (seconds)", Float) = 0.4
        _EmberReach ("Ember Reach (pixels)", Float) = 4.5
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            // The beam's size comes from unity_ObjectToWorld, which batching would replace (see LaserBeam).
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

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 vertex    : SV_POSITION;
                fixed4 color     : COLOR;
                float2 beam      : TEXCOORD0; // x = across, y = along from the start, world units
                float  halfWidth : TEXCOORD1; // the beam's, without the margins
            };

            float _Margin;
            float _CapLength;
            float _PixelsPerUnit;
            float _PulseSpeed;
            float _PulseSpacing;
            float _PulseLength;
            float _Throb;
            float _ThrobRate;
            float _GlowStrength;
            float _EdgeSteps;
            float _EdgeRun;
            float _EdgeCrawl;
            float _EdgeChange;
            float _StreakSpeed;
            float _StreakCell;
            float _StreakShare;
            float _EmberShare;
            float _EmberLife;
            float _EmberReach;

            // Sine-free hash (as LightningCommon's), 0 to 1. Counts that grow with time are wrapped first (Wrap),
            // so its inputs stay small enough for float precision in a long run.
            float Hash(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float Wrap(float count)
            {
                return fmod(count, 997);
            }

            v2f vert(appdata_t IN)
            {
                float width = length(unity_ObjectToWorld._m00_m10_m20);
                float beamLength = length(unity_ObjectToWorld._m01_m11_m21);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.beam = float2(IN.vertex.x * width, (IN.vertex.y + 0.5) * beamLength);
                OUT.halfWidth = max(width * 0.5 - _Margin, 0);
                return OUT;
            }

            // A star streak in this pixel of the core, if any: streaks run out along the beam, a bright head and a
            // fading tail, a few pixels long, white to lavender.
            float3 Streak(float2 p, float ppu)
            {
                float column = floor(p.x * ppu);
                float s = p.y - _Time.y * _StreakSpeed;
                float cell = floor(s / _StreakCell);
                float id = Wrap(cell) * 3.7 + column * 41.3;
                if (Hash(id + 7) >= _StreakShare)
                    return 0;
                float start = (cell + Hash(id + 8) * 0.4) * _StreakCell;
                float streakLength = (4 + Hash(id + 9) * 8) / ppu;
                float along = (s - start) / streakLength;
                if (along < 0 || along >= 1)
                    return 0;
                float bright = (0.45 + 0.55 * Hash(id + 10)) * pow(along, 1.3);
                float tint = Hash(id + 11);
                return bright * float3(0.8 + 0.2 * tint, 0.55 + 0.4 * tint, 1);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float ppu = max(_PixelsPerUnit, 1);
                float2 p = (floor(IN.beam * ppu) + 0.5) / ppu;
                if (p.y <= 0)
                    return 0;
                float t = _Time.y;

                // A burn's pulse running out along the beam: 1 at its middle, 0 beyond _PulseLength / 2 of it.
                float fromBand = abs(frac((p.y - t * _PulseSpeed) / max(_PulseSpacing, 1e-4)) - 0.5) * _PulseSpacing;
                float band = saturate(1 - fromBand * 2 / max(_PulseLength, 1e-4));
                band *= band;
                float throb = 1 + _Throb * sin(t * _ThrobRate * 6.2832);

                // In pixels: half the beam's width (a parabola over the start), and how far this pixel is from its middle.
                float halfPx = IN.halfWidth * ppu * sqrt(saturate(p.y / max(_CapLength, 1e-4)));
                float dist = abs(p.x) * ppu;
                float side = p.x > 0 ? 1 : 0;

                // The torn edge: on a share of the runs, each side steps a pixel out or in. The runs crawl out along
                // the beam, and each picks its step anew _EdgeChange times a second, at its own moment, so the edge
                // keeps changing shape (user, 2026-12-21: "make those edges also move and deform").
                float run = floor((p.y - t * _EdgeCrawl) * ppu / max(_EdgeRun, 1));
                float shape = floor(t * _EdgeChange + Hash(Wrap(run) * 2.3 + side * 19.9 + 62));
                float roll = Hash(Wrap(run) * 1.7 + side * 57.3 + Wrap(shape) * 11.9 + 3.1);
                if (halfPx > 2)
                    halfPx += roll > 1 - _EdgeSteps * 0.5 ? 1 : roll < _EdgeSteps * 0.5 ? -1 : 0;

                float3 rim = IN.color.rgb;
                float3 rgb = 0;
                float alpha = 0;
                if (dist < halfPx - 1)
                {
                    rgb = Streak(p, ppu);
                    alpha = 1;
                }
                else if (dist < halfPx)
                {
                    rgb = saturate(rim * (0.75 + 0.25 * throb) * (1 + 1.2 * band) + 0.5 * band);
                    alpha = 1;
                }
                else if (dist < halfPx + 1 + band)
                    rgb = rim * _GlowStrength * (1 + band);

                // Embers: now and then a row throws a pixel off the edge, which drifts out and fades.
                if (dist >= halfPx && dist < halfPx + _EmberReach + 0.5)
                {
                    float row = floor(p.y * ppu);
                    float phase = t + Hash(Wrap(row) * 1.3 + side * 91.7 + 32) * _EmberLife;
                    float life = floor(phase / max(_EmberLife, 1e-3));
                    if (Hash(Wrap(row) * 2.9 + side * 13.1 + Wrap(life) * 7.7 + 33) < _EmberShare)
                    {
                        float age = frac(phase / max(_EmberLife, 1e-3));
                        if (abs(dist - (halfPx + age * _EmberReach)) < 0.5)
                            rgb += (rim + 0.2) * (1 - age) * 0.9;
                    }
                }

                float fade = IN.color.a;
                return fixed4(rgb * fade, alpha * fade);
            }
            ENDCG
        }
    }
}
