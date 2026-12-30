// The sign that a hit was blocked: a thin wall of light snaps open across the shot's way, brightest in the middle, with a
// shorter one ahead of it that drifts off (user, 2026-12-30: the rounder, thicker one before it looked cartoony). Drawn
// around the point that was hit; BlockedHitLook.cs turns it to face out of the ship (_Toward) and plays it (_Seconds,
// _Age). Premultiplied, so it shows on light hulls too.
Shader "Custom/BlockSign"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FaintColor ("Faint Parts", Color) = (0.26, 0.05, 0.42, 1)
        _MainColor ("Main", Color) = (0.85, 0.42, 1, 1)
        _HotColor ("Brightest Parts", Color) = (1, 0.93, 1, 1)
        _Brightness ("Brightness", Range(0.4, 1.6)) = 1
        _Size ("Size", Range(0.5, 1.2)) = 1
        _Bow ("Bow (0 = straight)", Range(0, 1.5)) = 0.55
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 50
        [PerRendererData] _Toward ("Out Of The Ship (world direction)", Vector) = (0, 1, 0, 0)
        [PerRendererData] _Seconds ("Seconds Since The Hit", Float) = 0.1
        [PerRendererData] _Age ("How Far Gone (0 to 1)", Float) = 0.2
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
                float2 at     : TEXCOORD0; // world units from the point that was hit
            };

            fixed4 _FaintColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Brightness;
            float _Size;
            float _PixelsPerUnit;
            float _Bow;
            float4 _Toward;
            float _Seconds;
            float _Age;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.at = mul((float2x2)unity_ObjectToWorld, IN.vertex.xy);
                return OUT;
            }

            // 1 on a line, given the distance to its middle in world units and half its width in pixels.
            float Line(float away, float halfWidth)
            {
                return 1 - smoothstep(halfWidth - 0.3, halfWidth + 0.3, abs(away) * _PixelsPerUnit);
            }

            // The wall (0) or the one ahead of it (1), at size 1 with +y out of the ship: it opens from the middle at once,
            // then drifts outward and spreads a little while it fades.
            float Wall(float2 p, float ahead)
            {
                float halfLength = (0.44 - 0.17 * ahead) * (1 - exp(-24 * _Seconds)) * (1 + 0.25 * _Age);
                float height = 0.06 + 0.07 * ahead + (0.02 + 0.1 * ahead) * (1 - exp(-5 * _Seconds));
                float along = saturate(abs(p.x) / max(halfLength, 0.0001)); // 0 in the middle, 1 at its ends
                float away = p.y + _Bow * p.x * p.x - height;
                return Line(away, lerp(1.4, 0.6, along)) * (1 - along * along) * (1.6 - 0.8 * ahead);
            }

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = (floor(IN.at * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                // Turned so that +y points out of the ship, at size 1.
                p = float2(dot(p, float2(_Toward.y, -_Toward.x)), dot(p, _Toward.xy)) / _Size;

                float glow = max(Wall(p, 0), Wall(p, 1));
                glow *= pow(saturate(1 - _Age), 0.8) * _Brightness;

                float3 rgb = lerp(_FaintColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                float cover = saturate(1.6 * glow) * step(0.04, glow);
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
