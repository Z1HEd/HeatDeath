// The sign on an enemy a phased-out ship flew through (Phase Walker), until the phase ends: its hull is cut along a line,
// both halves moved a little along it, with light in the gap and a glint running along. _Seed tilts every cut
// differently. As the look fades out, the halves close again.
// The hull's prefab draws the sprite _Margin times as large, for the moved halves: Unity draws a sprite on a mesh that
// hugs its outline, so this has to be more than they need. The user picked the look (2026-12-31).
// Premultiplied. The sprite alpha (the look's fade) fades the line and moves the halves. StatusVisual passes how the
// hull looks now (_SpriteColor, _Flash), since the halves cover it.
Shader "Custom/StatusCut"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Its Edges", Color) = (0.169, 0.051, 0.302, 1)
        _MainColor ("The Cut", Color) = (0.62, 0.322, 0.949, 1)
        _HotColor ("The Glint", Color) = (0.941, 0.871, 1, 1)
        _Margin ("Size Against The Sprite (the prefab's Hull Scale)", Float) = 4
        _Apart ("How Far Each Half Moves (pixels)", Float) = 3
        _Glints ("Glints Per Second", Float) = 0.7
        [PerRendererData] _Seed ("Seed", Float) = 0
        [PerRendererData] _SpriteColor ("The Hull's Colour", Color) = (1, 1, 1, 1)
        [PerRendererData] _Flash ("The Damage Flash (alpha: how strong)", Color) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "DisableBatching"="True" }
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

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _DeepColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Margin;
            float _Apart;
            float _Glints;
            float _Seed;
            fixed4 _SpriteColor;
            fixed4 _Flash;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                return OUT;
            }

            // The sprite at one of its pixels; nothing outside its texture.
            float4 SpriteAt(float2 pixel)
            {
                float2 uv = (floor(pixel) + 0.5) * _MainTex_TexelSize.xy;
                float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
                return tex2Dlod(_MainTex, float4(uv, 0, 0)) * inside;
            }

            // Dark at 0, the main colour at a half, near white at 1.
            float3 Glow(float strength)
            {
                float3 rgb = lerp(_DeepColor.rgb, _MainColor.rgb, saturate(strength * 2));
                return lerp(rgb, _HotColor.rgb, pow(saturate(strength * 2 - 1), 2.5));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 size = _MainTex_TexelSize.zw;
                float2 pixel = floor((0.5 + (IN.uv - 0.5) * _Margin) * size);
                float2 fromCentre = pixel + 0.5 - size * 0.5;
                float shown = IN.color.a;

                float tilt = (hash21(float2(_Seed, 3.1)) - 0.5) * 1.5 + 0.2;
                float2 along = float2(cos(tilt), sin(tilt)), across = float2(-along.y, along.x);
                float off = dot(fromCentre, across) + 3 * (hash21(float2(_Seed, 8.7)) - 0.5);

                float4 part = SpriteAt(pixel - (off > 0 ? 1 : -1) * along * _Apart * shown);
                float moved = step(0.5, part.a), hull = max(moved, step(0.5, SpriteAt(pixel).a));

                // The glint crosses the hull and stays away for a moment.
                float glintAt = (frac(_Time.y * _Glints + _Seed) * 2.6 - 1.3) * size.x * 0.5 - dot(fromCentre, along);
                float glint = exp(-glintAt * glintAt / 40);
                float strength = abs(off) < 0.75 ? 0.78 + 0.5 * glint : abs(off) < 1.75 ? 0.3 + 0.25 * glint : 0;
                strength *= hull * shown;

                // The halves are drawn as the hull under them looks now: tinted, see-through as a ghost, lit by a hit.
                float3 halves = lerp(part.rgb * 0.92 * _SpriteColor.rgb, _Flash.rgb, _Flash.a);
                float cover = moved * _SpriteColor.a;

                float light = saturate(1.4 * strength);
                return fixed4(lerp(halves * cover, Glow(saturate(strength)), light), max(cover, light));
            }
            ENDCG
        }
    }
}
