// Three thin octagon walls growing out of the ship and turning against each other as they fade: Blowback's blast, which
// pushes without damage (user's pick, in copper, 2026-12-30). Drawn on the blast's 1-unit circle sprite, which
// Explosion.cs grows to the blast's reach; the outer wall's corners touch the edge of the hitbox. _Seed turns every blast
// differently. Premultiplied, so it shows on light hulls too.
Shader "Custom/OctagonBlast"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FaintColor ("Faint Parts", Color) = (0.28, 0.1, 0.05, 1)
        _MainColor ("Main", Color) = (0.8, 0.42, 0.26, 1)
        _HotColor ("Brightest Parts", Color) = (1, 0.86, 0.74, 1)
        _Brightness ("Brightness", Range(0.4, 1.6)) = 1
        _Thickness ("Line Thickness", Range(0.6, 2.2)) = 1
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
            float _Thickness;
            float _PixelsPerUnit;
            float _Seed;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on Explosion.prefab).
            static const float GROWS = 0.2, FADES = 0.42;
            // How far the walls still drift while they fade, as a share of the radius.
            static const float DRIFT = 0.04;
            static const float WALLS = 3, SIDES = 8;
            // Each wall is this share of the radius inside the one before.
            static const float STEP_IN = 0.17;
            // Each wall's fainter inner line, this far behind it in world units.
            static const float INNER_LINE = 0.14;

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
                float fading = FADES * _Faded, seconds = GROWS * _Grown + fading;
                float age = saturate(seconds / (GROWS + FADES)); // 0 to 1
                float front = IN.at.z * (1 + DRIFT * (1 - exp(-6 * fading)));

                float glow = 0;
                for (float i = 0; i < WALLS; i++)
                {
                    float direction = i % 2 < 1 ? 1 : -1;
                    float2 q = Turned(p, _Seed * UNITY_TWO_PI + direction * (0.25 + 1.1 * seconds));
                    // The side it's nearest to: the direction that side faces, and how far past it this point is.
                    float facing = (floor(atan2(q.y, q.x) / UNITY_TWO_PI * SIDES) + 0.5) / SIDES * UNITY_TWO_PI;
                    float corner = front * (1 - STEP_IN * i);
                    float past = dot(q, float2(cos(facing), sin(facing))) - corner * cos(UNITY_PI / SIDES);

                    float outer = Line(past * _PixelsPerUnit, 0.65 * _Thickness);
                    float inner = Line((past + INNER_LINE) * _PixelsPerUnit, 0.6 * _Thickness) * 0.4;
                    glow = max(glow, max(outer, inner) * (1 - 0.25 * i));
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
