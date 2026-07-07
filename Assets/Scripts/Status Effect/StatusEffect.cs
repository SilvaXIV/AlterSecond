using UnityEngine;
using System.Collections.Generic;
using System;
using JetBrains.Annotations;




public enum StatusEffectType { Bleed, Weakened, Proned}


[CreateAssetMenu(fileName = "StatusEffect", menuName = "Scriptable Objects/StatusEffect")]
public class StatusEffect : ScriptableObject
{
    public string effectName;
    [TextArea] public string description;
    public Sprite statusIcon;
    public int durationTurns;

    [Tooltip("If checked, this effect cannot refresh its timer or stack while it is already active on a unit (e.g. Prone, so it can't be chained forever).")]
    public bool blockReapplyIfActive = false;

    public SkillEffectType effectCategory;


    public StatusEffectType effectType;


    public List<StatModifier> statModifiers;


    public float damagePerTurnPercentage;
}
