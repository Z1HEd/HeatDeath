// Burning look (StatusVisual, over the hull and the guns; Ignite's fire): spots of the hull are on fire, flame tongues
// rising toward the top of the screen whichever way the ship faces, with embers flickering around them. The flames
// are worked out from the offset to the sprite's centre in world axes, so they rise up the screen but stay on the
// ship. The spots lie one per grid cell, so every ship burns about as much (user, 2026-12-21: some ships burned whole,
// others barely), and one always lies near the sprite's centre, so a gun, small as it is, burns too. _Seed (set by
// StatusVisual) moves the spots, so two burning ships don't burn alike. Additive, inside the sprite; SpriteRenderer
// alpha drives the fade.
Shader "Custom/StatusBurning"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _DeepColor ("Flame Edge", Color) = (0.6, 0.06, 0, 1)
        _HotColor ("Flame", Color) = (1, 0.45, 0.05, 1)
        _WhiteColor ("Flame Root", Color) = (1, 0.92, 0.6, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50
        _PatchScale ("Burning Spots Per World Unit (grid cells)", Float) = 1.6
        _SpotReach ("Spot Reach (grid cells)", Float) = 0.77
        _CentreSpot ("A Spot's Distance From The Centre (grid cells)", Float) = 0.3
        _PatchWeight ("How Much The Spots Decide", Float) = 1.4
        _FlameWidth ("Flame Tongues Per World Unit, Across", Float) = 9
        _FlameHeight ("Flame Tongues Per World Unit, Up", Float) = 2.4
        _RiseSpeed ("Flame Rise Speed", Float) = 3
        _FlickerSpeed ("Flicker Speed", Float) = 23
        _FlameStrength ("Flame Strength", Float) = 0.85
        _EmberShare ("Share Of Pixels With An Ember", Range(0, 0.2)) = 0.035
        _EmberRise ("Ember Rise Speed", Float) = 0.4
        _EmberPatch ("Embers Only Where Patches Are Above", Range(0, 1)) = 0.35
        _Seed ("Seed", Float) = 0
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
            fixed4 _DeepColor;
            fixed4 _HotColor;
            fixed4 _WhiteColor;
            float _PixelsPerUnit;
            float _PatchScale;
            float _SpotReach;
            float _CentreSpot;
            float _PatchWeight;
            float _FlameWidth;
            float _FlameHeight;
            float _RiseSpeed;
            float _FlickerSpeed;
            float _FlameStrength;
            float _EmberShare;
            float _EmberRise;
            float _EmberPatch;
            float _Seed;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color = IN.color;
                OUT.uv = IN.uv;
                // The offset to the ship's centre in world axes: up is up the screen, and the fire moves with the ship.
                float3 world = mul(unity_ObjectToWorld, IN.vertex).xyz;
                OUT.p = world.xy - unity_ObjectToWorld._m03_m13;
                return OUT;
            }

            // Deep red at the flames' edges, through orange, to a yellow-white where they're hottest (heat above 1).
            float3 FlameColor(float heat)
            {
                float3 rgb = lerp(_DeepColor.rgb, _HotColor.rgb, saturate(heat));
                return lerp(rgb, _WhiteColor.rgb, saturate(heat - 1));
            }

            // A grid cell's spot: somewhere in the cell, where its seed puts it.
            float2 SpotIn(float2 cell)
            {
                return cell + float2(hash21(cell), hash21(cell + float2(17.3, 31.7)));
            }

            // 1 on a spot, falling to 0 at _SpotReach from the nearest one.
            float Spots(float2 q)
            {
                float2 cell = floor(q);
                float nearest = 9;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    nearest = min(nearest, distance(q, SpotIn(cell + float2(x, y))));
                return saturate(1 - nearest / _SpotReach);
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float mask = tex2D(_MainTex, IN.uv).a;
                float2 p = IN.p;
                if (_PixelsPerUnit > 0)
                    p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;
                float t = _Time.y;
                float2 seed = float2(_Seed * 7.1, _Seed * 3.7);

                // Where on the hull it burns (about half of it): the spots, the grid placed so one lies _CentreSpot
                // from the sprite's centre, in a direction its seed picks.
                float2 seedCell = floor(seed);
                float angle = 6.2832 * hash21(seedCell + float2(5.1, 9.4));
                float2 nearCentre = SpotIn(seedCell) + _CentreSpot * float2(cos(angle), sin(angle));
                float patch = Spots(p * _PatchScale + nearCentre);
                // The flame tongues, stretched up and running upward.
                float rise = fbm2(float2(p.x * _FlameWidth, p.y * _FlameHeight - t * _RiseSpeed) + seed);
                float flicker = 0.85 + 0.15 * sin(t * _FlickerSpeed + p.x * 9);
                float heat = (rise * 1.6 - 0.55 + (patch - 0.5) * _PatchWeight) * 2.6 * flicker;
                float3 rgb = FlameColor(heat) * saturate(heat) * _FlameStrength;

                // Embers around the burning spots: a dull red glow, and single hot pixels flickering as they drift up.
                if (patch > _EmberPatch)
                {
                    float glow = max(0, valueNoise2(p * 2.5 + float2(0, -t * 0.6) + seed) - 0.45) * 0.9;
                    rgb += float3(0.5, 0.05, 0) * glow;

                    float2 cell = floor(float2(p.x, p.y - t * _EmberRise) * max(_PixelsPerUnit, 1));
                    float ember = 0;
                    for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 id = cell + float2(x, y) + seed;
                        if (hash21(id) < _EmberShare)
                        {
                            float speed = 14 + 10 * hash21(id + 5.3);
                            float bright = 0.6 + 0.4 * sin(t * speed + 6.28 * hash21(id + 9.1));
                            // The ember's own pixel in full, its neighbours a faint halo.
                            ember = max(ember, bright * (x == 0 && y == 0 ? 1 : 0.3));
                        }
                    }
                    rgb += FlameColor(0.4 + ember * 1.4) * ember;
                }

                float fade = IN.color.a;
                return fixed4(rgb * mask * fade, 1);
            }
            ENDCG
        }
    }
}
