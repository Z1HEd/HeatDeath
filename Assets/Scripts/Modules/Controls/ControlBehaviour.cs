using UnityEngine;

public abstract class ControlBehaviour : MonoBehaviour
{
    protected Ship ship;

    protected virtual void Start()
    {
        ship = GetComponent<Ship>();
    }

    // Inside the ship bounds, so no ship steers into a wall or under the HUD. Without them, inside the camera's view.
    public Vector3 ClampToPlayArea(Vector3 targetPosition)
    {
        if (ShipBounds.Instance != null)
        {
            Vector2 clamped = ShipBounds.Instance.Clamp(targetPosition);
            return new Vector3(clamped.x, clamped.y, targetPosition.z);
        }

        Camera cam = Camera.main;

        float screenHeight = cam.orthographicSize;
        float screenWidth = screenHeight * cam.aspect;

        Vector3 cameraCenter = cam.transform.position;
        
        float clampedX = Mathf.Clamp(targetPosition.x, cameraCenter.x - screenWidth, cameraCenter.x + screenWidth);
        float clampedY = Mathf.Clamp(targetPosition.y, cameraCenter.y - screenHeight, cameraCenter.y + screenHeight);
        
        return new Vector3(clampedX, clampedY, targetPosition.z);
    }
}
