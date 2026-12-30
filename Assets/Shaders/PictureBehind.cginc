// For looks that bend the picture behind them (the Black Hole, War Cry's shout). That picture is everything on the
// sorting layers up to Effects, copied only while a ScreenDistortion exists, so the look's prefab needs one, and the
// look itself goes on the Distortion layer above them. Include UnityCG.cginc first.
#ifndef PICTURE_BEHIND_INCLUDED
#define PICTURE_BEHIND_INCLUDED

sampler2D _CameraSortingLayerTexture;

// Where a point of the world lies on the picture.
float2 OnScreen(float2 world)
{
    float4 screen = ComputeScreenPos(mul(UNITY_MATRIX_VP, float4(world, 0, 1)));
    return screen.xy / screen.w;
}

// Its colour there, linear.
float3 PictureBehind(float2 screen)
{
    return tex2Dlod(_CameraSortingLayerTexture, float4(screen, 0, 0)).rgb;
}

#endif
