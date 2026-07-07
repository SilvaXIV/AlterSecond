using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using NUnit.Framework.Internal;
using JetBrains.Annotations;
using System.Linq;


[System.Serializable]
public class ActiveStatusEffect
{
    public StatusEffect statusEffectData; // Reference to the new ScriptableObject
    public int turnsRemaining;

    public ActiveStatusEffect(StatusEffect data)
    {
        this.statusEffectData = data;
        this.turnsRemaining = data.durationTurns;
    }
}

public class Unit : MonoBehaviour
{
    //This whole class is a blueprint for any single character or creature that participates in battle
    //It holds a reference to its base stats so it knows the fundamental characteristics like base strength
    //It manages the current battle stats like current health and stamina which will change during the fight
    //Defines battle-related actions like taking damage or using stamina for skills

    public IReadOnlyList<ActiveStatusEffect> ActiveStatusEffects => activeStatusEffect.AsReadOnly(); //Public read-only access to the list of active status effects

    //Links to the characterStats scriptable object
    //This allows us to assign Lia stats or Ail stats in the inspector
    //This is private we only want Unit to access it. Other scripts shouldn't be able to randomly swap out a unit's base stat template
    [field: SerializeField]

    public CharacterStats BaseStats { get; private set; }


    public UnitUIReferences MyUI => myUI;


    [SerializeField] private List<ActiveStatusEffect> activeStatusEffect = new List<ActiveStatusEffect>(); //List to hold active status effects like buffs or debuffs


    [SerializeField] private SpriteRenderer unitSpriteRenderer;
    [SerializeField] private Animator unitAnimator;

    [SerializeField] private GameObject debugFloatingTextSpawnPointPrefab; // Drag a small, visible prefab (e.g., a simple colored quad/sprite) here in the Inspector
    private GameObject currentDebugSpawnPointVisual; // To hold the instantiated visual


    [SerializeField] private List<Skill> unitSkills;

    [SerializeField] private Dictionary<StatusEffect, GameObject> activeStatusIcons = new Dictionary<StatusEffect, GameObject>();
    [SerializeField] private GameObject statusIconPrefab;
    private Transform statusIconContainer;
    
    public IReadOnlyList<Skill> UnitSkills => unitSkills; //Public read-only access to the unit's skills

    public SpriteRenderer UnitSpriteRenderer => unitSpriteRenderer; //Public property to access the sprite renderer, useful for other scripts that need to change the sprite

    // --- Runtime Stats ---
    //These are the stats that change dynamically for now such as health and stamina. In-battle.
    [Header("Current Stats")]
    //These are private becasue we want to control these only through specific methods.
    //If anything could access these it could lead to bugs
    //And by keeping all of it in these methods such as TakeDamage() we can add game logic and directly change it with these
    //Other scripts shouldn't be able to access it
    [SerializeField] private int _currentHealth;
    [SerializeField] private int _currentStamina;

    private UnitUIReferences myUI;
    // --- Properties to Access the Stats ---
    //These provide read-only access to the stats

   public string unitName => BaseStats.characterName;

    //This is to give other scripts access to the health(such as health bar UI)
    //{get; private set;} mean other scripts can READ the maxHealth value and use it as reference, but only the UNIT script can CHANGE it.

    public int MaxHealth { get; private set; }


    // Public getters for current health and stamina, reading from the private fields
    //Also => means read-only, forcing changes to go through (TakeDamage or UseStamina)
    //It's public because other scripts need to know the unit's current HP or SP
    public int CurrentHealth => _currentHealth;
    public int CurrentStamina => _currentStamina;

    // Access to individual base stats (read-only, direct from ScriptableObject)
      
    public int StaminaStat => BaseStats.baseStamina;


    
    public int Strength
    {
        get
        {
            
            float modifiedValue = BaseStats.baseStrength;
            float totalPercentageModifier = 0f;
            foreach (var activeEffect in activeStatusEffect)
            {
                foreach (var modifier in activeEffect.statusEffectData.statModifiers) // NEW: Iterate through modifiers of this effect
                {
                    if (modifier.statType == StatType.Strength) // NEW: Check modifier.statType
                    {
                        if (modifier.modifierType == ModifierType.Flat)
                        {
                            modifiedValue += modifier.changeAmount;
                        }
                        else if (modifier.modifierType == ModifierType.Percentage)
                        {
                            totalPercentageModifier += modifier.changeAmount; // Accumulate percentage modifiers
                        }

                    }
                }
            }

            modifiedValue = modifiedValue * (1.0f + totalPercentageModifier);

            return Mathf.RoundToInt(modifiedValue); // Round to nearest integer
        }
    }

    // You will need to apply the same pattern to:
    // public int Intelligence
    // public int Endurance
    // public int Dexterity

