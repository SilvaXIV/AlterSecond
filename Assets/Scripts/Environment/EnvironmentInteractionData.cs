using UnityEngine;
using System.Collections.Generic;


[System.Serializable] // Makes this class visible in the Inspector when used in a List
public class EnvironmentInteractionOutcome
{
    public List<SkillEffect> effects;
    public bool shouldInteractableTakeDamage = false;
    public GameObject visualEffectPrefab;
    public AudioClip audioClip;
    [TextArea(3, 5)]
    public string flavorText;

    public SkillTargetType effectTargetType;
}

[System.Serializable]

public class InteractionRule
{
    public Skill requiredSkill;
    public EnvironmentInteractionOutcome outcome;
    [Tooltip("The ID of the interactable this rule applies to. Match this to the Interactable's unique ID")]
    public string interactableID;
}

public class EnvironmentInteractionData
{
    
}
