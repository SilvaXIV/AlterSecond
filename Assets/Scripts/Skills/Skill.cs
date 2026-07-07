using JetBrains.Annotations;
using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using Mono.Cecil;
using Unity.VisualScripting;



public enum SkillEffectType
{
    Damage, 
    Heal, 
    Buff, 
    Debuff, 
    Utility
}
public enum StatType
{
    None,
    Strength,
    Constitution,
    Intelligence,
    Dexterity,
    Endurance, 
    Stamina
}
public enum SkillTargetType
{
    SingleEnemy,
    SingleAlly,
    AllEnemies,
    AllAllies,
    Self,
    Environment,
    AreaOfEffect,
    Untargeted  //More advanced, for later
}

public enum ModifierType
{
    Flat, // e.g., +5 Strength
    Percentage // e.g., +10% Strength
}

[System.Serializable]

public class StatModifier // NEW Class
{
    public StatType statType;
    public ModifierType modifierType;
    public float changeAmount;
}

[System.Serializable]
public class SkillEffect
{
    public SkillEffectType effectType;
    public SkillTargetType targetType;
    public int basePower; // For damage or healing
    public StatusEffect statusEffectToApply; // For buffs or debuffs
}

[System.Serializable]

public class HitWindow
{

    [Tooltip("The time (in seconds) from the start of the animation when this hit becomes active")]
    public float windowStartTime;
    [Tooltip("The time (in seconds) from the start of the animation when this hit is no longer active")]
    public float windowEndTime;
    [Tooltip("The base damage appliede by this specific hit (if applicable).")]
    public int hitDamage; //For attacks, the damage applied by this individual hit
    [Tooltip("Optional: A specific animation event name or frame number for reference.")]
    public string animationEventMarker;
}

[CreateAssetMenu(fileName = "Skill", menuName = "Scriptable Objects/Skill")]
public class Skill : ScriptableObject
{


    [Header("Basic Info")]
    public string skillName = "New Skill";
    [TextArea(3, 5)] // Makes the string field a multi-line text area in Inspector
    public string description = "A basic skill description.";

    [Header("Cost and Type")]
    public int spCost = 10;
    

   

    [Header("Multi-Hit Properties")]
    [Tooltip("If true, this skill delivers multiple hits with specific dodge/parry windows.")]
    public bool isMultiHit = false;
    [Tooltip("Define individual hit windows for multi-hit skills.")]
    public List<HitWindow> hitWindows; //This is the key to multi-hit skills


    
    public int durationTurns = 0;
    
    //Future: could add crit chance = 0.1f
    //Or accuracy = 0.9f



    [Header("Targeting and Animation")]
    public bool isAttackAnimation = true;
    public string animationTrigger = "AttackTrigger";
    
    
    
    
    public List<SkillEffect> effects;


    public GameObject visualEffectPrefab;
}
