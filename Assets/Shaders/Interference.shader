// Cease Fire's wave: a thin line crosses the screen and drags broken lines of static behind it, like the flicker on the
// guns it jams. Where the line has passed, a stray piece still flickers now and then for as long as the guns there are
// jammed (user, 2026-12-31). Drawn on the blast's 1-unit circle sprite, which Explosion.cs grows to the blast's reach, so the line is
// where guns jam now. The ship itself stays clear. _Seed gives every wave its own static. The user picked the look
// (2026-12-31), and a slower wave than the other blasts.
// Premultiplied, so it shows on light hulls too.
Shader "Custom/Interference"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Faint", Color) = (0.2784, 0.0196, 0.0196, 1)
        _MainColor ("Main", Color) = (0.9216, 0.1608, 0.1098, 1)
        _HotColor ("Brightest", Color) = (1, 0.7216, 0.6196, 1)
        _Brightness ("Brightness", Range(0.4, 1.6)) = 1
        _Dense ("Seconds The Static Is Dense Behind The Line", Range(0.03, 0.6)) = 0.12
        _Stray ("Chance Of A Stray Piece While Jammed", Range(0, 0.005)) = 0.0004
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
        [PerRendererData] _Seed ("Random Seed (0 to 1)", Float) = 0
        [PerRendererData] _Grown ("How Far Grown (0 to 1)", Float) = 1
        [PerRendererData] _Faded ("How Far Faded (0 to 1)", Float) = 0
        [PerRendererData] _Grows ("Seconds The Blast Grows", Float) = 0.7
        [PerRendererData] _Fades ("Seconds The Guns Stay Jammed", Float) = 0.5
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

            fixed4 _DeepColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Brightness;
            float _Grows;
            float _Fades;
            float _Dense;
            float _Stray;
            float _PixelsPerUnit;
            float _Seed;
            float _Grown;
            float _Faded;

            v2f vert(appdata_t IN)
            {
                float radius = length(unity_ObjectToWorld._m00_m10_m20) / 2;
                // Room for the line at the edge.
                IN.vertex.xy *= 1 + 0.1 / max(radius, 0.001);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at.xy = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                OUT.at.z = radius;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                float pixel = 1 / _PixelsPerUnit;
                float2 p = (floor(IN.at.xy / pixel) + 0.5) * pixel;
                float r = length(p);

                // The front flies on at the same speed while the blast fades, so it still tells when it passed each place.
                float seconds = _Grows * _Grown + _Fades * _Faded;
                float speed = IN.at.z / max(_Grown, 0.01) / _Grows;
                float behind = speed * seconds - r;
                float front = 1 - smoothstep(0.5 * pixel, 1.1 * pixel, abs(behind));

                // Rows two pixels high, cut into pieces of random length that change 26 times a second: dense right behind
                // the front, then hardly any until the guns here fire again.
                float passed = behind / speed;
                float left = 1 - saturate(passed / _Dense);
                float share = max(0.3 * left * left, passed < _Fades ? _Stray : 0);
                float tick = floor(seconds * 26), row = floor(p.y / (2 * pixel));
                float wide = lerp(0.12, 0.55, hash21(float2(row, tick + _Seed * 50)));
                float cell = floor(p.x / wide + hash21(float2(row + 9, tick)) * 7);
                float on = hash21(float2(cell, row * 1.7 + tick * 3.1 + _Seed * 90)) < share ? 1 : 0;
                on *= step(0, behind) * step(hash21(float2(row, tick * 1.3)), 0.6);
                float bits = on * (0.3 + 0.55 * left * hash21(float2(cell + 3, row)));

                float glow = max(front * 0.9, bits) * smoothstep(0.35, 0.9, r) * lerp(1, 0.55, saturate(r / 14));
                float cover = saturate(1.5 * glow) * step(0.03, glow);
                glow = saturate(glow * _Brightness);
                float3 rgb = lerp(_DeepColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
