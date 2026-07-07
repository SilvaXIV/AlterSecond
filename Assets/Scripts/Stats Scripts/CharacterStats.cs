using UnityEngine;

[CreateAssetMenu(fileName = "CharacterStats", menuName = "Scriptable Objects/CharacterStats")]
public class CharacterStats : ScriptableObject
{
    //Public variable for our stats
    //[Header] shows these all in the inspector under the header.
    [Header("Base Stats")]

    public string characterName = "Lia";

    public int baseHealth = 100;
    public int baseStamina = 50;
    public int baseStrength = 15;
    public int baseDexterity = 25;
    public int baseEndurance = 20;
    public int baseConstitution = 50;
    public int baseIntelligence = 30;

}
