// Armoured shell look (StatusVisual, over the hull): Bulwark's invincibility. The hull turns to polished steel, lit as a
// surface with depth. A fake normal comes from two slopes: the silhouette rounding off toward its edge, and the hull's
// own detail embossed (light parts raised). That normal gets diffuse light from the top left, a chrome reflection
// (bright sky, a dark band under the horizon, warmer ground), and a specular glint. A thin rim and a sheen sweeping
// across every few seconds add light on top. Premultiplied like the purple shield's cover: the metal hides the hull below
// by _Cover. Light and reflection are in world space, so the metal catches them differently as the ship turns.
Shader "Custom/StatusArmor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        [Header(Metal)]
        _HighlightColor ("Metal In Light", Color) = (0.78, 0.8, 0.86, 1)
        _ShadowColor ("Metal In Shadow", Color) = (0.22, 0.24, 0.28, 1)
        _Contrast ("Hull Detail Contrast", Float) = 1.3
        _Metallic ("Reflection Share", Range(0, 1)) = 0.55
        [Header(Depth)]
        _BevelWidth ("Rounded Edge Width (texels)", Float) = 5
        _BevelStrength ("Rounded Edge Slope", Float) = 1.4
        _DetailDepth ("Detail Emboss Depth", Float) = 3
        [Header(Reflection)]
        _SkyColor ("Sky", Color) = (0.95, 0.97, 1, 1)
        _HorizonColor ("Band Under The Horizon", Color) = (0.1, 0.11, 0.14, 1)
        _GroundColor ("Ground", Color) = (0.5, 0.46, 0.4, 1)
        [Header(Highlights)]
        _Shininess ("Glint Sharpness", Float) = 28
        [HDR] _GlintColor ("Glint", Color) = (1.6, 1.5, 1.3, 1)
        [HDR] _RimColor ("Rim", Color) = (0.9, 0.85, 0.7, 1)
        _RimWidth ("Rim Width (texels)", Float) = 1
        [HDR] _SheenColor ("Sheen", Color) = (1.2, 1.15, 1, 1)
        _SheenWidth ("Sheen Width (world units)", Float) = 0.15
        _SheenSpeed ("Sheen Speed (world units per second)", Float) = 4
        _SheenPeriod ("Seconds Between Sheens", Float) = 1.6
        [Header(Overall)]
        _Cover ("Hull Hidden", Range(0, 1)) = 0.92
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "DisableBatching"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        // Premultiplied: rgb is added light, alpha is how much of the hull below is hidden.
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _HighlightColor;
            fixed4 _ShadowColor;
            float _Contrast;
            float _Metallic;
            float _BevelWidth;
            float _BevelStrength;
            float _DetailDepth;
            fixed4 _SkyColor;
            fixed4 _HorizonColor;
            fixed4 _GroundColor;
            float _Shininess;
            fixed4 _GlintColor;
            fixed4 _RimColor;
            float _RimWidth;
            fixed4 _SheenColor;
            float _SheenWidth;
            float _SheenSpeed;
            float _SheenPeriod;
            float _Cover;
            float _PixelsPerUnit;

            static const float2 Directions[8] =
            {
                float2(1, 0), float2(-1, 0), float2(0, 1), float2(0, -1),
                float2(0.7071, 0.7071), float2(-0.7071, 0.7071), float2(0.7071, -0.7071), float2(-0.7071, -0.7071)
            };
            // z points at the viewer. The light comes from the top left, in front of the ship.
            static const float3 LightDirection = float3(-0.48, 0.62, 0.62);
            static const float3 HalfVector = float3(-0.27, 0.35, 0.9);

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                // In world space around the ship's centre, so light and sheen stay put as the ship turns.
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy - unity_ObjectToWorld._m03_m13;
                return OUT;
            }

            // Everything outside the texture counts as empty, so edges also show where the art touches its border.
            float4 sampleHull(float2 uv)
            {
                if (any(uv < 0) || any(uv > 1))
                    return 0;
                return tex2D(_MainTex, uv);
            }

            float spriteAlpha(float2 uv) { return sampleHull(uv).a; }

            // Height for the emboss: light parts of the hull stand out, empty space is lowest.
            float detailHeight(float2 uv)
            {
                float4 c = sampleHull(uv);
                return dot(c.rgb, float3(0.299, 0.587, 0.114)) * c.a;
            }

            // How far the silhouette has rounded off at this distance: points outward, longest right at the edge.
            float2 roundOff(float2 uv, float2 reach)
            {
                float2 outward = 0;
                for (int i = 0; i < 8; i++)
                    outward -= Directions[i] * spriteAlpha(uv + Directions[i] * reach);
                return outward / 2.414;
            }

            // A chrome environment seen along the reflected ray: sky above the horizon, a dark band just under it,
            // and warmer ground further down.
            float3 environment(float up)
            {
                if (up > 0)
                    return lerp(_HorizonColor.rgb, _SkyColor.rgb, smoothstep(0, 0.35, up));
                return lerp(_HorizonColor.rgb, _GroundColor.rgb, smoothstep(0.05, 0.6, -up));
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float4 hull = sampleHull(IN.uv);
                float mask = hull.a;
                if (mask <= 0)
                    return 0;

                float2 w = IN.world;
                if (_PixelsPerUnit > 0)
                    w = (floor(w * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float2 texel = _MainTex_TexelSize.xy;

                // The hull's own detail as the metal's colour: its light parts polished, its dark parts in shadow.
                float tone = saturate((dot(hull.rgb, float3(0.299, 0.587, 0.114)) - 0.5) * _Contrast + 0.5);
                float3 albedo = lerp(_ShadowColor.rgb, _HighlightColor.rgb, tone);

                // The surface's slope in the sprite's space: the edge rounding off, plus the embossed detail.
                float2 slope = (roundOff(IN.uv, texel * _BevelWidth * 0.5) + roundOff(IN.uv, texel * _BevelWidth))
                               * 0.5 * _BevelStrength;
                slope -= float2(detailHeight(IN.uv + float2(texel.x, 0)) - detailHeight(IN.uv - float2(texel.x, 0)),
                                detailHeight(IN.uv + float2(0, texel.y)) - detailHeight(IN.uv - float2(0, texel.y)))
                         * _DetailDepth;

                // Turned into world space, without the ship's scale, so the light stays fixed on screen.
                float2x2 toWorld = float2x2(unity_ObjectToWorld._m00, unity_ObjectToWorld._m01,
                                            unity_ObjectToWorld._m10, unity_ObjectToWorld._m11);
                float scale = max(length(float2(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10)), 1e-5);
                float3 normal = normalize(float3(mul(toWorld, slope) / scale, 1));

                float diffuse = saturate(dot(normal, LightDirection));
                float glint = pow(saturate(dot(normal, HalfVector)), _Shininess);
                // The view ray reflected off the surface; its height picks sky, horizon, or ground. The position on
                // the ship shifts it a little, so a flat hull still shows the horizon crossing it.
                float3 reflected = 2 * normal.z * normal - float3(0, 0, 1);
                float3 mirrored = environment(reflected.y + w.y * 0.6 - w.x * 0.15) * lerp(1, albedo * 1.4, 0.5);

                float3 metal = lerp(albedo * (0.3 + 0.9 * diffuse), mirrored, _Metallic) + _GlintColor.rgb * glint;

                // Rim: inside the silhouette, within _RimWidth texels of its edge.
                float2 r = texel * _RimWidth;
                float around = min(min(spriteAlpha(IN.uv + float2(r.x, 0)), spriteAlpha(IN.uv - float2(r.x, 0))),
                                   min(spriteAlpha(IN.uv + float2(0, r.y)), spriteAlpha(IN.uv - float2(0, r.y))));
                float rim = (1 - around) * saturate(0.4 + diffuse);

                // A bright band sweeps diagonally across the hull once per _SheenPeriod, starting off one side.
                float along = dot(w, float2(0.8575, 0.5145));
                float front = fmod(_Time.y, _SheenPeriod) * _SheenSpeed - 1.5;
                float sheen = exp(-pow((along - front) / _SheenWidth, 2)) * (0.4 + 0.6 * diffuse);

                float fade = IN.color.a;
                float cover = _Cover * mask * fade;
                float3 light = (_RimColor.rgb * rim + _SheenColor.rgb * sheen) * mask * fade;
                return fixed4(metal * cover + light, cover);
            }
            ENDCG
        }
    }
}
