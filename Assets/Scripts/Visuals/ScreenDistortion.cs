using UnityEngine;
using UnityEngine.Rendering.Universal;

// Goes on anything whose shader bends the picture behind it (the Black Hole, War Cry's shout; PictureBehind.cginc).
// Bending needs a copy of the screen, made anew every frame, so the camera makes one only while something like that
// exists: it switches to a second 2D renderer, the same as the usual one except for the copy (its Camera Sorting Layer
// Texture).
public class ScreenDistortion : MonoBehaviour
{
    // Their places in the renderer list of UniversalRP.asset: Renderer2D and Renderer2DDistortion.
    private const int UsualRenderer = 0, CopyingRenderer = 1;
    private static int active;

    private void OnEnable()
    {
        active++;
        UpdateCamera();
    }

    private void OnDisable()
    {
        active--;
        UpdateCamera();
    }

    private static void UpdateCamera()
    {
        // None while a scene closes.
        if (Camera.main != null)
            Camera.main.GetUniversalAdditionalCameraData().SetRenderer(active > 0 ? CopyingRenderer : UsualRenderer);
    }
}
