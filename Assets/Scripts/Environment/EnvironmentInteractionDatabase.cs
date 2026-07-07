using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "EnvironmentInteractionDatabase", menuName = "Scriptable Objects/EnvironmentInteractionDatabase")]
public class EnvironmentInteractionDatabase : ScriptableObject
{

    public List<InteractionRule> rules;


    //A helper method to easily find a rule

    public EnvironmentInteractionOutcome FindInteractionOutcome(string interactableID, Skill skill)
    {
        foreach (var rule in rules)
        {
            if (rule.interactableID == interactableID && rule.requiredSkill == skill)
            {
                return rule.outcome;
            }
        }
        return null;
    }


}
