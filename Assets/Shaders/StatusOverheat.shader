// Overheat look (StatusVisual, over the hull and weapons): the plating runs hot. A glow pulses over the whole sprite,
// strongest along its silhouette, with hot spots drifting across it, shading from deep red through orange to a
// yellow-white where it's hottest. It reads as "overheating", and leads into burnout's red-hot cracks. Additive,
// inside the sprite; SpriteRenderer alpha drives the fade.
Shader "Custom/StatusOverheat"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Deep Heat", Color) = (0.55, 0.05, 0.02, 1)
        _HotColor ("Hot", Color) = (1, 0.45, 0.08, 1)
        [HDR] _WhiteColor ("Hottest", Color) = (1, 0.9, 0.6, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50
        _BaseHeat ("Heat Over The Plating", Range(0, 2)) = 0.35
        _RimHeat ("Extra Heat Along The Silhouette", Range(0, 3)) = 1.1
        _RimTexels ("Silhouette Glow Width (texels)", Float) = 3
        _PulseSpeed ("Pulse Speed", Float) = 6
        _PulseDepth ("Pulse Depth", Range(0, 1)) = 0.35
        _FlowScale ("Hot Spots Per World Unit", Float) = 2
        _FlowSpeed ("Flow Speed", Float) = 1.2
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "DisableBatching"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Noise2D.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _DeepColor;
            fixed4 _HotColor;
            fixed4 _WhiteColor;
            float _PixelsPerUnit;
            float _BaseHeat;
            float _RimHeat;
            float _RimTexels;
            float _PulseSpeed;
            float _PulseDepth;
            float _FlowScale;
            float _FlowSpeed;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                // In the sprite's own space at world scale, so the hot spots stay on the plating as it turns.
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                OUT.p = IN.vertex.xy * scale;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.p;
                if (_PixelsPerUnit > 0)
                    p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                float mask = tex2D(_MainTex, IN.uv).a;
                // Near the silhouette some neighbour a few texels away is transparent.
                float2 reach = _MainTex_TexelSize.xy * _RimTexels;
                float neighbours = min(min(tex2D(_MainTex, IN.uv + float2(reach.x, 0)).a, tex2D(_MainTex, IN.uv - float2(reach.x, 0)).a),
                                       min(tex2D(_MainTex, IN.uv + float2(0, reach.y)).a, tex2D(_MainTex, IN.uv - float2(0, reach.y)).a));
                float rim = saturate(mask - neighbours);

                // Hot spots drifting over the plating, and the whole ship breathing in and out of its heat.
                float t = _Time.y * _FlowSpeed;
                float flow = lerp(0.5, 1.5, fbm2(p * _FlowScale + float2(t * 0.4, t)));
                float pulse = 1 - _PulseDepth * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed));

                float heat = (_BaseHeat + _RimHeat * rim) * flow * pulse;
                float3 rgb = lerp(_DeepColor.rgb, _HotColor.rgb, saturate(heat));
                rgb = lerp(rgb, _WhiteColor.rgb, saturate(heat - 1));

                float fade = IN.color.a;
                return fixed4(rgb * saturate(heat) * mask * fade, 1);
            }
            ENDCG
        }
    }
}