    public int Intelligence
    {
        get
        {
            float modifiedValue = BaseStats.baseIntelligence;
            float totalPercentageModifier = 0f;

            foreach (var activeEffect in activeStatusEffect)
            {
                foreach (var modifier in activeEffect.statusEffectData.statModifiers)
                {
                    if (modifier.statType == StatType.Intelligence)
                    {
                        if (modifier.modifierType == ModifierType.Flat)
                        {
                            modifiedValue += modifier.changeAmount; // Apply flat changes
                        }
                        else if (modifier.modifierType == ModifierType.Percentage)
                        {
                            totalPercentageModifier += modifier.changeAmount; // Add up percentage changes
                        }
                    }
                }
            }

            // Apply percentage changes after all flat changes have been made
            modifiedValue = modifiedValue * (1.0f + totalPercentageModifier);

            return Mathf.RoundToInt(modifiedValue); // Cast back to an integer
        }
    }

    public int Endurance
    {
        get
        {
            float modifiedValue = BaseStats.baseEndurance;
            float totalPercentageModifier = 0f;

            foreach (var activeEffect in activeStatusEffect)
            {
                foreach (var modifier in activeEffect.statusEffectData.statModifiers)
                {
                    if (modifier.statType == StatType.Endurance)
                    {
                        if (modifier.modifierType == ModifierType.Flat)
                        {
                            modifiedValue += modifier.changeAmount; // Apply flat changes
                        }
                        else if (modifier.modifierType == ModifierType.Percentage)
                        {
                            totalPercentageModifier += modifier.changeAmount; // Add up percentage changes
                        }
                    }
                }
            }

            // Apply percentage changes after all flat changes have been made
            modifiedValue = modifiedValue * (1.0f + totalPercentageModifier);

            return Mathf.RoundToInt(modifiedValue); // Cast back to an integer
        }
    }

    public int Dexterity
    {
        get
        {
            float modifiedValue = BaseStats.baseDexterity;
            float totalPercentageModifier = 0f;

            foreach (var activeEffect in activeStatusEffect)
            {
                foreach (var modifier in activeEffect.statusEffectData.statModifiers)
                {
                    if (modifier.statType == StatType.Dexterity)
                    {
                        if (modifier.modifierType == ModifierType.Flat)
                        {
                            modifiedValue += modifier.changeAmount; // Apply flat changes
                        }
                        else if (modifier.modifierType == ModifierType.Percentage)
                        {
                            totalPercentageModifier += modifier.changeAmount; // Add up percentage changes
                        }
                    }
                }
            }

            // Apply percentage changes after all flat changes have been made
            modifiedValue = modifiedValue * (1.0f + totalPercentageModifier);

            return Mathf.RoundToInt(modifiedValue); // Cast back to an integer
        }
    }

   

    public Sprite CurrentDisplaySprite
    {
        get
        {
            if (unitSpriteRenderer != null)
            {
                return unitSpriteRenderer.sprite;
            }
            else
            {
                Debug.LogWarning("Unit: unitSpriteRenderer is not assigned.");
                return null;
            }
        }
    }

    void Awake()
    {
        unitSpriteRenderer = GetComponent<SpriteRenderer>();

        

        if (BaseStats != null)
        {
            InitializeUnit(BaseStats, BaseStats.baseHealth + (BaseStats.baseConstitution * 5), BaseStats.baseStamina);
        }
    }
    // --- Initialization Method (This is for dynamic stuff like persisting between scenes)
    // This will also be called by a battle manager or a persistentPlayer Manager

    public void SetUIReferences(UnitUIReferences ui)
    {
        myUI = ui;
        UpdateUI();

        if (myUI != null)
        {
            statusIconContainer = myUI.statusIconContainer;
        }
    }
    public void InitializeUnit(CharacterStats statsTemplate, int initialHealth, int initialStamina)
    {
        if (statsTemplate == null)
        {
            Debug.LogError("Unit.InitializeUnit: Provided CharacterStatss template is null!");
            return;
        }


        BaseStats = statsTemplate; //Assign the CharacterStats ScriptableObject(which is why we linked CharacterStats at the top



        Debug.Log($"DIAGNOSTIC: {unitName} - BaseStats.characterName: {BaseStats.characterName}");
        Debug.Log($"DIAGNOSTIC: {unitName} - BaseStats.baseHealth: {BaseStats.baseHealth}");
        Debug.Log($"DIAGNOSTIC: {unitName} - BaseStats.baseConstitution: {BaseStats.baseConstitution}");
        // --- END NEW DEBUG LOGS ---
        //Calculate Max Health using this formula

        MaxHealth = BaseStats.baseHealth + (BaseStats.baseConstitution * 5);

        //Set currrent health and stamina based on the provided initial values
        _currentHealth = initialHealth;
        _currentStamina = initialStamina;


        //Ensure current health and stamina do not exceed their maximums

        if (_currentHealth > MaxHealth)
        {
            _currentHealth = MaxHealth;
        }
        
        if (_currentStamina > StaminaStat)
        {
            _currentStamina = StaminaStat;
        }

        UpdateUI();

        Debug.Log($"{unitName} initialized with Max HP: {MaxHealth}, Current HP: {_currentHealth}, Strength: {Strength}, Dexterity: {Dexterity}");
    }


    

   

