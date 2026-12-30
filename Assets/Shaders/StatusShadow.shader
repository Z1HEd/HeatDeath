// Ambush's look (StatusVisual), while the ship's weapons hit harder after a phase: the ship is still half in the dark.
// Its hull stays darker with a lit violet rim, which flashes as the look appears, and its guns glow. The dark goes in the
// look's last second, so the player sees the end coming. The smoke it leaves behind is particles (ShadowSmoke).
// The user picked the look (2026-12-31). Premultiplied. The sprite alpha (the look's fade) fades it.
Shader "Custom/StatusShadow"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Darkest", Color) = (0.169, 0.051, 0.302, 1)
        _MainColor ("Main", Color) = (0.62, 0.322, 0.949, 1)
        _HotColor ("Brightest", Color) = (0.941, 0.871, 1, 1)
        _Dark ("How Dark The Hull Gets", Range(0, 1)) = 0.38
        _Rim ("Rim Glow", Range(0, 1)) = 0.45
        _GunGlow ("Glow Of The Whole Sprite (guns)", Range(0, 1)) = 0
        [PerRendererData] _TimeLeft ("Seconds Left", Float) = 1000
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

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _DeepColor;
            fixed4 _MainColor;
            fixed4 _HotColor;
            float _Dark;
            float _Rim;
            float _GunGlow;
            float _TimeLeft;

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

            float Solid(float2 pixel) { return step(0.5, SpriteAt(pixel).a); }

            // Dark at 0, the main colour at a half, near white at 1.
            float3 Glow(float strength)
            {
                float3 rgb = lerp(_DeepColor.rgb, _MainColor.rgb, saturate(strength * 2));
                return lerp(rgb, _HotColor.rgb, pow(saturate(strength * 2 - 1), 2.5));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 pixel = floor(IN.uv * _MainTex_TexelSize.zw);
                float4 sprite = SpriteAt(pixel);
                float hull = step(0.5, sprite.a);
                float rim = hull * (1 - min(min(Solid(pixel + float2(1, 0)), Solid(pixel - float2(1, 0))),
                                            min(Solid(pixel + float2(0, 1)), Solid(pixel - float2(0, 1)))));
                float shown = IN.color.a, ending = smoothstep(0, 1.2, _TimeLeft);
                // The rim flashes as the look appears.
                float flash = 4 * shown * (1 - shown) * step(0, _TimeLeft);

                float brightness = dot(LinearToGammaSpace(sprite.rgb), float3(0.3, 0.59, 0.11));
                float glow = saturate(rim * (_Rim + 0.5 * flash) + hull * brightness * _GunGlow);
                // A thin violet film goes with the dark.
                float3 light = Glow(glow) * glow * 0.9 + _MainColor.rgb * 0.05 * hull * ending;
                return float4(light, hull * _Dark * ending) * shown;
            }
            ENDCG
        }
    }
}
