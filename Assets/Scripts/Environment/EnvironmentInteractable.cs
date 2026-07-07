using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.UIElements;
using UnityEngine.XR;

public enum EnvironmentEffectType
{
    None,
    DamageEnemy,        // e.g., dropping a chandelier
    HealAlly,           // e.g., activating a healing spring
    ApplyBuffToPlayer,  // e.g., touching a statue for a temporary buff
    ApplyDebuffToEnemy, // e.g., triggering a trap on the enemy's side
    ChangeTerrain,      // e.g., creating difficult terrain
    Custom              // For highly specific, unique interactions
}

// Inside EnvironmentInteractable.cs (above the EnvironmentInteractable class)
[System.Serializable] // Makes this class visible in the Inspector when used in a List
public class EnvironmentEffectDetail // NEW Class
{
    public EnvironmentEffectType effectType;
    public int effectPower; // e.g., damage amount, heal amount
    public StatType statToAffect; // For Buff/Debuff types
    public int durationTurns; // For Buff/Debuff types
    // You can add more specific parameters here for other effect types later
}

public class EnvironmentInteractable : MonoBehaviour
{

    [Header("Unique ID")]
    public string uniqueID; // Unique identifier for this interactable

    [Header("Interaction Info")]
    public string interactableName = "Environmental Object";
    [TextArea(3, 5)]
    public string description = "Something in the background you can interact with.";

    public List<EnvironmentEffectDetail> effectDetails;

    [Header("Highlighting")]
    // Recommended: Add a 2D Collider component (e.g., BoxCollider2D) to this GameObject
    // It should be marked as a Trigger if you plan to use triggers, or simply a non-trigger collider
    // for Raycasting mouse clicks.
    public SpriteRenderer spriteRenderer; // Reference to its own SpriteRenderer

    [Header("Runtime State")]
    public bool isRevealed = false;
    public bool startsHidden = true;
    void Awake()
    {
        // Get reference to the SpriteRenderer on this GameObject if not assigned
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }
        // Ensure there's a collider for raycasting
        if (GetComponent<Collider2D>() == null && GetComponent<SpriteRenderer>() != null)
        {
            // Add a collider if one doesn't exist, using the sprite bounds
            BoxCollider2D boxCollider = gameObject.AddComponent<BoxCollider2D>();
            boxCollider.size = spriteRenderer.sprite.bounds.size;
            // You might need to adjust offset based on sprite pivot
            boxCollider.offset = spriteRenderer.sprite.bounds.center;
        }

        isRevealed = !startsHidden;
        if (startsHidden && spriteRenderer != null)
        {
            spriteRenderer.enabled = false; //Make sprite invisible on Awake
            Collider2D collider = GetComponent<Collider2D>();
            if (collider != null)
            {
                collider.enabled = false; // Disable collider if starts hidden
            }
        }
    }



    //Method to reveal the interactable
public void RevealInteractable()
    {
        isRevealed = true;
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
        }
        Collider2D collider = GetComponent<Collider2D>();
        if (collider != null)
        {
            collider.enabled = true; // Enable collider so it can be clicked
        }
        Debug.Log($"{interactableName} has been revealed!");
    }
    // You might add methods here like PlayInteractionAnimation(), TriggerEffect(), etc.


    public void SetHighlight(Color color)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = color;
        }
    }

    public void ClearHighlight()
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.color = Color.white; // Or whatever your default color is
        }
    }

    public void OnInteractionComplete()
    {
        // A simple debug log to confirm it was called.
        Debug.Log($"{interactableName} has been destroyed after a successful interaction.");

        // You can add a special particle effect or sound here in the future.
        // E.g., Instantiate(destructionEffectPrefab, transform.position, Quaternion.identity);

        // Destroy the GameObject.
        Destroy(gameObject);
    }

}






