using UnityEngine;
using System.Collections.Generic;
using static UnityEditor.Progress;
using Unity.VisualScripting;








[System.Serializable] //Makes this class visible in the inspector


public class InventorySlot
{
    public Items item;
    public int quantity;


    public InventorySlot(Items item, int quantity)
    {
        this.item = item;
        this.quantity = quantity;
    }
}
public class InventoryManager : MonoBehaviour
{
    
  public static InventoryManager Instance { get; private set; }


    //The actual inventory storage

    [SerializeField] private List<InventorySlot> inventorySlots = new List<InventorySlot>();

     void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }


    // ---Basic Inventory Operations ---

    public bool AddItem(Items itemToAdd, int quantityToAdd)
    {
        if (itemToAdd == null)
        {
            Debug.LogWarning("Attempted to add null item to inventory.");
            return false;
        }
        if (quantityToAdd <= 0) return false;


        if (itemToAdd.isStackable)
        {
            foreach (InventorySlot slot in inventorySlots)
            {

                if (slot.item == itemToAdd && slot.quantity < itemToAdd.maxStackSize)
                {
                    int amountToFill = Mathf.Min(quantityToAdd, itemToAdd.maxStackSize);
                    slot.quantity += amountToFill;
                    quantityToAdd -= amountToFill;

                    if (quantityToAdd <= 0)
                    {
                        Debug.Log($"Added {quantityToAdd + amountToFill} {itemToAdd.itemName}(s).");
                        return true;
                    }
                }


            }
        }

        while (quantityToAdd > 0)
        {
            int amountForNewSlot = itemToAdd.isStackable ? Mathf.Min(quantityToAdd, itemToAdd.maxStackSize) : quantityToAdd;
            inventorySlots.Add(new InventorySlot(itemToAdd, amountForNewSlot));
            quantityToAdd -= amountForNewSlot;
            Debug.Log($"Added new slot with {amountForNewSlot} {itemToAdd.itemName}(s).");
        }
        return true;


    }



    public bool RemoveItem(Items itemToRemove, int quantityToRemove)
    {
        if (itemToRemove == null || quantityToRemove <= 0) return false;

        // Check if we have enough
        if (GetItemQuantity(itemToRemove) < quantityToRemove)
        {
            Debug.LogWarning($"Attempted to remove {quantityToRemove} {itemToRemove.itemName}(s) but only {GetItemQuantity(itemToRemove)} available.");
            return false;
        }

        // Remove logic
        for (int i = inventorySlots.Count - 1; i >= 0; i--)
        {
            if (inventorySlots[i].item == itemToRemove)
            {
                if (inventorySlots[i].quantity > quantityToRemove)
                {
                    inventorySlots[i].quantity -= quantityToRemove;
                    Debug.Log($"Removed {quantityToRemove} {itemToRemove.itemName}(s). Remaining: {inventorySlots[i].quantity}.");
                    return true;
                }
                else
                {
                    quantityToRemove -= inventorySlots[i].quantity;
                    Debug.Log($"Removed slot with {inventorySlots[i].quantity} {itemToRemove.itemName}(s).");
                    inventorySlots.RemoveAt(i);
                    if (quantityToRemove <= 0) return true; // All removed
                }
            }
        }
        return false; // Should not reach here if GetItemQuantity check passed
    }

    // Checks if the inventory contains a certain quantity of an item
    public int GetItemQuantity(Items itemToCheck)
    {
        int totalQuantity = 0;
        foreach (InventorySlot slot in inventorySlots)
        {
            if (slot.item == itemToCheck)
            {
                totalQuantity += slot.quantity;
            }
        }
        return totalQuantity;
    }

    // Retrieves a list of all unique items currently in inventory (for UI display)
    public List<InventorySlot> GetAllInventorySlots()
    {
        return inventorySlots;
    }

    // --- Part C: Initializing Inventory (for testing) ---
    void Start()
    {
        if (inventorySlots.Count == 0) // Only add if empty
        {
            Debug.Log("Initializing Inventory with test items.");

            // Add these debug logs to see if items are loaded correctly
            Items potion = Resources.Load<Items>("HealthPotion"); // OR "Items/PotionItem" if in subfolder
            Items ether = Resources.Load<Items>("EtherPotion");   // OR "Items/EtherItem" if in subfolder

            if (potion != null)
            {
                AddItem(potion, 3);
            }
            else
            {
                Debug.LogError("Failed to load PotionItem. Check its name and if it's in a Resources folder.");
            }

            if (ether != null)
            {
                AddItem(ether, 1);
            }
            else
            {
                Debug.LogError("Failed to load EtherItem. Check its name and if it's in a Resources folder.");
            }
        }
    }
}






