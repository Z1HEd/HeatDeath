// Targeting laser for a LineRenderer (TargetingLine): a thin core along the middle of the line and a soft glow
// around it, both lit by drifting smoke, so the beam reads as a laser seen through haze: brighter where it passes
// through a puff, dimmer between them. Across comes from the line's UV (y, 0 to 1 edge to edge); the smoke is sampled
// in world space, so it stays put while the ship turns. Colour and fade come from the line's vertex colours.
// Additive, so a shot drawn over the line stays readable.
Shader "Custom/TargetingLaser"
{
    Properties
    {
        _CoreWidth ("Core Width (share of the line's width)", Range(0.01, 1)) = 0.12
        _CoreWhite ("Core Whiteness", Range(0, 1)) = 0.5
        _CoreHaze ("Core Brightness Outside Smoke", Range(0, 1)) = 0.5
        _GlowFalloff ("Glow Falloff (higher = tighter glow)", Float) = 2.5
        _GlowBrightness ("Glow Brightness", Float) = 0.6
        _SmokeScale ("Smoke Scale (puffs per world unit)", Float) = 0.9
        _SmokeDrift ("Smoke Drift (world units per second)", Vector) = (0.12, 0.3, 0, 0)
        _SmokeLow ("Smoke Threshold Low", Range(0, 1)) = 0.35
        _SmokeHigh ("Smoke Threshold High", Range(0, 1)) = 0.75
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50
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
        Blend SrcAlpha One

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
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                float2 world  : TEXCOORD1;
            };

            float _CoreWidth;
            float _CoreWhite;
            float _CoreHaze;
            float _GlowFalloff;
            float _GlowBrightness;
            float _SmokeScale;
            float4 _SmokeDrift;
            float _SmokeLow;
            float _SmokeHigh;
            float _PixelsPerUnit;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.texcoord;
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 world = IN.world;
                if (_PixelsPerUnit > 0)
                    world = (floor(world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                // Two layers drifting apart, so the puffs change shape as they move instead of sliding as one.
                float2 drift = _SmokeDrift.xy * _Time.y;
                float2 p = world * _SmokeScale;
                float noise = fbm2(p - drift * _SmokeScale) * 0.65 + fbm2(p * 1.7 + drift * 0.6 * _SmokeScale + 31.7) * 0.35;
                float smoke = smoothstep(_SmokeLow, _SmokeHigh, noise);

                float across = abs(IN.uv.y * 2 - 1);
                float core = saturate(1 - across / _CoreWidth);
                core *= core;
                float glow = pow(saturate(1 - across), _GlowFalloff);

                float light = core * lerp(_CoreHaze, 1, smoke) + glow * smoke * _GlowBrightness;
                float3 rgb = lerp(IN.color.rgb, 1, core * _CoreWhite);
                return fixed4(rgb, saturate(light) * IN.color.a);
            }
            ENDCG
        }
    }
}
