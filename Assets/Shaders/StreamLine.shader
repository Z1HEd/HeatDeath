// A stream of glowing threads on a LinkLine: it strikes from a ship into the one its blast hit, drains into it from the
// hull on, and a small flash shows where it lands (Payback; user, 2026-12-30: "streams look good", "small flash is
// good"). LinkLine sets the line's length, width, direction, how long ago it landed, how far it's drawn past the ship it
// hits (room for the flash), and a seed, so every stream has threads of its own.
// Premultiplied, so it shows on light hulls too.
Shader "Custom/StreamLine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture (unused)", 2D) = "white" {}
        [PerRendererData] _Length ("Length (world units)", Float) = 1
        [PerRendererData] _Width ("Width (world units)", Float) = 1
        [PerRendererData] _Direction ("Direction (tail to head)", Vector) = (0, 1, 0, 0)
        [PerRendererData] _Landed ("Since It Landed (0 to 1)", Float) = 0
        [PerRendererData] _Past ("Drawn Past Its Head (world units)", Float) = 0
        [PerRendererData] _Seed ("Seed", Float) = 0
        _FaintColor ("Faint Parts", Color) = (0.32, 0.17, 0.02, 1)
        _MainColor ("Main", Color) = (0.96, 0.7, 0.2, 1)
        _HotColor ("Brightest Parts", Color) = (1, 0.97, 0.8, 1)
        _Start ("Start (world units from the ship's centre)", Float) = 0.45
        _Thickness ("Thickness", Range(0.05, 1)) = 0.32
        _Flash ("Flash Strength", Range(0, 3)) = 1.7
        _FlashSize ("Flash Size (world units)", Range(0.05, 0.5)) = 0.245
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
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
            #include "Noise2D.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv     : TEXCOORD0; // x: from the line's tail to its end; y: across it
            };

            float _Length;
            float _Width;
            float4 _Direction;
            float _Landed;
            float _Past;
            float _Seed;
            fixed4 _FaintColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Start;
            float _Thickness;
            float _Flash;
            float _FlashSize;
            float _PixelsPerUnit;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.uv = IN.texcoord;
                return OUT;
            }

            float4 frag(v2f IN) : SV_Target
            {
                // World units from the line's head, which is the ship it hits once it has landed, in upright pixels.
                float2 forward = _Direction.xy, side = float2(-forward.y, forward.x);
                float2 p = forward * ((IN.uv.x - 1) * _Length + _Past) + side * ((IN.uv.y - 0.5) * _Width);
                p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                float reach = _Length - _Past, x = reach + dot(p, forward), y = dot(p, side); // x: from the line's tail
                float along = (x - _Start) / max(reach - _Start, 0.1); // 0 at the hull, 1 at the head
                float glow = 0;
                if (along > 0 && along < 1)
                {
                    // Thickest in the middle, thin at both ends.
                    float thick = 0.04 + _Thickness * pow(along, 0.55) * pow(1 - along, 0.75), across = y / thick;
                    // Long threads in two sizes, running toward the head.
                    float seed = _Seed * 150, flow = 1.2 * _Landed;
                    float threads = 0.5 * valueNoise2(float2(across * 2.6 + seed, x * 0.7 - flow + 40))
                                  + 0.5 * valueNoise2(float2(across * 6 + seed + 31, x * 1.1 - 1.5 * flow + 80));
                    // It drains into the ship it hits: nothing is left before `drained`, thread by thread.
                    float drained = 1.25 * saturate(1.1 * _Landed + 0.12) - 0.25;
                    glow = saturate(1 - across * across) * (0.08 + 6 * threads * threads * threads) * (0.45 + 0.75 * along)
                         * smoothstep(drained, drained + 0.3, along + 0.25 * (threads - 0.5));
                }
                // The flash where it lands.
                if (_Landed > 0)
                    glow = max(glow, _Flash * exp(-3.5 * _Landed) * exp(-dot(p, p) / (_FlashSize * _FlashSize)));

                float3 rgb = lerp(_FaintColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                float cover = saturate(1.5 * glow) * step(0.03, glow);
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
