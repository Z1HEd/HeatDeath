// Ghost look (StatusVisual, over the hull): dark smoke drifting through the ship in patches, with the look's HullTint
// still making the ship see-through (user: the see-through ghost as before, with a smoke-like noise in the tint).
// Puffs are lit on one side and darker in their middle, with gaps between them. Two layers of noise flow along the
// hull, so the puffs change shape as they move, and the edge of the silhouette frays where the smoke reaches it.
// Blended, not additive.
Shader "Custom/StatusGhost"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SmokeColor ("Lit Smoke", Color) = (0.3, 0.31, 0.36, 1)
        _ShadowColor ("Smoke In Shadow", Color) = (0.08, 0.08, 0.11, 1)
        _Opacity ("Opacity Of Thick Smoke", Range(0, 1)) = 0.2
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50
        _Scale ("Puffs Per World Unit", Float) = 2.5
        _Drift ("Drift (world units per second, in the ship's space)", Vector) = (0, -0.6, 0, 0)
        _Wisp ("Edge Fraying (share of the sprite)", Range(0, 0.2)) = 0.04
        _Gap ("Where Smoke Starts (higher = more gaps)", Range(0, 1)) = 0.4
        _Thick ("Where It's Fully Thick", Range(0, 1)) = 0.68
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "DisableBatching"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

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
            fixed4 _SmokeColor;
            fixed4 _ShadowColor;
            float _Opacity;
            float _PixelsPerUnit;
            float _Scale;
            float4 _Drift;
            float _Wisp;
            float _Gap;
            float _Thick;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                // In the ship's own space at world scale, so the smoke flows along the hull as it turns.
                float scale = length(unity_ObjectToWorld._m00_m10_m20);
                OUT.p = IN.vertex.xy * scale;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.p;
                if (_PixelsPerUnit > 0)
                    p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                // Two layers drifting at different speeds, so the puffs change shape as they flow.
                float2 drift = _Drift.xy * _Time.y * _Scale;
                float puffs = fbm2(p * _Scale - drift);
                float detail = fbm2(p * _Scale * 2.1 + 13.7 - drift * 1.4);
                float density = puffs * 0.7 + detail * 0.3;

                // Patches: thick smoke where the noise is high, clear gaps where it's low.
                float smoke = smoothstep(_Gap, _Thick, density);

                // Lit on the side the puffs drift from, darker in their middle: the noise a little behind this point
                // against the noise here gives the slope of the puff.
                float behind = fbm2((p - normalize(_Drift.xy + 1e-4) * 0.08) * _Scale - drift);
                float lit = saturate(0.5 + (puffs - behind) * 6);
                float3 rgb = lerp(_ShadowColor.rgb, _SmokeColor.rgb, lit);

                // The silhouette, read a little off its place where the smoke pushes it: its edge frays.
                float2 shift = (float2(puffs, detail) - 0.5) * 2 * _Wisp * smoke;
                float mask = tex2D(_MainTex, IN.uv + shift).a;

                return fixed4(rgb, mask * smoke * _Opacity * IN.color.a);
            }
            ENDCG
        }
    }
}
