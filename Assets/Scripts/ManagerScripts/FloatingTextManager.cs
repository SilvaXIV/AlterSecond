using UnityEngine;
using TMPro;
using System.Collections;
using UnityEngine.UI;

public class FloatingTextManager : MonoBehaviour
{
    
    public static FloatingTextManager Instance { get; private set; }


    [SerializeField] private GameObject floatingTextPrefab;
    [SerializeField] private Canvas floatingTextCanvas;

    public Canvas FloatingTextCanvasInstance => floatingTextCanvas;

    void Awake()
    {
       if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

       // IMPORTANT: Ensure the main cnvas is assigned in the inspector

       if (floatingTextCanvas == null)
        {
            Debug.LogError("FloatingTextManager: Main Canvas is not assigned!");
        }

    }


    // FloatingTextManager.cs -> ShowText() method

    // FloatingTextManager.cs -> ShowText() method

    public void ShowText(string text, Vector3 worldPosition, Color color)
    {
        // --- Initial Validation & Debug ---
    
        if (floatingTextPrefab == null)
        {
            Debug.LogError("FloatingTextManager: floatingTextPrefab is NOT assigned in the Inspector!");
            return;
        }
        if (floatingTextCanvas == null)
        {
            Debug.LogError("FloatingTextManager: floatingTextCanvas is NOT assigned in the Inspector!");
            return;
        }

        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            Debug.LogError("FloatingTextManager: Camera.main is NULL! Ensure your main game camera is tagged 'MainCamera' and is active in the scene.");
            return;
        }

        // --- Camera & Canvas Context Debug ---
     
        // --- 1. Get Screen Position (in pixels) ---
        Vector2 screenPosition = mainCam.WorldToScreenPoint(worldPosition);
        

        // --- 2. Instantiate Text Prefab ---
        GameObject textGO = Instantiate(floatingTextPrefab, floatingTextCanvas.transform);
        RectTransform textRect = textGO.GetComponent<RectTransform>();

        if (textRect == null)
        {
           
            Destroy(textGO);
            return;
        }

      

        // Inside FloatingTextManager.ShowText()
        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            floatingTextCanvas.GetComponent<RectTransform>(),
            screenPosition,
            null, // !!! CRITICAL: Pass NULL for camera with Screen Space - Overlay !!!
            out localPoint
        );
        textRect.anchoredPosition = localPoint;
        // ... (apply verticalOffset as usual to anchoredPosition) ...

        // --- 4. Set Position using anchoredPosition and apply offset ---
        // This is the ONLY place you should set the RectTransform's position.
        textRect.anchoredPosition = localPoint; // Set the position using the calculated local point (relative to canvas's anchors)

        // Apply the vertical offset to the anchored position.
        // The value here is in the scaled units of your Canvas.
        // Given your 640x320 reference, 50f might still be a bit large, but let's test.
        float verticalOffset = 50f;
        textRect.anchoredPosition += Vector2.up * verticalOffset;

       
        


        // --- Final Position Debug ---
     


        // --- 5. Pass to FloatingText Script ---
        FloatingText floatingTextScript = textGO.GetComponent<FloatingText>();
        if (floatingTextScript != null)
        {
            floatingTextScript.SetText(text, color);
        }
        else
        {
            Debug.LogError("FloatingTextManager: FloatingText script not found on the instantiated prefab!");
            Destroy(textGO); // Clean up
        }

        Debug.Log($"--- End ShowText() Call ---");
    }

}



