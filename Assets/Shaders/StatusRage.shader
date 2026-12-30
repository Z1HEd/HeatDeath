// Berserker Core's rage (StatusVisual, over the hull and the guns): a heartbeat. The rim of every sprite glows red and
// flares with each beat, and the ship's outline leaves it twice, one shortly after the other, spreading and fading. The
// heart beats faster as the rage runs out (_TimeLeft, set by StatusVisual), so the player sees the end coming. _Seed
// starts every rage at another point of the beat. The user picked the look (2026-12-30).
// Two passes, the rim and the spreading outlines: the 2D renderer draws one pass of each of its two light modes.
// Premultiplied, since added light alone barely shows on a light hull. The sprite alpha (the look's fade) fades it.
Shader "Custom/StatusRage"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Faint Glow", Color) = (0.42, 0.015, 0.03, 1)
        _RageColor ("Glow", Color) = (0.95, 0.06, 0.06, 1)
        _HotColor ("Flare", Color) = (1, 0.6, 0.42, 1)
        _RimGlow ("Rim Glow Between Beats", Range(0, 1)) = 0.55
        _SlowBeat ("Beats Per Second", Float) = 1.4
        _FastBeat ("Beats Per Second At The End", Float) = 4.5
        _Quickens ("How Early It Quickens (seconds)", Float) = 1
        _Spread ("How Far The Outline Spreads (share of the sprite)", Float) = 0.3
        _SecondBeat ("When The Second Outline Leaves (share of a beat)", Range(0, 0.9)) = 0.22
        [PerRendererData] _Seed ("Seed", Float) = 0
        [PerRendererData] _TimeLeft ("Seconds Left", Float) = 1000
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "DisableBatching"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        CGINCLUDE
        #pragma target 3.0
        #include "UnityCG.cginc"

        struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
        // p: where on the sprite, in its own units from its pivot.
        struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 p : TEXCOORD1; };

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        fixed4 _DeepColor;
        fixed4 _RageColor;
        fixed4 _HotColor;
        float _RimGlow;
        float _SlowBeat;
        float _FastBeat;
        float _Quickens;
        float _Spread;
        float _SecondBeat;
        float _Seed;
        float _TimeLeft;

        // Beats so far, worked out so that their speed rises smoothly from slow to fast as the time left runs out.
        float Beats()
        {
            return _Time.y * _SlowBeat + (_FastBeat - _SlowBeat) * _Quickens * exp(-_TimeLeft / _Quickens) + _Seed;
        }

        // Outside the texture counts as empty, so art that touches the texture's edge has a rim there too.
        float SpriteAlpha(float2 uv)
        {
            float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
            return tex2D(_MainTex, uv).a * inside;
        }

        // 1 on the sprite's pixels that lie within `width` texels of its silhouette.
        float Rim(float2 uv, float width)
        {
            float2 reach = _MainTex_TexelSize.xy * width;
            float neighbours = min(min(SpriteAlpha(uv + float2(reach.x, 0)), SpriteAlpha(uv - float2(reach.x, 0))),
                                   min(SpriteAlpha(uv + float2(0, reach.y)), SpriteAlpha(uv - float2(0, reach.y))));
            return step(0.5, SpriteAlpha(uv)) * step(neighbours, 0.5);
        }

        // From a faint deep red through red to the flare's near white.
        float3 RageGlow(float strength)
        {
            float3 rgb = lerp(_DeepColor.rgb, _RageColor.rgb, saturate(strength * 2));
            return lerp(rgb, _HotColor.rgb, pow(saturate(strength * 2 - 1), 2.5));
        }

        v2f Place(appdata_t IN, float size)
        {
            v2f OUT;
            OUT.p = IN.vertex.xy;
            IN.vertex.xy *= size;
            OUT.vertex = UnityObjectToClipPos(IN.vertex);
            OUT.color = IN.color;
            OUT.uv = IN.uv;
            return OUT;
        }
        ENDCG

        // The rim: three texels deep, brightest at the silhouette, flaring on the beat.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            v2f vert(appdata_t IN) { return Place(IN, 1); }

            fixed4 frag(v2f IN) : SV_Target
            {
                float flare = exp(-5 * frac(Beats()));
                float glow = max(Rim(IN.uv, 1) * (_RimGlow + 0.45 * flare),
                             max(Rim(IN.uv, 2) * (_RimGlow * 0.6 + 0.42 * flare),
                                 Rim(IN.uv, 3) * (_RimGlow * 0.2 + 0.35 * flare)));
                float cover = saturate(glow * 1.5) * IN.color.a;
                return fixed4(RageGlow(glow) * cover, cover);
            }
            ENDCG
        }

        // The two outlines that leave the ship with each beat, fast at first. The sprite is drawn at the first one's size,
        // which is always the bigger.
        Pass
        {
            Tags { "LightMode"="Universal2D" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            // An outline's size against the sprite's. age: 0 as it leaves, 1 when it's gone.
            float Size(float age) { return 1 + _Spread * (1 - (1 - age) * (1 - age)); }

            v2f vert(appdata_t IN) { return Place(IN, Size(frac(Beats()))); }

            // How much the texture coordinates change per unit on the sprite. Taken from the picture itself, since the
            // sprites differ in their pixels per unit and pivots.
            float2 UVPerUnit(float2 uv, float2 p)
            {
                float4 uvs = float4(ddx(uv), ddy(uv)), ps = float4(ddx(p), ddy(p));
                return float2(dot(uvs.xz, ps.xz) / dot(ps.xz, ps.xz), dot(uvs.yw, ps.yw) / dot(ps.yw, ps.yw));
            }

            // How bright an outline is here; 0 off its line and before it leaves.
            float Outline(v2f IN, float2 uvPerUnit, float drawnSize, float age)
            {
                float2 uv = IN.uv + IN.p * (drawnSize / Size(max(age, 0)) - 1) * uvPerUnit;
                return Rim(uv, 1) * pow(1 - saturate(age), 1.2) * step(0, age);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float first = frac(Beats()), second = (first - _SecondBeat) / (1 - _SecondBeat);
                float2 uvPerUnit = UVPerUnit(IN.uv, IN.p);
                float glow = max(Outline(IN, uvPerUnit, Size(first), first),
                                 Outline(IN, uvPerUnit, Size(first), second));
                float cover = saturate(glow * 1.3) * IN.color.a;
                return fixed4(RageGlow(0.35 + 0.65 * glow) * cover, cover);
            }
            ENDCG
        }
    }
}