    // --- Battle Logic Methods ---

    //Method for taking damage

    public void TakeDamage(int damageAmount)
    {
        _currentHealth -= damageAmount;
        if (_currentHealth < 0)
        {
            _currentHealth = 0;
        }

        UpdateUI();

       

        Vector3 textWorldSpawnPoint = transform.position + Vector3.up * 1.5f; // This is the calculated world position

        // NEW DEBUG VISUAL: Spawn a physical object at the text spawn point
        if (debugFloatingTextSpawnPointPrefab != null)
        {
            if (currentDebugSpawnPointVisual == null)
            {
                currentDebugSpawnPointVisual = Instantiate(debugFloatingTextSpawnPointPrefab);
                currentDebugSpawnPointVisual.name = $"{unitName}_TextSpawnDebug";
            }
            currentDebugSpawnPointVisual.transform.position = textWorldSpawnPoint;
        }

        // Now pass this exact calculated world position to the FloatingTextManager
        if (FloatingTextManager.Instance != null)
        {
            FloatingTextManager.Instance.ShowText(damageAmount.ToString(), textWorldSpawnPoint, Color.red); // Assuming damage color
        }

        if (FloatingTextManager.Instance != null)
        {
            Color damageColor = (this.tag == "PlayerUnit" || this.tag == "AllyUnit") ? Color.red : Color.white; //Red for player taking damage, white for enemy taking damage
            FloatingTextManager.Instance.ShowText(damageAmount.ToString(), this.transform.position + Vector3.up * 1.5f, damageColor);
        }

        Debug.Log($"{unitName} took {damageAmount} damage. Current HP: {_currentHealth}");

        if (_currentHealth == 0)
        {
            Die();
        }
    }

    public bool UseStamina(int staminaCost)
    {
        if (_currentStamina >= staminaCost)
        {
            _currentStamina -= staminaCost;


            UpdateUI();


            Debug.Log($"{unitName} used {staminaCost} stamina. Current Stamina: {_currentStamina}");
            return true; //Stamina successfully used
        }
        else if (_currentStamina == 0)
        {
            Debug.Log($"{unitName} is out of stamina!");
            UpdateUI();
            return false;
        }

        else
        {
            Debug.Log($"{unitName} needs {staminaCost} but only has {_currentStamina} stamina.");
            UpdateUI();
            return false; //Not enough stamina
        }

       
    }

    
    public void Heal(int healAmount)
    {
        _currentHealth += healAmount;
        if (_currentHealth > MaxHealth)
        {
            _currentHealth = MaxHealth; // Don't heal above MaxHealth
        }
        UpdateUI();

       

        Vector3 textWorldSpawnPoint = transform.position + Vector3.up * 1.5f; // Same calculation

        // NEW DEBUG VISUAL: Spawn a physical object at the text spawn point
        if (debugFloatingTextSpawnPointPrefab != null)
        {
            if (currentDebugSpawnPointVisual == null)
            {
                currentDebugSpawnPointVisual = Instantiate(debugFloatingTextSpawnPointPrefab);
                currentDebugSpawnPointVisual.name = $"{unitName}_TextSpawnDebug";
            }
            currentDebugSpawnPointVisual.transform.position = textWorldSpawnPoint;
        }

        if (FloatingTextManager.Instance != null)
        {
            FloatingTextManager.Instance.ShowText(healAmount.ToString(), textWorldSpawnPoint, Color.green); // Assuming heal color
        }
        Debug.Log($"{unitName} healed for {healAmount}. Current HP: {_currentHealth}/{MaxHealth}");
    }

    public void RestoreStamina(int amount)
    {
        _currentStamina += amount;
        if (_currentStamina > StaminaStat) // StaminaStat is MaxSP
        {
            _currentStamina = StaminaStat;
        }
        UpdateUI(); // Call private method to update UI
        Debug.Log($"{unitName} restored {amount} SP. Current SP: {_currentStamina}/{StaminaStat}");
    }


    public void TriggerAnimation(string triggerName)
    {
        if (unitAnimator != null)
        {
            unitAnimator.SetTrigger(triggerName);
        }
    }



    // Inside your Unit class:
    // ...
    // Implement ApplyStatusEffect() method:
    // OLD: public void ApplyStatusEffect(StatType stat, int amount, int duration, SkillEffectType type)
    // NEW:
    // Inside Unit.cs
    // Inside Unit.cs

