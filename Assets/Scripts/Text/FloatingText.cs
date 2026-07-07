// FloatingText.cs
using UnityEngine;
using TMPro;
using System.Collections;

public class FloatingText : MonoBehaviour
{
    [SerializeField] private float disappearTime = 1.0f;
    [SerializeField] private float fadeOutTime = 0.5f;
    [SerializeField] private float moveSpeed = 1.0f;

    private TextMeshProUGUI textMesh;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Color startColor;

    void Awake()
    {
        rectTransform = GetComponent<RectTransform>();
        if (rectTransform == null) Debug.LogError("FloatingText.cs: RectTransform NOT FOUND on this GameObject!");

        textMesh = GetComponent<TextMeshProUGUI>();
        if (textMesh == null) Debug.LogError("FloatingText.cs: TextMeshProUGUI component NOT FOUND on this GameObject!");

        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();

        // Only try to read color if textMesh was found
        if (textMesh != null) startColor = textMesh.color;

       
    }

    // Add a Start method for further debug
   

    public void SetText(string text, Color color)
    {
        if (textMesh != null)
        {
            textMesh.text = text;
            textMesh.color = color;
            startColor = color;
            canvasGroup.alpha = 1f;

         
             StartCoroutine(FadeAndMove());
        }
        else
        {
            Debug.LogError("FloatingText.SetText: textMesh is NULL. Text cannot be set. Destroying object.");
            Destroy(gameObject);
        }
    }

    private IEnumerator FadeAndMove()
    {
       

        float timer = 0f;
        // Phase 1: Move upwards without fading initially
        yield return new WaitForSeconds(disappearTime - fadeOutTime);

        // --- CRITICAL DEBUG HERE ---
        

        float fadeTimer = 0f;
        Vector3 startPos = rectTransform.anchoredPosition; // This is the start of the animation movement
        Vector3 targetPos = startPos + Vector3.up * (moveSpeed * fadeOutTime * 60); // Adjust Y based on move speed and fade time

        while (fadeTimer < fadeOutTime)
        {
            fadeTimer += Time.deltaTime;
            float progress = fadeTimer / fadeOutTime;

            rectTransform.anchoredPosition = Vector3.Lerp(startPos, targetPos, progress);
            canvasGroup.alpha = Mathf.Lerp(1f, 0f, progress);

            yield return null;
        }

        canvasGroup.alpha = 0f;
       
        Destroy(gameObject);
    }
}