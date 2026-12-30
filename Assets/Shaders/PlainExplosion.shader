// The blast of missiles and mines: a short flash, and a smooth white ring growing out of it, thinning as it fades.
// Plain on purpose: these blasts fill the screen, so they carry no detail, and nothing about them looks like Overkill's
// ring of red threads (user, 2026-12-30: "make it least detailed"). Drawn on the blast's 1-unit circle sprite, which
// Explosion.cs grows to the blast's reach, so the ring's front is the edge of the hitbox. Payback's blast has a wide, dim
// gold one without the flash: it only shows the reach, since its streams show the hits (StreamLine.shader).
// Premultiplied, so it shows on light hulls too.
Shader "Custom/PlainExplosion"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FaintColor ("Faint Parts", Color) = (0.17, 0.19, 0.23, 1)
        _MainColor ("Main", Color) = (0.7, 0.76, 0.84, 1)
        _HotColor ("Brightest Parts", Color) = (1, 1, 1, 1)
        _Width ("Ring Width (share of the radius)", Range(0.05, 1)) = 0.3
        _Strength ("Ring Strength", Range(0, 1)) = 1
        _Flash ("Flash Strength", Range(0, 2)) = 1.25
        _PixelsPerUnit ("Pixels Per Unit (a ship has 50)", Float) = 33.333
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
            float _Width;
            float _Strength;
            float _Flash;
            float _PixelsPerUnit;
            float _Grown;
            float _Faded;

            // Seconds the blast grows (Explosion.ExpansionDuration) and fades (fadeDuration on Explosion.prefab).
            static const float GROWS = 0.2, FADES = 0.42;
            // How far the ring still drifts while it fades, as a share of the radius.
            static const float DRIFT = 0.04;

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

            float4 frag(v2f IN) : SV_Target
            {
                float2 p = (floor(IN.at.xy * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float r = length(p);

                float fading = FADES * _Faded, seconds = GROWS * _Grown + fading;
                float age = saturate(seconds / (GROWS + FADES)); // 0 to 1
                float full = IN.at.z / max(_Grown, 0.01);
                float front = IN.at.z * (1 + DRIFT * (1 - exp(-6 * fading)));
                float inside = step(r, front);

                // The ring: brightest at its front, fading toward the middle.
                float width = full * _Width * (1 - 0.75 * age);
                float ring = _Strength * pow(saturate(1 - (front - r) / width), 1.6) * pow(1 - age, 1.3);
                // The flash in the middle, gone after about a tenth of a second.
                float reach = full * (0.12 + 0.9 * seconds);
                float flash = _Flash * exp(-pow(seconds / 0.09, 1.7)) * exp(-r * r / (reach * reach));

                float glow = max(ring, flash) * inside;
                float3 rgb = lerp(_FaintColor.rgb, _MainColor.rgb, saturate(glow * 2));
                rgb = lerp(rgb, _HotColor.rgb, pow(saturate(glow * 2 - 1), 2.5));
                float cover = saturate(1.6 * glow);
                return float4(rgb * cover, cover);
            }
            ENDCG
        }
    }
}
