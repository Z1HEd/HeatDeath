// Nanites look (StatusVisual, over the hull): grain crawling over the ship in drifting patches, inside its sprite, one
// nanite per pixel of it (Nanites.cginc). Grey on enemies, where they eat the hull. On the player's ship they repair it:
// they follow what's missing (Follows), more of them the more is missing and none on a whole hull, and can be lit up
// (Emergency Repair). Alpha-blended; the sprite alpha (StatusVisual's fade) fades it.
Shader "Custom/StatusNanites"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DarkColor ("Dark", Color) = (0.11, 0.11, 0.12, 1)
        _LightColor ("Light", Color) = (0.36, 0.37, 0.39, 1)
        _GlintColor ("Glint", Color) = (0.75, 0.77, 0.8, 1)
        _Contrast ("Contrast", Range(0, 1)) = 1
        _Opacity ("Opacity", Range(0, 1)) = 0.85
        _PixelsPerUnit ("Pixels Per Unit", Float) = 50
        _Coverage ("Share Of The Hull Covered", Range(0, 1)) = 0.5
        [Enum(Nothing, 0, Hull, 1, Shields, 2)] _Follows ("Follows What's Missing Of", Float) = 0
        _MoreWhenEmpty ("Added To The Covered Share When All Of It Is Missing", Range(0, 1)) = 0
        _LightUp ("How Lit They Are", Range(0, 1)) = 0
        _PatchScale ("Patches Per World Unit", Float) = 3
        _CrawlSpeed ("Crawl Speed", Float) = 0.6
        _GrainScale ("Grain Clumps Per World Unit", Float) = 8
        _GrainDrift ("Grain Drift Speed", Float) = 1.5
        _ShimmerSpeed ("Grain Shimmer Speed", Float) = 8
        _ShimmerAmount ("Grain Shimmer Amount", Range(0, 1)) = 0.5
        _TwitchRate ("Grain Twitches Per Second", Float) = 6
        _GlintShare ("Share Of Grains That Glint", Range(0, 0.2)) = 0.04
        _GlintSpeed ("Glint Flicker Speed", Float) = 12
        [PerRendererData] _Seed ("Seed", Float) = 0
        [PerRendererData] _HullShare ("Share Of The Hull Left", Float) = 1
        [PerRendererData] _ShieldShare ("Share Of The Shields Left", Float) = 1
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
            #include "Nanites.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; };

            sampler2D _MainTex;
            float _Opacity;
            float _PixelsPerUnit;
            float _Coverage;
            float _Follows;
            float _MoreWhenEmpty;
            float _PatchScale;
            float _CrawlSpeed;
            float _HullShare;
            float _ShieldShare;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                // The sprite's own units, so the nanites sit on its pixels, turn with it, and grow with a scaled ship.
                OUT.p = IN.vertex.xy;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 id = naniteId(floor(IN.p * _PixelsPerUnit));
                float t = naniteClock();

                // How much is missing of what they follow; all of it when they follow nothing.
                float missing = _Follows < 0.5 ? 1 : 1 - (_Follows < 1.5 ? _HullShare : _ShieldShare);

                // Patches of them crawling over the hull. The last ones go as the last few percent come back.
                float patches = fbm2(IN.p * _PatchScale + _Seed + float2(t, -t * 0.7) * _CrawlSpeed);
                float covered = _Coverage + _MoreWhenEmpty * missing;
                float keep = saturate((patches - (1 - covered)) * 4 + 0.5) * saturate(missing * 20);
                float present = step(hash21(id + 5.5), keep);

                float3 rgb = naniteColor(IN.p, id, naniteLit(id, 1));
                float mask = tex2D(_MainTex, IN.uv).a;
                return fixed4(rgb, present * mask * _Opacity * IN.color.a);
            }
            ENDCG
        }
    }
}
