// Nanite Cloud on a 1-unit circle sprite scaled up to the cloud's size (HazardZone): see-through clumps of nanites
// (Nanites.cginc) around the ship that grow, split, and melt into each other in place, and a darker layer of them
// behind, both thinning out toward the edge. When the zone is lit up (_LitAt: Clogged Guns' jam), a light runs through
// the nanites from the ship to the edge. Sizes are in world units, so a bigger cloud has more clumps, not bigger ones.
// The nanites and clumps have their place in the world, and only the cloud's outline follows the ship, which flies
// through them: dots this small that move along with it blur into a faint haze to the eye. Alpha-blended; the sprite
// alpha (the zone's spread and fade) fades it.
Shader "Custom/NaniteCloud"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DarkColor ("Dark", Color) = (0.064, 0.108, 0.082, 1)
        _LightColor ("Light", Color) = (0.222, 0.376, 0.276, 1)
        _GlintColor ("Glint", Color) = (0.467, 0.788, 0.571, 1)
        _Contrast ("Contrast", Range(0, 1)) = 1
        _Opacity ("Opacity", Range(0, 1)) = 0.55
        _LitOpacity ("Opacity Of A Lit Nanite", Range(0, 1)) = 0.9
        _PixelsPerUnit ("Nanites Per World Unit", Float) = 33.333
        _Amount ("Amount Of Nanites", Range(0, 1)) = 0.5
        _ChangeSpeed ("Change Speed Of The Clumps", Float) = 0.55
        _LightUp ("Light Of A Lit Nanite", Range(0, 1)) = 0.9
        _LightTime ("Seconds The Light Takes To The Edge", Float) = 0.15
        _LightFade ("How Fast A Lit Nanite Goes Out", Float) = 9
        _GrainScale ("Grain Clumps Per World Unit", Float) = 8
        _GrainDrift ("Grain Drift Speed", Float) = 1.5
        _ShimmerSpeed ("Grain Shimmer Speed", Float) = 8
        _ShimmerAmount ("Grain Shimmer Amount", Range(0, 1)) = 0.5
        _TwitchRate ("Grain Twitches Per Second", Float) = 6
        _GlintShare ("Share Of Grains That Glint", Range(0, 0.2)) = 0.04
        _GlintSpeed ("Glint Flicker Speed", Float) = 12
        [PerRendererData] _Seed ("Seed", Float) = 0
        [PerRendererData] _LitAt ("When It Was Lit Up", Float) = -1000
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
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Nanites.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float2 world  : TEXCOORD0; // where it is in the world
                float  radius : TEXCOORD1; // the cloud's, in world units
            };

            float _Opacity;
            float _LitOpacity;
            float _PixelsPerUnit;
            float _Amount;
            float _ChangeSpeed;
            float _LightTime;
            float _LightFade;
            float _LitAt;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.world = mul(unity_ObjectToWorld, IN.vertex).xy;
                OUT.radius = length(unity_ObjectToWorld._m00_m10_m20) * 0.5;
                return OUT;
            }

            float hash31(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            // Smooth value noise in 3D, 0 to 1: a picture (xy) that changes over time (z).
            float valueNoise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * (3 - 2 * f);
                float2 o = float2(0, 1);
                float4 now = float4(hash31(i), hash31(i + o.yxx), hash31(i + o.xyx), hash31(i + o.yyx));
                float4 next = float4(hash31(i + o.xxy), hash31(i + o.yxy), hash31(i + o.xyy), hash31(i + o.yyy));
                float4 corners = lerp(now, next, u.z);
                return lerp(lerp(corners.x, corners.y, u.x), lerp(corners.z, corners.w, u.x), u.y);
            }

            // The clumps, about 0 to 1. Big shapes change slowly and small ones faster, so they never just move along.
            float clumps(float2 p, float t)
            {
                return (valueNoise3(float3(p, t))
                      + 0.55 * valueNoise3(float3(p * 2.1 + 7.3, t * 1.7 + 3))
                      + 0.3 * valueNoise3(float3(p * 4.3 + 19.1, t * 2.6 + 9))) / 1.85;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 pixel = floor(IN.world * _PixelsPerUnit);
                float2 p = (pixel + 0.5) / _PixelsPerUnit;
                // 0 at the ship, 1 at the cloud's edge.
                float r = distance(p, unity_ObjectToWorld._m03_m13) / max(IN.radius, 1e-3);
                if (r > 1)
                    return 0;

                float2 seed = float2(_Seed * 41, _Seed * 17);
                float t = _Time.y * _ChangeSpeed;

                // Room for the ship in the middle, and thinner toward the edge.
                float room = smoothstep(1, 0.9, r) * smoothstep(0.16, 0.4, r);
                float near = saturate((clumps(p * 1.05 + seed, t) - 0.52) * 5) * room * 0.85;
                float back = saturate((clumps(p * 1.5 + seed + 31, t * 0.8 + 5) - 0.52) * 4) * room * 0.45;

                float2 id = naniteId(pixel);
                float inFront = step(hash21(id + 5.5), near * _Amount);
                float behind = (1 - inFront) * step(hash21(id + 81.7), back * _Amount);

                // The light runs outward; each nanite lights up at once as it passes and goes out after it.
                float since = _Time.y - _LitAt - _LightTime * r;
                float light = since < 0 ? 0 : min(1, since / 0.04) * exp(-max(0, since - 0.08) * _LightFade);
                float lit = naniteLit(id, light);
                float3 rgb = naniteColor(p, id, lit) * lerp(0.5 + 0.3 * lit, 1, inFront);
                float opacity = lerp(_Opacity, max(_Opacity, _LitOpacity), lit);
                return fixed4(rgb, opacity * max(inFront, behind) * IN.color.a);
            }
            ENDCG
        }
    }
}
