// Grapple Rig's pulse on a 1-unit circle sprite scaled up by Explosion: a clamp ring. Steel segments with bevelled
// edges, dark seams, and two rivets each sit at the blast's rim, each with a hook tooth at both ends pointing inward.
// While the blast grows they stand apart; as it fades (SpriteRenderer alpha) the gaps close and the ring tightens a
// little, like a clamp shutting, then it disappears. Steel, not light: drawn with premultiplied alpha.
Shader "Custom/GrapplePulse"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _SteelColor ("Steel", Color) = (0.5, 0.53, 0.58, 1)
        _LightColor ("Highlight", Color) = (0.92, 0.95, 1, 1)
        _ShadowColor ("Shadow", Color) = (0.1, 0.11, 0.14, 1)
        _PixelsPerUnit ("Pixels Per Unit (0 = smooth)", Float) = 50

        [Header(Ring)]
        _Segments ("Segments", Float) = 10
        _Thickness ("Band Thickness (world units)", Float) = 0.22
        _OpenGap ("Gap Between Segments While Growing (share of a segment)", Range(0, 0.8)) = 0.3
        _Squeeze ("How Far The Ring Tightens As It Fades (world units)", Float) = 0.15

        [Header(Detail)]
        _ToothDepth ("Tooth Length Inward (world units)", Float) = 0.14
        _ToothWidth ("Tooth Width At The Band (world units)", Float) = 0.12
        _RivetSize ("Rivet Radius (world units)", Float) = 0.025
        _SeamDarkness ("Seam And Edge Darkening", Range(0, 1)) = 0.5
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

            fixed4 _SteelColor;
            fixed4 _LightColor;
            fixed4 _ShadowColor;
            float _PixelsPerUnit;
            float _Segments;
            float _Thickness;
            float _OpenGap;
            float _Squeeze;
            float _ToothDepth;
            float _ToothWidth;
            float _RivetSize;
            float _SeamDarkness;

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
                float2 p = IN.fromCentre;
                if (_PixelsPerUnit > 0)
                    p = (floor(p * _PixelsPerUnit) + 0.5) / _PixelsPerUnit;

                float fade = IN.color.a;
                float halfThickness = _Thickness * 0.5;
                float radius = length(p);
                // The band sits just inside the blast's edge and tightens as the pulse fades.
                float ringRadius = max(IN.outerRadius - halfThickness - 0.02 - (1 - fade) * _Squeeze, halfThickness);
                // -1 at the band's inner edge, 1 at its outer edge.
                float across = (radius - ringRadius) / halfThickness;

                // Position along the ring, in segments. A fixed count, so segments don't pop in as the blast grows.
                float segments = max(floor(_Segments), 3);
                float around = (atan2(p.y, p.x) + UNITY_PI) / UNITY_TWO_PI * segments;
                float along = frac(around) - 0.5;                     // -0.5 to 0.5 within a segment
                float segmentArc = UNITY_TWO_PI * ringRadius / segments; // world units per segment

                // The gaps close as the pulse fades: open while growing, shut at the end.
                float halfLength = 0.5 - _OpenGap * fade * 0.5;
                float fromEnd = (halfLength - abs(along)) * segmentArc; // world units to the segment's nearer end
                float inSegment = step(0, fromEnd);

                float band = step(abs(across), 1) * inSegment;

                // A hook at each end of a segment, pointing inward and narrowing to its tip.
                float inward = (-across - 1) * halfThickness;           // world units inside the band's inner edge
                float toothShare = saturate(inward / max(_ToothDepth, 1e-3));
                float tooth = inSegment * step(0, inward) * step(inward, _ToothDepth)
                            * step(fromEnd, _ToothWidth * (1 - toothShare));

                float shape = max(band, tooth);
                if (shape <= 0)
                    return 0;

                // Fake bevel: the band's surface tilts outward toward its outer edge and inward toward its inner
                // edge, lit from the top left. Teeth face inward.
                float2 outward = p / max(radius, 1e-4);
                float2 lightDirection = normalize(float2(-0.45, 0.9));
                float tilt = band > 0 ? across : -0.7;
                float lit = dot(outward * tilt, lightDirection);           // -1 to 1

                float3 rgb = lerp(_ShadowColor.rgb, _SteelColor.rgb, saturate(0.7 + 0.45 * lit));
                rgb = lerp(rgb, _LightColor.rgb, saturate(lit * 2 - 1.1));

                // Dark seams at the band's edges and the segments' ends.
                float edge = band > 0 ? min(1 - abs(across), fromEnd / halfThickness) : toothShare;
                rgb *= lerp(1 - _SeamDarkness, 1, saturate(edge * 3));

                // Two rivets per segment, on the band's centre line.
                float rivetAlong = (abs(along) - 0.22) * segmentArc;
                float rivetDistance = length(float2(rivetAlong, across * halfThickness));
                float rivet = band * step(rivetDistance, _RivetSize);
                rgb = lerp(rgb, _LightColor.rgb * 0.85, rivet);
                rgb = lerp(rgb, _ShadowColor.rgb, band * step(rivetDistance, _RivetSize * 1.6) * (1 - rivet) * 0.6);

                float alpha = shape * saturate(fade * 1.5);
                return fixed4(rgb * alpha, alpha);
            }
            ENDCG
        }
    }
}
