// One puff of Ambush's smoke (the Smoke particles in ShadowVisual). The ship lets puffs out as it goes; each stays where
// it was let out, shrinks, and comes apart, so the smoke lies along the way the ship came, whatever it does next.
// The particle system hands over the puff's age and seed in its colour: alpha falls from 1 to 0 over its life, and red
// is random, so every puff billows differently. Drawn on the ships' pixel grid, fixed in the world. The user picked the
// look (2026-12-31). Premultiplied.
Shader "Custom/ShadowSmoke"
{
    Properties
    {
        _DeepColor ("Darkest", Color) = (0.169, 0.051, 0.302, 1)
        _MainColor ("Main", Color) = (0.62, 0.322, 0.949, 1)
        _Cover ("How Thick A Fresh Puff Is", Range(0, 1)) = 0.22
        _PixelsPerUnit ("Pixels Per Unit", Float) = 50
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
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
            struct v2f { float4 vertex : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            fixed4 _DeepColor;
            fixed4 _MainColor;
            float _Cover;
            float _PixelsPerUnit;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float age = 1 - IN.color.a, seed = IN.color.r * 97;

                // The middle of this pixel of the grid, inside the puff: -1 to 1 from edge to edge.
                float2 toMiddle = (floor(IN.world * _PixelsPerUnit) + 0.5) / _PixelsPerUnit - IN.world;
                float2 perUnit = float2(ddx(IN.uv.x) / ddx(IN.world.x), ddy(IN.uv.y) / ddy(IN.world.y));
                float2 at = (IN.uv + toMiddle * perUnit) * 2 - 1;

                // Billows that turn over slowly, thickest in the middle. With age less and less of them is left.
                float billows = fbm2(at * 1.7 + seed + age * float2(0.5, 0.8));
                float thick = 1 - dot(at, at) + (billows - 0.5) * 2.2;
                float smoke = smoothstep(0.1 + 0.8 * age, 1.1 + 0.8 * age, thick) * step(dot(at, at), 1);

                float cover = smoke * _Cover * smoothstep(0, 0.12, age) * (1 - age);
                float light = smoothstep(0.4, 0.7, billows) * (1 - 0.6 * age);
                return float4(lerp(_DeepColor.rgb, _MainColor.rgb, 0.08 + 0.42 * light) * cover, cover);
            }
            ENDCG
        }
    }
}
