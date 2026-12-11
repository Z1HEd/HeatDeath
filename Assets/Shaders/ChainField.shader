// Chain Grappler's Chain Field blast on a 1-unit circle sprite scaled up by Explosion: a ring of chain at the blast's rim
// (ChainLinks.cginc). Flung out with the blast, it's loose, a wave running along it; as the blast fades
// (SpriteRenderer alpha) it pulls taut and tightens a little, then disappears. Links keep their size, so their count
// follows the radius while the blast grows. Steel, not light: drawn with premultiplied alpha.
Shader "Custom/ChainField"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SteelColor ("Steel", Color) = (0.5, 0.53, 0.58, 1)
        _LightColor ("Highlight", Color) = (0.92, 0.95, 1, 1)
        _ShadowColor ("Shadow", Color) = (0.1, 0.11, 0.14, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50

        [Header(Links)]
        _LinkPitch ("Distance Between Links (world units, rounded to close the loop)", Float) = 0.16
        _LinkLength ("Link Length (world units)", Float) = 0.22
        _LinkWidth ("Face-On Link Width (world units)", Float) = 0.14
        _Wire ("Wire Thickness (world units)", Float) = 0.04
        _BarWidth ("Edge-On Link Width (world units)", Float) = 0.06
        _SeamDarkness ("Edge Darkening", Range(0, 1)) = 0.5

        [Header(Motion)]
        _Wobble ("Wave Height While Fresh (world units)", Float) = 0.1
        _WaveLength ("Wave Length (world units)", Float) = 1.2
        _WaveSpeed ("Waves Per Second", Float) = 3
        _Squeeze ("How Far The Ring Tightens As It Fades (world units)", Float) = 0.15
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
            #include "ChainLinks.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 vertex      : SV_POSITION;
                fixed4 color       : COLOR;
                float2 fromCentre  : TEXCOORD0; // world units
                float  outerRadius : TEXCOORD1; // world units
            };

            float _Wobble;
            float _WaveLength;
            float _WaveSpeed;
            float _Squeeze;

            v2f vert(appdata_t IN)
            {
                float scale = length(unity_ObjectToWorld._m00_m10_m20);

                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.fromCentre = IN.vertex.xy * scale;
                OUT.outerRadius = scale * 0.5;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = ChainPixel(IN.fromCentre);
                float fade = saturate(IN.color.a);
                float radius = length(p);

                // The chain rests inside the blast's edge, with room for its wave.
                float restRadius = max(IN.outerRadius - _LinkWidth * 0.5 - _Wobble - 0.02, 0.05);
                float count = max(2 * round(UNITY_TWO_PI * restRadius / (2 * _LinkPitch)), 6);
                float chainRadius = max(restRadius - (1 - fade) * _Squeeze, 0.05);

                float angle = atan2(p.x, p.y);                          // clockwise from the top
                float turn = frac(-angle / UNITY_TWO_PI);                // 0 to 1 around the ring
                float pitch = UNITY_TWO_PI * chainRadius / count;
                float along = turn * count * pitch;

                // A whole number of waves around the ring, so it has no seam.
                float waves = max(round(UNITY_TWO_PI * chainRadius / max(_WaveLength, 0.01)), 1);
                float4 wave = float4(_Wobble * fade, count * pitch / waves, -UNITY_TWO_PI * _Time.y * _WaveSpeed, 0);
                float across = radius - chainRadius;

                float2 outward = p / max(radius, 1e-4);
                float2 tangent = float2(-outward.y, outward.x);
                fixed4 steel = ChainAt(along, across, pitch, 0, count - 1, count, tangent, outward, wave);

                float alpha = steel.a * saturate(fade * 1.5);
                return fixed4(steel.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
