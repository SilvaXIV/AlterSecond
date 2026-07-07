using UnityEngine;

//Defines the type of item
public enum ItemType
{
    Consumable,
    Equipment,
    KeyItem,
    Misc
}


public enum ItemEffectType
{
    HealHp,
    HealSp,
    Buff,
    Debuff,
    Revive,
    Damage
}






//This allows us to create new Item assets

[CreateAssetMenu(fileName = "Items", menuName = "Scriptable Objects/Items")]
public class Items : ScriptableObject
{



    [Header("Basic Info")]
    public string itemName = "New Item";
    [TextArea(3, 5)] //Makes the string field a multi-line text area in Inspector
    public string description = "A useful item.";
    public Sprite icon; //Icon for the item


    [Header("Item Properties")]

    public ItemType itemType = ItemType.Consumable;
    public bool isStackable = true;
    public int maxStackSize = 99;


    [Header("Consumable Properties (if ItemType is Consumable)")]

    public ItemEffectType effectType = ItemEffectType.HealHp;
    public int effectAmount = 50;
    public bool consumeOnUse = true;


    [Header("Targeting")]
    public SkillTargetType targetType = SkillTargetType.SingleAlly; //Default to single ally for consumables
    public GameObject visualEffectPrefab; //Optional visual effect prefab

}
