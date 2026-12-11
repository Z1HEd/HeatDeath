// A straight length of chain on a LineRenderer (ChainLine: a chain jumping between ships), drawn with ChainLinks.cginc.
// The line's texture coordinates stretch along it (Stretch mode); ChainLine sets its length, width, and direction per
// renderer. Links count from the head (the line's end), so they move with it, and the chain waves behind the head in
// flight. A held one (a tether) pulls taut, and bows out and settles each time it's tugged (_Bow, set by ChainLine).
// Steel, not light: drawn with premultiplied alpha.
Shader "Custom/ChainLine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture (unused)", 2D) = "white" {}
        [PerRendererData] _Length ("Length (world units)", Float) = 1
        [PerRendererData] _Width ("Width (world units)", Float) = 0.24
        [PerRendererData] _Direction ("Direction (tail to head)", Vector) = (0, 1, 0, 0)
        [PerRendererData] _Travel ("Flight Wave Share", Float) = 1
        [PerRendererData] _Bow ("Bow (world units)", Float) = 0
        _SteelColor ("Steel", Color) = (0.5, 0.53, 0.58, 1)
        _LightColor ("Highlight", Color) = (0.92, 0.95, 1, 1)
        _ShadowColor ("Shadow", Color) = (0.1, 0.11, 0.14, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50

        [Header(Links)]
        _LinkPitch ("Distance Between Links (world units)", Float) = 0.16
        _LinkLength ("Link Length (world units)", Float) = 0.22
        _LinkWidth ("Face-On Link Width (world units)", Float) = 0.14
        _Wire ("Wire Thickness (world units)", Float) = 0.04
        _BarWidth ("Edge-On Link Width (world units)", Float) = 0.06
        _SeamDarkness ("Edge Darkening", Range(0, 1)) = 0.5

        [Header(Motion)]
        _Wobble ("Wave Height (world units)", Float) = 0.04
        _WaveLength ("Wave Length (world units)", Float) = 0.6
        _WaveSpeed ("Waves Per Second", Float) = 4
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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "ChainLinks.cginc"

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
            };

            float _Length;
            float _Width;
            float4 _Direction;
            float _Travel;
            float _Bow;
            float _Wobble;
            float _WaveLength;
            float _WaveSpeed;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.texcoord;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                // World units along the line from its head, and across it.
                float2 at = ChainPixel(float2((1 - IN.uv.x) * _Length, (IN.uv.y - 0.5) * _Width));
                // In flight the head leads straight and the chain behind it waves, growing over its first 0.3 units;
                // a held chain pulls taut (_Travel falls to 0). A tug bows it out between its two ends: half a wave
                // over its whole length.
                float4 wave = float4(_Wobble * _Travel, _WaveLength, UNITY_TWO_PI * _Time.y * _WaveSpeed, 0.3);
                float4 bow = float4(_Bow, 2 * _Length, 0, 0);

                float2 forward = normalize(_Direction.xy);
                float2 side = float2(-forward.y, forward.x);
                fixed4 steel = ChainAt(at.x, at.y, _LinkPitch, 0, 1e4, 0, -forward, side, wave, bow);

                float alpha = steel.a * saturate(IN.color.a);
                return fixed4(steel.rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
