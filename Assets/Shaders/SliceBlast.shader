// Circles cut into strips that start out of line, snap together as the blast reaches its full size, and slide apart
// again, going out one by one: Explosive Return, a ship snapping back into place after a phase (user's pick, in violet,
// 2026-12-31). Drawn on the blast's 1-unit circle sprite, which Explosion.cs grows to the blast's reach, so the outer
// circle is the edge of the hitbox. _Seed tilts the strips and moves each one differently. Premultiplied, so it shows on
// light hulls too.
Shader "Custom/SliceBlast"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FaintColor ("Faint Parts", Color) = (0.169, 0.051, 0.302, 1)
        _MainColor ("Main", Color) = (0.62, 0.322, 0.949, 1)
        _HotColor ("Brightest Parts", Color) = (0.941, 0.871, 1, 1)
        _Brightness ("Brightness", Range(0.4, 1.6)) = 1
        _Fades ("Seconds It Fades Over (the prefab's Fade Duration)", Float) = 0.7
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
            float _Fades;
            float _PixelsPerUnit;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration).
            static const float GROWS = 0.2;
            // How far the circles still drift while they fade, as a share of the radius.
            static const float DRIFT = 0.04;
            static const float CIRCLES = 3;
            // A strip's height, and how far apart the strips start and end, as shares of the full radius.
            static const float STRIP = 0.085, STARTS_APART = 0.75, ENDS_APART = 0.24;
            // Room for strips out of line, against the full radius.
            static const float ROOM = 1.4;

            v2f vert(appdata_t IN)
            {
                float radius = length(unity_ObjectToWorld._m00_m10_m20) / 2;
                // As large as the full blast from the start: the strips start farther out than the circles.
                IN.vertex.xy *= ROOM / max(_Grown, 0.01);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at.xy = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                OUT.at.z = radius;
                return OUT;
            }

            float Hash(float p)
            {
                p = frac(p * 0.1031);
                p *= p + 33.33;
                p *= p + p;
                return frac(p);
            }

            float2 Turned(float2 p, float angle)
            {
                float s, c;
                sincos(angle, s, c);
                return float2(c * p.x - s * p.y, s * p.x + c * p.y);
            }

            // 1 on a line, given the distance to its middle and half its width, both in pixels.
            float Line(float away, float halfWidth) { return 1 - smoothstep(halfWidth - 0.3, halfWidth + 0.3, abs(away)); }

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = (floor(IN.at.xy * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float fading = _Fades * _Faded, seconds = GROWS * _Grown + fading;
                float age = saturate(seconds / (GROWS + _Fades)); // 0 to 1
                float full = IN.at.z / max(_Grown, 0.01);
                float front = max(IN.at.z * (1 + DRIFT * (1 - exp(-6 * fading))), 0.05);

                p = Turned(p, (_Seed - 0.5) * 1.1);
                float strip = floor(p.y / (full * STRIP) + 0.5 * _Seed);
                float life = Hash(strip + 11 + _Seed * 31);
                float apart = STARTS_APART * pow(max(0, 1 - seconds / GROWS), 1.5)
                            + ENDS_APART * saturate((seconds - GROWS) / 0.5);
                p.x -= (Hash(strip + 40 + _Seed * 77) - 0.5) * full * apart;
                float r = length(p);

                // A faint fill, so the strips show as strips.
                float glow = step(r, front) * 0.1 * smoothstep(0.35, 1, r / front) * (0.4 + life);
                for (float i = 0; i < CIRCLES; i++)
                {
                    float radius = front * (1 - 0.17 * i - 0.1 * i * (1 - age));
                    glow = max(glow, Line((r - radius) * _PixelsPerUnit, i < 1 ? 0.95 : 0.5) * (1 - 0.3 * i));
                }
                glow *= step(age, 0.45 + 0.6 * life) * pow(1 - age, 0.8);

                float strength = saturate(glow * _Brightness);
                float3 rgb = lerp(_FaintColor.rgb, _MainColor.rgb, saturate(strength * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(strength * 2 - 1), 2.5));
                float cover = saturate(1.5 * glow) * step(0.03, glow);
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