    public void ApplyStatusEffect(StatusEffect effect)
    {
        if (effect == null || effect.durationTurns <= 0)
        {
            Debug.LogWarning("Attempted to apply an invalid status effect.");
            return;
        }

        // --- NEW LOGIC: Check for existing effect of the same type ---
        ActiveStatusEffect existingEffect = activeStatusEffect.FirstOrDefault(e => e.statusEffectData.effectType == effect.effectType);

        if (existingEffect != null)
        {
            // The effect is already active on this unit.
            if (effect.blockReapplyIfActive)
            {
                // Effects like Prone opt out of refreshing, so they can't be re-applied
                // over and over to keep a unit locked down forever.
                Debug.Log($"{unitName} already has {effect.effectName}; it does not refresh while active.");
                return;
            }

            // Otherwise, reset its duration (the default behavior).
            existingEffect.turnsRemaining = effect.durationTurns;
            Debug.Log($"{unitName}'s {effect.effectName} effect was reapplied. Duration reset to {effect.durationTurns} turns.");
        }
        else
        {
            // If no existing effect of that type is found, add a new one
            activeStatusEffect.Add(new ActiveStatusEffect(effect));
            Debug.Log($"{unitName} gained {effect.effectName} for {effect.durationTurns} turns.");
        }

        // Since a status effect has been applied/reapplied, update the UI.


        if (!activeStatusIcons.ContainsKey(effect))
        {


            // Check if the container is assigned before instantiating the icon.
            if (statusIconContainer != null)
            {
                // Instantiate the icon prefab as a child of the container.
                GameObject newIcon = Instantiate(statusIconPrefab, statusIconContainer);

                // Get the image component from the new icon and set its sprite.
                Image iconImage = newIcon.GetComponent<Image>();
                if (iconImage != null)
                {
                    iconImage.sprite = effect.statusIcon;
                }

                // Add the effect and its instantiated icon to the dictionary.
                activeStatusIcons.Add(effect, newIcon);
            }
            else
            {
                Debug.LogWarning($"No status icon container found for unit: {unitName}. Cannot display icon for {effect.effectName}.");
            }
        }
    }

   

    // Inside your Unit class, add this method:
    public void OnTurnEnd()
    {
        List<StatusEffect> effectsToRemove = new List<StatusEffect>();
        // Decrement turns for all active effects
        for (int i = activeStatusEffect.Count - 1; i >= 0; i--)
        {
            activeStatusEffect[i].turnsRemaining--;
            if (activeStatusEffect[i].turnsRemaining <= 0)
            {
                Debug.Log($"{unitName}'s {activeStatusEffect[i].statusEffectData.effectName} effect has expired.");
                RemoveStatusIcon(activeStatusEffect[i].statusEffectData);
                activeStatusEffect.RemoveAt(i); // Remove expired effect
            }
        }

        foreach (var effect in effectsToRemove)
        {
            RemoveStatusIcon(effect);
        }
    }

    private void RemoveStatusIcon(StatusEffect effect)
    {
        if (activeStatusIcons.ContainsKey(effect))
        {
            GameObject icon = activeStatusIcons[effect];
            activeStatusIcons.Remove(effect);
            Destroy(icon);
        }
    }

    //This is private because only the Unit class should determine when the unit itself dies.
    //Other classes can tell it to take damage, but only the Unit class should say when the unit dies.
    private void Die()
    {
        Debug.Log($"{unitName} has been defeated!");
        UpdateUI();
        //Gonna add death logic such as playing death animation and removing from battle or triggering the battle end here.
    }



    public void UpdateUI()
    {
        if (myUI == null || myUI.uiRoot == null) return;

        if (myUI.nameText != null)
        {
            myUI.nameText.text = this.unitName;
        }

        // Check for HP components before using them
        if (myUI.hpValueText != null)
        {
            if (_currentHealth <= 0)
            {
                myUI.hpValueText.text = "DOWNED!";
            }
            else
            {
                myUI.hpValueText.text = $"{_currentHealth}/{MaxHealth}";
            }
        }

        if (myUI.hpFill != null)
        {
            if (_currentHealth <= 0)
            {
                myUI.hpFill.fillAmount = 0;
                myUI.hpFill.color = Color.gray;
            }
            else
            {
                myUI.hpFill.fillAmount = (float)_currentHealth / MaxHealth;
                // You may need to set the color here as well
            }
        }

        // Check for SP components before using them
        if (myUI.spValueText != null)
        {
            myUI.spValueText.text = $"{_currentStamina}/{StaminaStat}";
        }

        if (myUI.spFill != null)
        {
            myUI.spFill.fillAmount = (float)_currentStamina / StaminaStat;
        }
    }
}

