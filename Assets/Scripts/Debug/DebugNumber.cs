using UnityEngine;

public class DebugNumber : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    // TEMP DEBUG: Add this to BattleManager or a new debug script
    [SerializeField] public Unit debugPlayerUnit; // Assign playerUnit here in inspector
    [SerializeField] public Camera debugCamera; // Assign main camera here in inspector

    private Canvas floatingTextCanvasReference;





    void Start()
    {
        // Get the reference to the FloatingTextCanvas via the FloatingTextManager singleton
        if (FloatingTextManager.Instance != null)
        {
            floatingTextCanvasReference = FloatingTextManager.Instance.FloatingTextCanvasInstance;
            if (floatingTextCanvasReference == null)
            {
                Debug.LogError("DebugPositionTest: floatingTextCanvasInstance is null from FloatingTextManager.Instance! " +
                               "Ensure your FloatingTextCanvas is assigned in FloatingTextManager's Inspector.");
            }
        }
        else
        {
            Debug.LogError("DebugPositionTest: FloatingTextManager.Instance is null! " +
                           "Make sure FloatingTextManager GameObject is in the scene and its Awake() runs before this script's Start().");
        }
    }
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space)) // Press Space to test
        {
            if (debugPlayerUnit != null && debugCamera != null)
            {
                Vector3 worldPos = debugPlayerUnit.transform.position + Vector3.up * 1.5f;
                Vector2 screenPos = debugCamera.WorldToScreenPoint(worldPos);
                Debug.Log($"[Manual WorldToScreen] World: {worldPos} -> Screen (pixels): {screenPos}");

                // Calculate where that pixel should be on the canvas's RectTransform
                RectTransform canvasRect = floatingTextCanvasReference.GetComponent<RectTransform>(); // Assuming floatingTextCanvas is accessible here
                Vector2 localPoint;
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect,
                    screenPos,
                    debugCamera, // Pass the camera!
                    out localPoint
                );
                Debug.Log($"[Manual WorldToScreen] Screen: {screenPos} -> Canvas Local: {localPoint}");
            }
            else
            {
                Debug.LogWarning("Assign Debug Units/Camera for manual test!");
            }
        }
    }
}
