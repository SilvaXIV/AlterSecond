using UnityEngine;
using System.Collections.Generic;
using System.Collections;
using System.Linq; // For OrderByDescending
using UnityEngine.UI; // For UI Image and Button
using TMPro;

using System.Runtime.CompilerServices; // For TextMeshPro
// Removed: using UnityEditor.Experimental.GraphView; // Not standard Unity namespace
// Removed: using static UnityEditor.Progress; // Not standard Unity namespace

// Assuming all enums (BattleState, SkillTargetType, ItemType, ItemEffectType, StatType)
// are defined in their respective ScriptableObject files (Skill.cs, Items.cs)
// or in a common global file, and are accessible.

public enum BattleState // Keep BattleState enum here
{
    Start,
    Playerturn,
    Enemyturn,
    Busy,
    Targeting,
    SelectingSkill,
    SelectingItem,
    PerformingMultiHitAttack,
    TargetingEnvironment,
    BattleEnd
}

// Ensure SkillTargetType is defined elsewhere and accessible (e.g., in Skill.cs)
// public enum SkillTargetType { /* ... */ }

// Ensure ItemType, ItemEffectType is defined elsewhere and accessible (e.g., in Items.cs)
// public enum ItemType { /* ... */ }
// public enum ItemEffectType { /* ... */ }
[System.Serializable]
public class BattleUnitSetup
{
    public Unit unitPrefab; // Stats come from this prefab's own BaseStats -- single source of truth.
}

[System.Serializable]



public class UnitUIReferences
{
    public GameObject uiRoot;
    public TMP_Text nameText;
    public Image hpFill;
    public TMP_Text hpValueText;
    public Image spFill;
    public TMP_Text spValueText;
    public Transform statusIconContainer;
}

public class BattleManager : MonoBehaviour
{

    public static BattleManager Instance { get; private set; }
    public BattleState CurrentState { get; private set; }


    [Header("Environmental Interaction")]
    
    [SerializeField] private EnvironmentInteractionDatabase interactionDatabase;
    
 
    
    [Header("UI Root Panels")]
    [SerializeField] private GameObject partyStatusPanelRoot;
    [SerializeField] private GameObject battleUIRoot;

    [Header("Dynamic UI Setup")]
    [SerializeField] private GameObject unitStatusPanelPrefab;
    [SerializeField] private List<UnitUIReferences> allUnitUI;
    [SerializeField] private Transform playerUIPanelParent;
    [SerializeField] private Transform enemyUIPanelParent;


  

    [SerializeField] private List<Transform> playerStatusIconContainers;
    [SerializeField] private List<Transform> enemyStatusIconContainers;


   



    [SerializeField] private GameObject actionMenuPanel;
    [SerializeField] private GameObject actionCommandButtons;
    [SerializeField] private Image activeTurnDisplayImage;
    [SerializeField] private GameObject skillSelectionPanel;
    [SerializeField] private GameObject skillButtonPrefab;
    [SerializeField] private GameObject itemSelectionPanel;
    [SerializeField] private GameObject itemSlotPrefab_UI;


    [SerializeField] private Image screenDarkenPanel; // This is a UI.Image for the darkening effect

    private Unit selectedTargetUnit;
    private Skill currentSkillBeingExecuted;
    private Items currentItemBeingUsed; // Corrected to 'Items' as per your naming

    private List<Unit> battleUnits = new List<Unit>();
    private List<Unit> turnOrder = new List<Unit>();
    private int currentTargetIndex = 0;
    private List<MonoBehaviour> possibleTargets = new List<MonoBehaviour>();
    // True while aiming an AllEnemies/AllAllies skill. When set, targeting highlights every valid
    // target (not just one) and the arrow-key cycling is disabled, so the aim reads as an AoE.
    private bool isTargetingAllGroup = false;

    public List<Unit> playerAllies = new List<Unit>();
    public List<Unit> currentEnemies = new List<Unit>();


    
   

    public bool playerParrySuccessfulThisTurn { get; private set; } = false;

    [SerializeField] private Skill playerBasicAttackSkill;

    [Header("Battle Slot Positions")]
    [SerializeField] private Vector3[] playerSlotPositions = new Vector3[4];
    [SerializeField] private Vector3[] enemySlotPositions = new Vector3[4];


    [Header("Starting Units")]
    [SerializeField] private List<BattleUnitSetup> initialPlayerAllies;
    [SerializeField] private List<BattleUnitSetup> initialEnemies;// Assign in Inspector
    private Unit activePlayerUnit;

    // --- Turn loop control ---
    // turnComplete: raised by the active unit's action to tell the loop "I'm done".
    // battleIsOver: set once when the battle ends so the loop stops and EndBattle runs only once.
    private bool turnComplete = false;
    private bool battleIsOver = false;


    private static readonly int[] TWO_UNITS_SLOTS = { 1, 2 }; // Middle two slots
    private static readonly int[] THREE_UNITS_SLOTS = { 0, 1, 2 }; // Top three slots (arbitrary choice, could be 1,2,3)
    private static readonly int[] FOUR_UNITS_SLOTS = { 0, 1, 2, 3 }; // All four slots

    private Coroutine multiHitSequenceCoroutine;
    private int currentHitWindowIndex;
    private float attackTimer; // Tracks time elapsed since the start of the multi-hit attack
    private Unit attackingUnitForMultiHit; // The unit currently performing the multi-hit attaack
    private Unit targetUnitForMultiHit; //The target of the multi-hit attaack
    private Skill currentMultiHitAttackSkill; //Store the skill being currently executed

    //For tracking player success per hit

    private List<bool> playerHitDodgedStatus; //True if player dodged this specific hit
    private List<bool> playerHitParriedStatus; //True if player parried this specific hit
    private int successfulParryCount; //To track for counterattack damage increase
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        // Set the static Instance property to this object.
        Instance = this;


        if (battleUIRoot != null)
        {
            battleUIRoot.SetActive(false);
        }
    }

    void Start()
    {
        StartCoroutine(InitializeBattle());
    }

    void Update()
    {


        if (CurrentState == BattleState.Targeting)
        {
            // Cycling only makes sense when picking ONE target. For an "all" skill every target is
            // already highlighted, so we skip cycling and just wait for confirm/cancel.
            if (!isTargetingAllGroup)
            {
                if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.DownArrow))
                {
                    CycleTarget(1);
                }
                else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.UpArrow))
                {
                    CycleTarget(-1);
                }
            }
            if (Input.GetKeyDown(KeyCode.Return))
            {
                ConfirmTarget();
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelTargeting();
            }
        }
        else if (CurrentState == BattleState.SelectingSkill)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelSkillSelection();
            }
        }
        else if (CurrentState == BattleState.SelectingItem)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CancelItemSelection();
            }
        }
       






        // --- Multi-Hit Attack Input (Dodge/Parry) ---
        // The check is now much more robust, using the new lists.
        // It correctly determines if the attacker is an enemy and the target is a player ally.
        if (CurrentState == BattleState.PerformingMultiHitAttack &&
            currentEnemies.Contains(attackingUnitForMultiHit) &&
            playerAllies.Contains(targetUnitForMultiHit))
        {
            // Use the stored currentMultiHitAttackSkill for window data
            if (currentMultiHitAttackSkill != null && currentMultiHitAttackSkill.isMultiHit && currentMultiHitAttackSkill.hitWindows != null && currentHitWindowIndex < currentMultiHitAttackSkill.hitWindows.Count)
            {
                HitWindow currentWindow = currentMultiHitAttackSkill.hitWindows[currentHitWindowIndex];

                // Check if within the active dodge/parry window for the CURRENT hit
                if (attackTimer >= currentWindow.windowStartTime && attackTimer < currentWindow.windowEndTime)
                {
                    // Only allow one successful dodge or parry per hit window
                    if (!playerHitDodgedStatus[currentHitWindowIndex] && !playerHitParriedStatus[currentHitWindowIndex])
                    {
                        if (Input.GetKeyDown(KeyCode.A)) // Assuming A is Dodge
                        {
                            playerHitDodgedStatus[currentHitWindowIndex] = true;
                            Debug.Log($"Player successfully pressed 'A' for Dodge on hit {currentHitWindowIndex + 1}!");
                            if (FloatingTextManager.Instance != null)
                            {
                                // Use the actual target (which is a player ally) to position the text
                                FloatingTextManager.Instance.ShowText("Dodged!", targetUnitForMultiHit.transform.position + Vector3.up * 1.5f, Color.cyan);
                            }
                        }
                        else if (Input.GetKeyDown(KeyCode.P)) // Assuming P is Parry
                        {
                            playerHitParriedStatus[currentHitWindowIndex] = true;
                            successfulParryCount++; // Increment successful parry count for combo damage
                            Debug.Log($"Player successfully pressed 'P' for Parry on hit {currentHitWindowIndex + 1}!");
                            if (FloatingTextManager.Instance != null)
                            {
                                // Use the actual target to position the text
                                FloatingTextManager.Instance.ShowText("Parried!", targetUnitForMultiHit.transform.position + Vector3.up * 1.5f, Color.cyan);
                            }
                        }
                    }
                }
                else if (currentMultiHitAttackSkill == null)
                {
                    Debug.LogError("BattleManager: currentMultiHitAttackSkill is null during PerformingMultiHitAttack state. This should not happen.");
                }
            }
        }
    }



    private void AssignUnitPositions(List<Unit> units, Vector3[] slotPositions, bool isPlayerSide)
    {
        int numUnits = units.Count;
        int slotsToUseCount = numUnits;
        if (slotsToUseCount > slotPositions.Length)
        {
            slotsToUseCount = slotPositions.Length;
        }

        for (int i = 0; i < slotsToUseCount; i++)
        {
            units[i].transform.position = slotPositions[i];
        }

        // Deactivate unused slots visually if needed
        for (int i = slotsToUseCount; i < slotPositions.Length; i++)
        {
            if (slotPositions[i] != null)
            {
                // Optional: Hide any visual indicators for empty slots
            }
        }
    }

    // In BattleManager.cs

    // Add this new helper method:
    // In BattleManager.cs

    // Make this public so non-coroutines can call it too, but BattleManager controls it.
    public void SetBattleState(BattleState newState)
    {
        // If transitioning away from Targeting/Selecting, reset highlights/panels
        if (CurrentState == BattleState.Targeting || CurrentState == BattleState.SelectingSkill || CurrentState == BattleState.SelectingItem)
        {
            if (selectedTargetUnit != null && selectedTargetUnit.UnitSpriteRenderer != null)
            {
                selectedTargetUnit.UnitSpriteRenderer.color = Color.white;
            }
            skillSelectionPanel.SetActive(false);
            itemSelectionPanel.SetActive(false);
        }

        CurrentState = newState;
        Debug.Log($"Current BattleState: {CurrentState}"); // Confirm new state

        // Re-enable/disable panels based on new state (more robust than setting it in every call site)
        actionMenuPanel.SetActive(CurrentState == BattleState.Playerturn);
        // You'll need to decide if skill/item panels automatically activate, or if handled by specific Select methods.
        // For now, let SelectSkill/Item handle their own panel activation.
    }

    // Then, anywhere you want a timed transition, use a coroutine:
    private IEnumerator TransitionToStateWithDelay(BattleState newState, float delay, System.Action onComplete = null)
    {
        SetBattleState(BattleState.Busy); // Temporarily busy
        yield return new WaitForSeconds(delay);
        SetBattleState(newState); // Move to the actual new state
        onComplete?.Invoke(); // Run the follow-up work (e.g. SelectTarget) now that the state is set.
                              // Without this, PrepareTargeting entered Targeting but never built the
                              // target list, so basic attack (and item targeting) had nothing to pick.
    }

  


    private IEnumerator ExecuteAttack(Unit attacker, Unit target, Skill attackSkill)
    {

        if (attackSkill.isMultiHit && attackSkill.hitWindows != null && attackSkill.hitWindows.Count > 0)
        {
            multiHitSequenceCoroutine = StartCoroutine(PerformMultiHitAttack(attacker, target, attackSkill));
            yield return multiHitSequenceCoroutine; // Wait for the entire multi-hit sequence to end
        }
        else
        {
            //Fallback to single-hit logic if not multi-hit or no windows defined
            yield return StartCoroutine(PerformSingleHitAttack(attacker, target, attackSkill));
        }
        
        //Any post-attack checks (like death) should happen here or after teh multi-hit coroutine

    }


    private IEnumerator PerformSingleHitAttack(Unit attacker, Unit target, Skill attackSkill)
    {
        CurrentState = BattleState.Busy; // Or appropriate state
        Debug.Log($"{attacker.unitName} is attacking {target.unitName} with {attackSkill.skillName}!");

        attacker.TriggerAnimation(attackSkill.animationTrigger);
        yield return new WaitForSeconds(0.5f); // Animation pre-delay

        float defenseModifier = 1.0f;
        if (target.ActiveStatusEffects.Any(e => e.statusEffectData.effectType == StatusEffectType.Weakened))
        {
            defenseModifier = 0.8f;
        }

        // Use the new modifier in the damage calculation
        int basePower = attackSkill.effects.FirstOrDefault(e => e.effectType == SkillEffectType.Damage)?.basePower ?? 0;
        int calculatedDamage = (int)(basePower + attacker.Strength - (target.Endurance * defenseModifier));
        if (calculatedDamage < 1) calculatedDamage = 1;

        target.TakeDamage(calculatedDamage); // Apply damage
        Debug.Log($"{attacker.unitName} deals {calculatedDamage} damage to {target.unitName}!");

        // Damage applied. The battle loop checks win/loss after every turn and
        // owns end-of-turn, so we just signal that this turn is finished.
        FinishTurn();


        

    }


    private IEnumerator PerformMultiHitAttack(Unit attacker, Unit target, Skill attackSkill)
    {

        if (target == null)
        {
            Debug.LogWarning("Multi-hit attack target became null. Skipping attack and ending turn.");
            FinishTurn();
            yield break;
        }

        if (attackSkill == null || attackSkill.hitWindows == null || attackSkill.hitWindows.Count == 0)
        {
            Debug.LogError("The skill provided for a multi-hit attack is invalid or has no HitWindows configured! Skipping attack.");
            FinishTurn();
            yield break;
        }

        CurrentState = BattleState.PerformingMultiHitAttack;
        attackingUnitForMultiHit = attacker;
        targetUnitForMultiHit = target;
        currentMultiHitAttackSkill = attackSkill;

        // Initialize lists at the start of the coroutine
        playerHitDodgedStatus = new List<bool>(new bool[attackSkill.hitWindows.Count]);
        playerHitParriedStatus = new List<bool>(new bool[attackSkill.hitWindows.Count]);
        successfulParryCount = 0;

        Debug.Log($"[DEBUG] Attacker: {attacker?.unitName ?? "Null"}");
        Debug.Log($"[DEBUG] Target: {target?.unitName ?? "Null"}");
        Debug.Log($"[DEBUG] Hit Windows Count: {attackSkill?.hitWindows?.Count.ToString() ?? "Null"}");
        Debug.Log($"[DEBUG] Parry Status List is Null? {playerHitParriedStatus == null}");
        Debug.Log($"[DEBUG] Dodge Status List is Null? {playerHitDodgedStatus == null}");

        if (!string.IsNullOrEmpty(attackSkill.animationTrigger))
        {
            attacker.TriggerAnimation(attackSkill.animationTrigger);
        }

        // Check for weakened status effect on the target ONCE
        float defenseModifier = 1.0f;
        if (target.ActiveStatusEffects.Any(e => e.statusEffectData.effectType == StatusEffectType.Weakened))
        {
            defenseModifier = 0.8f;
        }

        attackTimer = 0f;
        currentHitWindowIndex = 0;

        var validHitWindows = attackSkill.hitWindows.Where(w => w != null);
        float maxAnimationDuration = 0f;
        if (validHitWindows.Any())
        {
            maxAnimationDuration = validHitWindows.Max(w => w.windowEndTime);
        }

        // The entire while loop is now wrapped in a single, definitive check.
        if (playerAllies.Contains(target) && currentEnemies.Contains(attacker))
        {
            while (attackTimer < maxAnimationDuration + 0.5f)
            {
                attackTimer += Time.deltaTime;

                // Defensive check for null lists, in case of race conditions
                if (playerHitDodgedStatus == null || playerHitParriedStatus == null)
                {
                    Debug.LogError("Hit status lists are null during multi-hit attack! Re-initializing.");
                    playerHitDodgedStatus = new List<bool>(new bool[attackSkill.hitWindows.Count]);
                    playerHitParriedStatus = new List<bool>(new bool[attackSkill.hitWindows.Count]);
                    continue; // Skip this frame and try again
                }

                if (currentHitWindowIndex < attackSkill.hitWindows.Count)
                {
                    HitWindow currentWindow = attackSkill.hitWindows[currentHitWindowIndex];

                    if (currentWindow == null)
                    {
                        Debug.LogError($"Multi-hit attack for {attackSkill.skillName} has a null HitWindow at index {currentHitWindowIndex}! Please fix the ScriptableObject asset.");
                        FinishTurn();
                        yield break;
                    }

                    if (attackTimer >= currentWindow.windowStartTime && attackTimer < currentWindow.windowEndTime)
                    {
                        // Input check happens in Update.
                    }
                    else if (attackTimer >= currentWindow.windowEndTime && (!playerHitDodgedStatus[currentHitWindowIndex] && !playerHitParriedStatus[currentHitWindowIndex]))
                    {
                        int hitDamageValue = currentWindow.hitDamage;
                        int basePower = attackSkill.effects.FirstOrDefault(e => e.effectType == SkillEffectType.Damage)?.basePower ?? 0;
                        int calculatedDamage = (int)(hitDamageValue + attacker.Strength - (target.Endurance * defenseModifier));
                        if (calculatedDamage < 1) calculatedDamage = 1;

                        target.TakeDamage(calculatedDamage);
                        Debug.Log($"Failed to defend hit {currentHitWindowIndex + 1}. {target.unitName} took {calculatedDamage} damage!");
                        currentHitWindowIndex++;
                    }
                    else if (attackTimer >= currentWindow.windowEndTime && (playerHitDodgedStatus[currentHitWindowIndex] || playerHitParriedStatus[currentHitWindowIndex]))
                    {
                        Debug.Log($"Successfully defended hit {currentHitWindowIndex + 1}.");
                        if (playerHitParriedStatus[currentHitWindowIndex] && playerAllies.Contains(target))
                        {
                            int parrySelfDamage = 10;
                            target.TakeDamage(parrySelfDamage);
                            Debug.Log($"{target.unitName} successfully PARRIED hit {currentHitWindowIndex + 1}! Took {parrySelfDamage} minimal damage.");
                        }
                        currentHitWindowIndex++;
                    }
                }
                yield return null;
            }
        }

        Debug.Log($"Multi-hit attack by {attacker.unitName} concluded.");

        if (playerAllies.Contains(target) && successfulParryCount > 0)
        {
            Debug.Log($"{target.unitName} is counterattacking!");
            target.TriggerAnimation("ParryTrigger");
            int counterDamage = target.Strength * (1 + successfulParryCount);
            attacker.TakeDamage(counterDamage);
            Debug.Log($"{target.unitName} counterattacked for {counterDamage} damage!");
            yield return new WaitForSeconds(0.5f);
        }
        else if (playerAllies.Contains(attacker) && currentEnemies.Contains(target))
        {
            Debug.Log($"{attacker.unitName} completed their attack.");
        }

        attackingUnitForMultiHit = null;
        targetUnitForMultiHit = null;
        playerHitDodgedStatus = null;
        playerHitParriedStatus = null;
        successfulParryCount = 0;

        FinishTurn();
    }






    // Inside your BattleManager class, add these new methods:



    // Call this to move the highlight and set the current selected target

    private void SelectTarget(SkillTargetType targetType)
    {
        // Find the targeting information from the first effect in the list
        SkillEffect firstSkillEffect = currentSkillBeingExecuted?.effects?.FirstOrDefault();

        foreach (var target in possibleTargets)
        {
            if (target is Unit unit)
            {
                unit.UnitSpriteRenderer.color = Color.white;
            }
            else if (target is EnvironmentInteractable interactable)
            {
                interactable.SetHighlight(Color.blue);
            }
        }

        possibleTargets.Clear();
        

       

       

        switch (targetType)
        {
            case SkillTargetType.SingleEnemy:
                case SkillTargetType.AllEnemies:
                var enemies = currentEnemies.Where(u => u != null && u.CurrentHealth > 0).ToList();
                possibleTargets.AddRange(enemies);

                // --- NEW: Add revealed environmental objects ---
                var interactables = FindObjectsByType<EnvironmentInteractable>(FindObjectsSortMode.None);
                foreach (EnvironmentInteractable interactable in interactables)
                {
                    if (interactable.isRevealed)
                    {
                        possibleTargets.Add(interactable);
                    }
                }
                // --- END NEW ---
                break;
            case SkillTargetType.SingleAlly:
            case SkillTargetType.Self:
                case SkillTargetType.AllAllies:
                var allies = playerAllies.Where(u => u != null && u.CurrentHealth > 0).ToList();
                possibleTargets.AddRange(allies);

                // --- NEW: Add revealed environmental objects ---
                var allyInteractables = FindObjectsByType<EnvironmentInteractable>(FindObjectsSortMode.None);
                foreach (EnvironmentInteractable interactable in allyInteractables)
                {
                    if (interactable.isRevealed)
                    {
                        possibleTargets.Add(interactable);
                    }
                }
                // --- END NEW ---

                if (targetType == SkillTargetType.Self)
                {
                    possibleTargets = possibleTargets.Where(u => u == activePlayerUnit).ToList();
                }
                break;
            case SkillTargetType.Environment: // <-- NEW CASE
               
                break;
            default:
                  Debug.LogWarning($"Targeting for type {targetType} not implemented.");
                break;
        }

        Debug.Log($"SelectTarget() finished populating list. Found {possibleTargets.Count} targets.");
        if (possibleTargets.Count == 0)
        {
            Debug.LogWarning("No valid targets available for selection. Cancelling targeting.");
            CancelTargeting();
            return;
        }

       
        currentTargetIndex = 0;

        // Is this an "everyone" skill? If so, we highlight the whole group instead of a single target.
        isTargetingAllGroup = (targetType == SkillTargetType.AllEnemies || targetType == SkillTargetType.AllAllies);

        if (isTargetingAllGroup)
        {
            // Light up every valid target so the player can see the AoE will hit all of them.
            foreach (var target in possibleTargets)
            {
                if (target is Unit groupUnit)
                {
                    groupUnit.UnitSpriteRenderer.color = Color.yellow;
                }
                else if (target is EnvironmentInteractable groupInteractable)
                {
                    groupInteractable.SetHighlight(Color.yellow);
                }
            }
        }
        else
        {
            // Single-target: highlight just the current target (arrow keys cycle it).
            if (possibleTargets[currentTargetIndex] is Unit unitTarget)
            {
                unitTarget.UnitSpriteRenderer.color = Color.yellow;
            }
            else if (possibleTargets[currentTargetIndex] is EnvironmentInteractable interactableTarget)
            {
                interactableTarget.SetHighlight(Color.yellow);
            }
        }
    }


    // Call this method (e.g., from a button or input) to confirm the target



    // These two used to drive the turn directly. Now they just signal that the
    // current turn is finished; BattleLoop is the single thing that advances.
    // (Kept as-is so older call sites and any Inspector button hooks still work.)
    private void AdvanceTurn()
    {
        FinishTurn();
    }

    public void EndPlayerTurn()
    {
        Debug.Log("Player's actions completed.");
        FinishTurn();
    }

    // In BattleManager.cs

    private IEnumerator EnemyAction(Unit activeEnemy)
    {
        CurrentState = BattleState.Busy;

        // First, get a list of all living player allies.
        List<Unit> alivePlayerAllies = playerAllies.Where(u => u.CurrentHealth > 0).ToList();

        if (alivePlayerAllies.Count == 0)
        {
            Debug.Log("All player allies defeated. Enemy cannot act.");
            StartCoroutine(EndBattle(BattleState.BattleEnd));
            yield break;
        }

        // Select the skill first.
        Skill enemyAttackSkill = activeEnemy.UnitSkills.FirstOrDefault(s => s.effects.Any(e => e.effectType == SkillEffectType.Damage));
        if (enemyAttackSkill == null)
        {
            Debug.LogWarning($"{activeEnemy.unitName} has no damage skill configured. Skipping attack and ending turn.");
            yield break; // RunTurn ends the turn (calls OnTurnEnd) when this coroutine returns.
        }

        // Now, select the target.
        Unit enemyTarget = alivePlayerAllies[Random.Range(0, alivePlayerAllies.Count)];

        // Now, we can introduce the "thinking" time.
        Debug.Log($"{activeEnemy.unitName} is thinking...");
        yield return new WaitForSeconds(1.5f);

        // Double-check that the target is still valid after the pause.
        if (enemyTarget == null || enemyTarget.CurrentHealth <= 0)
        {
            Debug.LogWarning("Enemy's original target was defeated. Re-targeting.");
            alivePlayerAllies = playerAllies.Where(u => u.CurrentHealth > 0).ToList();
            if (alivePlayerAllies.Count == 0)
            {
                StartCoroutine(EndBattle(BattleState.BattleEnd));
                yield break;
            }
            enemyTarget = alivePlayerAllies[Random.Range(0, alivePlayerAllies.Count)];

            // If the new target is also null, there's a serious bug, so we exit.
            if (enemyTarget == null)
            {
                yield break;
            }
        }

        Debug.Log($"{activeEnemy.unitName} chose to use {enemyAttackSkill.skillName} on {enemyTarget.unitName}.");

        yield return StartCoroutine(ExecuteAttack(activeEnemy, enemyTarget, enemyAttackSkill));

        Debug.Log($"Enemy's turn complete ({activeEnemy.unitName}).");
    }

    public void HandlePlayerAction(string actionType)
    {
        if (CurrentState != BattleState.Playerturn) { Debug.Log("Not player's turn to act!"); return; }
       

        currentSkillBeingExecuted = null;
        currentItemBeingUsed = null;
        

        if (actionType == "Attack")
        {
          
            Debug.Log("Entered Targeting State for Basic Attack. Press Enter to confirm target.");
            PrepareTargeting(SkillTargetType.SingleEnemy);
        }
        else if (actionType == "Skill")
        {
            CurrentState = BattleState.SelectingSkill;
            if (actionCommandButtons != null) { actionCommandButtons.SetActive(false); }
            PopulateSkillSelectionPanel(activePlayerUnit);
            if (skillSelectionPanel != null) { skillSelectionPanel.SetActive(true); }
           
            Debug.Log("Entered Skill Selection. Choose a skill.");
        }
        else if (actionType == "Item")
        {
            CurrentState = BattleState.SelectingItem;
            if (itemSelectionPanel != null) { itemSelectionPanel.SetActive(true); }
            PopulateItemSelectionPanel();
            Debug.Log("Entered Item Selection. Choose an item.");
        }
        else if (actionType == "Interact")
        {
           

            
            if (actionCommandButtons != null) { actionCommandButtons.SetActive(false); }
            
            Debug.Log("Entered Environment Interaction State. Select an object to interact with.");
         
        }
        else
        {
            Debug.Log($"Action '{actionType}' not implemented yet.");
            if (actionMenuPanel != null) { actionMenuPanel.SetActive(true); }
        }
    }

    public void CancelItemSelection()
    {
        if (CurrentState != BattleState.SelectingItem) { Debug.Log("Not in item selection state to cancel!"); return; }
        Debug.Log("Item selection cancelled.");
        if (itemSelectionPanel != null) { itemSelectionPanel.SetActive(false); }
        CurrentState = BattleState.Playerturn;
        if (actionMenuPanel != null) { actionMenuPanel.SetActive(true); }
        currentItemBeingUsed = null;
    }

    public void CancelSkillSelection()
    {
        if (CurrentState != BattleState.SelectingSkill) { Debug.Log("Not in skill selection state to cancel!"); return; }
        Debug.Log("Skill selection cancelled.");
        if (skillSelectionPanel != null) { skillSelectionPanel.SetActive(false); }
        CurrentState = BattleState.Playerturn;
        ShowPlayerUI(true);
      
        
    }




    public void SelectAndExecuteSkill(Skill chosenSkill)
    {
        if (CurrentState != BattleState.SelectingSkill) return;
        if (chosenSkill == null) return;

     
        currentSkillBeingExecuted = chosenSkill;
        SkillEffect firstEffect = chosenSkill.effects.FirstOrDefault();

        if (firstEffect == null)
        {
            Debug.LogError($"Skill {chosenSkill.skillName} has no effects defined!");
            CurrentState = BattleState.Playerturn;
            return;
        }

        skillSelectionPanel.SetActive(false);
        actionCommandButtons.SetActive(true);

       

        if (firstEffect.targetType == SkillTargetType.Untargeted ||
         firstEffect.targetType == SkillTargetType.Environment)
        {
            // Only truly targetless skills fire immediately (Untargeted, Environment).
            StartCoroutine(PerformSkill(currentSkillBeingExecuted, null, activePlayerUnit));
        }
        else
        {
            // Everything else -- including AllEnemies / AllAllies -- goes through the targeting
            // step so the player gets a confirm (Enter) / cancel (Escape) prompt before it fires.
            // SelectTarget already fills the target list for the "All" types, and PerformSkill
            // re-expands to the whole group from the effect's targetType, so the AoE still hits
            // everyone -- but an accidental press can now be backed out of instead of executing instantly.
            StartCoroutine(StartTargetingCoroutine(firstEffect.targetType));
        }
    }


    public void SelectBasicAttack()
    {
        if (CurrentState != BattleState.Playerturn)
        {
            Debug.Log("Not player's turn to select an action!");
            return;
        }

        if (actionMenuPanel != null) { actionMenuPanel.SetActive(false); }



        

        currentSkillBeingExecuted = playerBasicAttackSkill;
       
        StartCoroutine(StartTargetingCoroutine(SkillTargetType.SingleEnemy));



    }

    // NEW: Coroutine to fade out a SpriteRenderer's alpha
    private IEnumerator FadeSpriteRenderer(SpriteRenderer spriteRenderer, float targetAlpha, float duration)
    {
        if (spriteRenderer == null) { Debug.LogError("FadeSpriteRenderer: Renderer reference is null!"); yield break; }

        Color startColor = spriteRenderer.color;
        Color targetColor = new Color(startColor.r, startColor.g, startColor.b, targetAlpha);

        float timer = 0f;
        while (timer < duration)
        {
            timer += Time.deltaTime;
            spriteRenderer.color = Color.Lerp(startColor, targetColor, timer / duration);
            yield return null;
        }
        spriteRenderer.color = targetColor;
    }



    private IEnumerator PerformSkill(Skill skill, Unit target, Unit caster)
    {
        SetBattleState(BattleState.Busy);

        if (!string.IsNullOrEmpty(skill.animationTrigger))
        {
            caster.TriggerAnimation(skill.animationTrigger);
        }
        yield return new WaitForSeconds(0.5f);

        // This is the main dispatching block for effects.
        // It processes each effect in the skill's list.
        foreach (var effect in skill.effects)
        {
            // --- NEW: Handle utility and untargeted effects FIRST ---
            if (effect.effectType == SkillEffectType.Utility)
            {
                if (effect.targetType == SkillTargetType.Environment)
                {
                    Debug.Log($"Performing Identify skill: {skill.skillName} with screen effects.");

                    // Darken the screen for the Identify effect.
                    if (screenDarkenPanel != null)
                    {
                        screenDarkenPanel.gameObject.SetActive(true);
                        yield return StartCoroutine(FadeScreen(screenDarkenPanel, 0.5f, 0.5f));
                    }

                    // Spawn the "eye" visual effect at screen center.
                    GameObject eyeInstance = null;
                    if (skill.visualEffectPrefab != null)
                    {
                        Vector3 screenCenterWorldPos = Camera.main.transform.position;
                        screenCenterWorldPos.z = 0f;
                        eyeInstance = Instantiate(skill.visualEffectPrefab, screenCenterWorldPos, Quaternion.identity);
                    }

                    float eyeAnimDuration = 1.5f;
                    yield return new WaitForSeconds(eyeAnimDuration);

                    // This is the core logic for the Identify skill.
                    EnvironmentInteractable[] interactables = FindObjectsByType<EnvironmentInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (EnvironmentInteractable interactable in interactables)
                    {
                        if (interactable.startsHidden && !interactable.isRevealed)
                        {
                            interactable.RevealInteractable();
                            interactable.SetHighlight(Color.blue);
                            Debug.Log($"Successfully revealed and highlighted {interactable.interactableName}.");
                        }
                    }

                    // Fade the screen back and clean up the eye visual.
                    if (screenDarkenPanel != null)
                    {
                        yield return StartCoroutine(FadeScreen(screenDarkenPanel, 0f, 0.5f));
                        screenDarkenPanel.gameObject.SetActive(false);
                    }
                    if (eyeInstance != null)
                    {
                        Destroy(eyeInstance);
                    }

                    FinishTurn();
                    // Since this skill doesn't need to apply any other effects, we can break from the loop.
                    yield break; // Exit the coroutine completely here.
                }
            }

            // --- END NEW: Handle utility and untargeted effects FIRST ---

            // Determine the target group for THIS specific effect.
            List<Unit> targetGroup = new List<Unit>();
            switch (effect.targetType)
            {
                case SkillTargetType.SingleEnemy:
                    if (target != null) targetGroup.Add(target);
                    break;
                case SkillTargetType.SingleAlly:
                case SkillTargetType.Self:
                    if (target != null) targetGroup.Add(target);
                    break;
                case SkillTargetType.AllEnemies:
                    targetGroup.AddRange(currentEnemies.Where(u => u != null && u.CurrentHealth > 0));
                    break;
                case SkillTargetType.AllAllies:
                    targetGroup.AddRange(playerAllies.Where(u => u != null && u.CurrentHealth > 0));
                    break;
            }

            // Apply the effect to the determined target group.
            foreach (var unit in targetGroup)
            {
                switch (effect.effectType)
                {
                    case SkillEffectType.Damage:
                        float defenseModifier = unit.ActiveStatusEffects.Any(e => e.statusEffectData.effectType == StatusEffectType.Weakened) ? 0.8f : 1.0f;
                        int damageDealt = (int)(effect.basePower + caster.Intelligence - (unit.Endurance * defenseModifier));
                        if (damageDealt < 1) damageDealt = 1;
                        unit.TakeDamage(damageDealt);
                        if (FloatingTextManager.Instance != null)
                        {
                            FloatingTextManager.Instance.ShowText(damageDealt.ToString(), unit.transform.position + Vector3.up, Color.red);
                        }
                        break;
                    case SkillEffectType.Heal:
                        unit.Heal(effect.basePower + caster.Intelligence);
                        if (FloatingTextManager.Instance != null)
                        {
                            FloatingTextManager.Instance.ShowText(effect.basePower.ToString(), unit.transform.position + Vector3.up, Color.green);
                        }
                        break;
                    // Buff/Debuff carry no numeric effect of their own; their entire job
                    // is the status effect applied just below.
                    case SkillEffectType.Buff:
                    case SkillEffectType.Debuff:
                        break;
                }

                // Apply a status effect for ANY effect type that specifies one.
                // This lets a single Damage effect (or Heal) ALSO inflict/grant a status,
                // e.g. "deal 100 damage AND apply Weakened", without needing a second effect.
                if (effect.statusEffectToApply != null)
                {
                    unit.ApplyStatusEffect(effect.statusEffectToApply);
                }
            }
        }

        yield return new WaitForSeconds(1f);

        // Clean up and end the turn.
        FinishTurn();
    }




    public void ConfirmTarget()
    {
        if (CurrentState != BattleState.Targeting)
        {
            Debug.Log("Not in targeting state to confirm target!");
            return;
        }

        if (possibleTargets == null || possibleTargets.Count == 0)
        {
            Debug.Log("No targets available to confirm!");
            CancelTargeting();
            return;
        }

        MonoBehaviour selectedTarget = possibleTargets[currentTargetIndex];
        currentSkillBeingExecuted = currentSkillBeingExecuted ?? playerBasicAttackSkill;

        if (currentSkillBeingExecuted == null)
        {
            Debug.Log("No skill or action is currently selected. Please choose a skill first.");
            CancelTargeting();
            return;
        }

        if (selectedTarget is Unit confirmedUnit)
        {
            // Check SP cost for the skill
            int spCost = currentSkillBeingExecuted.spCost;
            if (!activePlayerUnit.UseStamina(spCost))
            {
                Debug.Log($"Not enough SP ({spCost}) to use {currentSkillBeingExecuted.skillName}!");
                if (FloatingTextManager.Instance != null)
                {
                    FloatingTextManager.Instance.ShowText("Not enough SP!", activePlayerUnit.transform.position + Vector3.up * 1.5f, Color.yellow);
                }
                CancelTargeting();
                return;
            }

            // Call the skill-specific coroutine.
            StartCoroutine(PerformSkill(currentSkillBeingExecuted, confirmedUnit, activePlayerUnit));
        }
        else if (selectedTarget is EnvironmentInteractable confirmedInteractable)
        {
            // Check SP cost for the skill
            int spCost = currentSkillBeingExecuted.spCost;
            if (!activePlayerUnit.UseStamina(spCost))
            {
                Debug.Log($"Not enough SP ({spCost}) to use {currentSkillBeingExecuted.skillName}!");
                if (FloatingTextManager.Instance != null)
                {
                    FloatingTextManager.Instance.ShowText("Not enough SP!", activePlayerUnit.transform.position + Vector3.up * 1.5f, Color.yellow);
                }
                CancelTargeting();
                return;
            }

            // Call the environmental-specific coroutine.
            StartCoroutine(PerformEnvironmentalSkill(confirmedInteractable, currentSkillBeingExecuted, activePlayerUnit));
        }
        else
        {
            Debug.LogWarning("Confirmed target is not a recognized type. Cancelling turn.");
            CancelTargeting();
        }
        // --- END KEY LOGICAL SPLIT ---

        // Clear references after the action is initiated
        currentSkillBeingExecuted = null;
        currentItemBeingUsed = null;

        CleanUpTargets();
    }

    public void CancelTargeting()
    {
        if (CurrentState != BattleState.Targeting) { Debug.Log("Not in targeting state to cancel!"); return; }
        Debug.Log("Targeting cancelled.");

        foreach (var target in possibleTargets)
        {
            if (target is Unit unit)
            {
                unit.UnitSpriteRenderer.color = Color.white;
            }
            else if (target is EnvironmentInteractable interactable)
            {
                interactable.ClearHighlight();
            }
        }

        selectedTargetUnit = null;
        currentSkillBeingExecuted = null;

        possibleTargets.Clear();
        CurrentState = BattleState.Playerturn;
        if (actionMenuPanel != null) { actionMenuPanel.SetActive(true); }
        selectedTargetUnit = null;

        CleanUpTargets();
    }


    private IEnumerator EndBattle(BattleState finalState)
    {
        if (battleIsOver) yield break; // guard: only ever run the end sequence once
        battleIsOver = true;

        bool allEnemiesDefeated = currentEnemies.All(u => u.CurrentHealth <= 0);
        bool allPlayerAlliesDefeated = playerAllies.All(u => u.CurrentHealth <= 0);

        if (allEnemiesDefeated)
        {
            Debug.Log("VICTORY! All enemies defeated!");
        }
        else if (allPlayerAlliesDefeated)
        {
            Debug.Log("DEFEAT! All player allies defeated!");
        }
        else
        {
            Debug.Log("Battle ended prematurely or neither side fully defeated (e.g., flee, draw).");
        }
        CurrentState = finalState;
        Debug.Log($"Battle has ended! Result: {finalState}. Exiting battle in 3 seconds...");


        if (actionMenuPanel != null)
        {
            actionMenuPanel.SetActive(false);
        }

        if (activeTurnDisplayImage != null)
        {
            activeTurnDisplayImage.gameObject.SetActive(false);
        }


        if (selectedTargetUnit != null && selectedTargetUnit.UnitSpriteRenderer != null)
        {
            selectedTargetUnit.UnitSpriteRenderer.color = Color.white; // Reset color to default after battle ends
        }

        foreach (Unit unit in playerAllies.Concat(currentEnemies))
        {
            if (unit.CurrentHealth <= 0)
            {
                // Play death animation, then disable/destroy GameObject
                unit.TriggerAnimation("Death"); // Assuming a "Death" trigger
                yield return new WaitForSeconds(1.0f); // Wait for death animation
                unit.gameObject.SetActive(false); // Hide defeated unit
            }
        }
        yield return new WaitForSeconds(3f); // Wait for 3 seconds

        Debug.Log("Exiting battle sequence.");
      
    }


    // =========================================================================
    //  TURN SYSTEM (centralized)
    //  BattleLoop is the ONLY thing that decides whose turn it is. Every action
    //  (skill, item, enemy attack) simply calls FinishTurn() when it is done,
    //  and the loop moves on. This guarantees only ONE turn runs at a time,
    //  which is what fixes the "enemy acts while I'm still selecting" bug.
    // =========================================================================

    private IEnumerator BattleLoop()
    {
        while (!battleIsOver)
        {
            // Start of a new round: line every living unit up, fastest (Dexterity) first.
            turnOrder = battleUnits
                .Where(u => u != null && u.CurrentHealth > 0)
                .OrderByDescending(u => u.Dexterity)
                .ToList();

            foreach (Unit unit in turnOrder)
            {
                // A unit may have died earlier this round, or the battle may have ended.
                if (battleIsOver) yield break;
                if (unit == null || unit.CurrentHealth <= 0) continue;

                if (CheckBattleOver())
                {
                    yield return StartCoroutine(EndBattle(BattleState.BattleEnd));
                    yield break;
                }

                // Run this unit's ENTIRE turn and WAIT for it to fully finish
                // before even looking at the next unit.
                yield return StartCoroutine(RunTurn(unit));

                // Re-check after the turn, in case that action decided the battle.
                if (CheckBattleOver())
                {
                    yield return StartCoroutine(EndBattle(BattleState.BattleEnd));
                    yield break;
                }
            }
            // Fall through to the top for the next round.
        }
    }

    private IEnumerator RunTurn(Unit unit)
    {
        // Highlight whose turn it is.
        HighlightActiveUnitUI(unit);
        UpdateTurnDisplay(unit);

        // ---- START-OF-TURN STATUS EFFECTS (resolved BEFORE the unit acts) ----

        // Bleed: damage-over-time ticks at the start of the turn.
        ApplyStartOfTurnBleed(unit);
        if (unit.CurrentHealth <= 0)
        {
            unit.OnTurnEnd(); // still tick durations before leaving
            yield break;      // died to bleed -> skip the rest of the turn
        }

        // Prone: skip the whole turn, but STILL tick durations so it wears off.
        if (unit.ActiveStatusEffects.Any(e => e.statusEffectData.effectType == StatusEffectType.Proned))
        {
            Debug.Log($"{unit.unitName} is Prone and skips their turn!");
            if (FloatingTextManager.Instance != null)
            {
                FloatingTextManager.Instance.ShowText("Prone!", unit.transform.position + Vector3.up * 1.5f, Color.yellow);
            }
            yield return new WaitForSeconds(1f); // a beat so the skip is visible
            unit.OnTurnEnd();                    // tick durations -> Prone counts down
            yield break;
        }

        // ---- THE ACTUAL TURN ----
        turnComplete = false;

        if (playerAllies.Contains(unit))
        {
            // PLAYER: hand control to the UI, then wait until the player has
            // committed an action AND it has finished resolving.
            activePlayerUnit = unit;
            yield return new WaitForSeconds(0.5f); // brief pause for pacing
            SetBattleState(BattleState.Playerturn);
            ShowPlayerUI(true);
            Debug.Log($"{unit.unitName}'s Turn!");

            yield return new WaitUntil(() => turnComplete);
        }
        else
        {
            // ENEMY: run the AI coroutine to completion. When it returns, the turn is over.
            SetBattleState(BattleState.Enemyturn);
            ShowPlayerUI(false);
            Debug.Log($"{unit.unitName}'s Turn!");

            yield return StartCoroutine(EnemyAction(unit));
        }

        // ---- END OF TURN (owned solely by the loop) ----
        unit.OnTurnEnd();

        // Future: Handle other unit types (e.g., neutral, boss specific)
    }

    // Any action calls this to say "my turn is finished". The loop takes it from here.
    private void FinishTurn()
    {
        turnComplete = true;
    }

    // True when one whole side has been wiped out.
    private bool CheckBattleOver()
    {
        bool allEnemiesDead = currentEnemies.All(u => u == null || u.CurrentHealth <= 0);
        bool allAlliesDead = playerAllies.All(u => u == null || u.CurrentHealth <= 0);
        return allEnemiesDead || allAlliesDead;
    }

    private void HighlightActiveUnitUI(Unit unit)
    {
        foreach (var unitUI in allUnitUI)
        {
            if (unitUI != null && unitUI.nameText != null)
                unitUI.nameText.color = Color.white;
        }

        UnitUIReferences currentUnitUI = allUnitUI.Find(ui => ui != null && ui.nameText != null && ui.nameText.text == unit.unitName);
        if (currentUnitUI != null)
        {
            currentUnitUI.nameText.color = Color.yellow;
        }
    }

    private void ApplyStartOfTurnBleed(Unit unit)
    {
        foreach (var activeEffect in unit.ActiveStatusEffects)
        {
            if (activeEffect.statusEffectData.effectType == StatusEffectType.Bleed)
            {
                int bleedDamage = Mathf.RoundToInt(unit.MaxHealth * activeEffect.statusEffectData.damagePerTurnPercentage);
                Debug.Log($"{unit.unitName} is bleeding for {bleedDamage} damage.");
                unit.TakeDamage(bleedDamage);

                if (playerAllies.Contains(unit))
                {
                    unit.UpdateUI();
                }
            }
        }
    }



    // Change parameter from string unitName to Unit unit
    private void UpdateTurnDisplay(Unit unit)
    {
        if (activeTurnDisplayImage != null && unit != null)
        {
            activeTurnDisplayImage.sprite = unit.CurrentDisplaySprite; // Assign the unit's sprite
            activeTurnDisplayImage.gameObject.SetActive(true); // Ensure the image is visible
            Debug.Log($"Turn display updated to {unit.unitName}'s sprite."); // Corrected unitName
        }
        else if (activeTurnDisplayImage != null)
        {
            activeTurnDisplayImage.gameObject.SetActive(false); // Hide if no unit is active
        }
    }


    private void PopulateItemSelectionPanel()
    {
        if (itemSelectionPanel == null || itemSlotPrefab_UI == null)
        {
            Debug.LogError("ItemSelectionPanel or ItemSlotPrefab_UI not assigned!");
            return;
        }


        foreach (Transform child in itemSelectionPanel.transform)
        {
            Destroy(child.gameObject);
        }

        List<InventorySlot> playerInventory = InventoryManager.Instance.GetAllInventorySlots();


        if (playerInventory.Count == 0)
        {
            Debug.Log("Inventory is empty!");
            return;
        }

        foreach (InventorySlot slot in playerInventory)
        {
            if (slot.item == null || slot.quantity <= 0) continue;

            GameObject itemSlotGO = Instantiate(itemSlotPrefab_UI, itemSelectionPanel.transform);

            //Get references to the UI elements within the slot prefab

            Image iconImage = itemSlotGO.transform.Find("IconImage")?.GetComponent<Image>();
            TMP_Text nameText = itemSlotGO.transform.Find("NameText")?.GetComponent<TMP_Text>();
            TMP_Text quantityText = itemSlotGO.transform.Find("QuantityText")?.GetComponent<TMP_Text>();

            if (iconImage != null) iconImage.sprite = slot.item.icon;
            if (nameText != null) nameText.text = slot.item.itemName;
            if (quantityText != null) quantityText.text = $"x{slot.quantity}";

            // Link the button's OnClick event to a method that uses this item
            Button itemButton = itemSlotGO.GetComponent<Button>();
            if (itemButton != null)
            {
                // This uses a C# lambda function to capture the current 'slot.item' for the button click
                itemButton.onClick.AddListener(() => SelectItemToUse(slot.item));
            }
        }
    }


    private IEnumerator PerformItemEffect(Items item, Unit target, Unit user)

    {

        if (item == null)

        {

            Debug.LogError("Attempted to perform effect of a null item!");

            EndPlayerTurn(); // End turn to avoid stuck state

            yield break;

        }

        if (target == null && (item.targetType == SkillTargetType.SingleAlly || item.targetType == SkillTargetType.SingleEnemy || item.targetType == SkillTargetType.Self))

        {

            Debug.LogError($"Item {item.itemName} requires a target, but none was provided.");

            EndPlayerTurn(); // End turn to avoid stuck state

            yield break;

        }



        Debug.Log($"{user.unitName} is using {item.itemName} on {target.unitName}!");



        // --- Visual Effect (similar to skill) ---

        GameObject effectInstance = null;

        if (item.visualEffectPrefab != null && target != null) // Only for targeted effects

        {

            effectInstance = Instantiate(item.visualEffectPrefab, target.transform.position, Quaternion.identity);

            Debug.Log($"Item visual effect {item.visualEffectPrefab.name} instantiated at {target.unitName}'s position.");

        }

        yield return new WaitForSeconds(0.5f); // Simulate item use animation / effect start



        // --- Apply Item Effect based on Type ---

        switch (item.effectType)

        {

            case ItemEffectType.HealHp:

                target.Heal(item.effectAmount);

                Debug.Log($"{target.unitName} restored {item.effectAmount} HP with {item.itemName}. Current HP: {target.CurrentHealth}/{target.MaxHealth}");

                break;

            case ItemEffectType.HealSp:

                // Assuming you'll add a RestoreStamina or similar method to Unit.cs later

                // For now, we'll simulate by directly setting it

                // target.RestoreStamina(item.effectAmount);

                target.RestoreStamina(item.effectAmount);

                Debug.Log($"{target.unitName} restored {item.effectAmount} SP with {item.itemName}. Current SP: {target.CurrentStamina}/{target.StaminaStat}");

                break;

            // Add more cases for other ItemEffectTypes as needed (Buff, Debuff, Damage, etc.)

            case ItemEffectType.Damage:

                target.TakeDamage(item.effectAmount); // Item dealing damage (e.g., throwing a bomb)

                Debug.Log($"{target.unitName} took {item.effectAmount} damage from {item.itemName}. Current HP: {target.CurrentHealth}/{target.MaxHealth}");

                break;

            default:

                Debug.LogWarning($"ItemEffectType {item.effectType} not yet implemented for {item.itemName}.");

                break;

        }

        // --- End Item Effect ---



        yield return new WaitForSeconds(1f); // Wait after effect completion



        // Clean up visual effect instance

        if (effectInstance != null)

        {

            Destroy(effectInstance);

        }



        // --- Consume Item ---

        if (item.consumeOnUse)

        {

            InventoryManager.Instance.RemoveItem(item, 1);

            Debug.Log($"Consumed 1 {item.itemName}. Remaining: {InventoryManager.Instance.GetItemQuantity(item)}.");

        }



        // --- Check for Defeat (if item dealt damage) ---

        if (item.effectType == ItemEffectType.Damage && target != null && target.CurrentHealth <= 0)

        {

            EndPlayerTurn();

        }

        else

        {

            EndPlayerTurn(); // End player's turn after item use

        }

    }
    public void SelectItemToUse(Items selectedItem)

    {
      


        if (CurrentState != BattleState.SelectingItem)

        {

            Debug.Log("Not in item selection state to select item!");

            return;

        }



        if (selectedItem == null)

        {

            Debug.LogError("Selected item is null!");

            CancelItemSelection(); // Go back to menu if somehow null

            return;

        }



        Debug.Log($"Selected item: {selectedItem.itemName}.");



        // Hide the item selection panel

        if (itemSelectionPanel != null)

        {

            itemSelectionPanel.SetActive(false);

        }



        currentItemBeingUsed = selectedItem; // Store the item for later execution



        // --- Determine Next State (Targeting for most items) ---

        // For now, assume all consumable items are targeted (single ally, single enemy)

        if (selectedItem.targetType == SkillTargetType.SingleEnemy) // Using SkillTargetType enum for items too

        {

            CurrentState = BattleState.Targeting;

            Debug.Log($"Entered Targeting State for {selectedItem.itemName}. Select an enemy. (Press Enter to confirm current).");

            PrepareTargeting(SkillTargetType.SingleEnemy);

        }

        else if (selectedItem.targetType == SkillTargetType.SingleAlly || selectedItem.targetType == SkillTargetType.Self)

        {

            CurrentState = BattleState.Targeting;

            Debug.Log($"Entered Targeting State for {selectedItem.itemName}. Select an ally. (Press Enter to confirm current).");

            PrepareTargeting(SkillTargetType.SingleAlly);

        }

        else // For untargeted items (like a buff for whole party, or a key item)

        {

            CurrentState = BattleState.Busy;

            StartCoroutine(PerformItemEffect(currentItemBeingUsed, null, activePlayerUnit)); // Untargeted item, pass null for target

            currentItemBeingUsed = null;

        }

    }

    private IEnumerator FadeScreen(Image panel, float targetAlpha, float duration)

    {

        if (panel == null) { Debug.LogError("FadeScreen: Panel reference is null!"); yield break; }



        Color startColor = panel.color;

        Color targetColor = new Color(startColor.r, startColor.g, startColor.b, targetAlpha);



        float timer = 0f;

        while (timer < duration)

        {

            timer += Time.deltaTime;

            panel.color = Color.Lerp(startColor, targetColor, timer / duration);

            yield return null; // Wait for next frame

        }

        panel.color = targetColor; // Ensure final color is set precisely

    }


    private void CycleTarget(int direction)
    {
        // Clear highlight from previous target, checking for both Unit and EnvironmentInteractable
        if (possibleTargets.Count > 0)
        {
            if (possibleTargets[currentTargetIndex] is Unit oldUnit)
            {
                oldUnit.UnitSpriteRenderer.color = Color.white;
            }
            else if (possibleTargets[currentTargetIndex] is EnvironmentInteractable oldInteractable)
            {
                oldInteractable.SetHighlight(Color.blue);
            }
        }

        // Cycle to the next target
        currentTargetIndex = (currentTargetIndex + direction + possibleTargets.Count) % possibleTargets.Count;

        // Apply highlight to the new target
        if (possibleTargets[currentTargetIndex] is Unit newUnit)
        {
            newUnit.UnitSpriteRenderer.color = Color.yellow;
        }
        else if (possibleTargets[currentTargetIndex] is EnvironmentInteractable newInteractable)
        {
            newInteractable.SetHighlight(Color.yellow);
        }
    }





   
    public void ShowPlayerUI(bool isVisible)
    {
        // The main panel's active state is controlled here
        if (actionMenuPanel != null)
        {
            actionMenuPanel.SetActive(isVisible);
        }

        if (actionCommandButtons != null)
        {
            actionCommandButtons.SetActive(isVisible);
        }

        if (skillSelectionPanel != null)
        {
            skillSelectionPanel.SetActive(false);
        }

       
      
    }

    
    private void PopulateSkillSelectionPanel(Unit unit)
    {
        // First, clear any old buttons from the panel
        foreach (Transform child in skillSelectionPanel.transform)
        {
            Destroy(child.gameObject);
        }

        // Get the skills for the active unit, up to a max of 8
        var skillsToDisplay = unit.UnitSkills.Take(8).ToList();

        Debug.Log($"Populating skill panel for {unit.unitName}. Found {skillsToDisplay.Count} skills.");

        // Loop through the unit's skills and create a button for each one
        foreach (Skill skill in skillsToDisplay)
        {
            // Instantiate a new button from your prefab
            GameObject skillButtonGO = Instantiate(skillButtonPrefab, skillSelectionPanel.transform);

            // Get the text component and set the button's name
            TMP_Text nameText = skillButtonGO.GetComponentInChildren<TMP_Text>();
            if (nameText != null)
            {
                nameText.text = skill.skillName;
            }

            // Get the button component and assign its onClick event
            Button button = skillButtonGO.GetComponent<Button>();
            if (button != null)
            {
                // Assign a listener that calls a method to use this skill
                button.onClick.AddListener(() => SelectAndExecuteSkill(skill));
            }
        }
    }




    private IEnumerator InitializeBattle()
    {
        // Wait a frame to ensure all other scripts' Awake/Start methods have run
        yield return null;

        Debug.Log("Initializing battle...");

        SetBattleState(BattleState.Start);
        skillSelectionPanel.SetActive(false);
        itemSelectionPanel.SetActive(false);

        // --- MOVE UNIT INSTANTIATION LOGIC HERE ---
        battleUnits.Clear();
        playerAllies.Clear();
        currentEnemies.Clear();
        allUnitUI.Clear();

        // Decide which player prefabs to spawn:
        //  - If a persistent PartyManager exists and has a roster, use it (this is the overworld -> battle handoff).
        //  - Otherwise fall back to this BattleManager's Inspector list, so pressing Play directly still works.
        List<Unit> playerPrefabs;
        if (PartyManager.Instance != null && PartyManager.Instance.PartyMembers.Count > 0)
        {
            playerPrefabs = new List<Unit>(PartyManager.Instance.PartyMembers);
            Debug.Log($"Loading player party from PartyManager ({playerPrefabs.Count} member(s)).");
        }
        else
        {
            playerPrefabs = initialPlayerAllies.Select(setup => setup.unitPrefab).ToList();
            Debug.Log("No PartyManager roster found; using BattleManager's Inspector list (test fallback).");
        }

        // Enemies always come from this battle's own Inspector list.
        List<Unit> enemyPrefabs = initialEnemies.Select(setup => setup.unitPrefab).ToList();

        // Spawn each side, capped to the number of battlefield slots available for that side.
        SpawnBattleUnits(playerPrefabs, playerAllies, playerUIPanelParent, playerSlotPositions.Length, "Player party");
        SpawnBattleUnits(enemyPrefabs, currentEnemies, enemyUIPanelParent, enemySlotPositions.Length, "Enemy party");

        // Add all active units to the battleUnits list for turn order sorting
        battleUnits.AddRange(playerAllies);
        battleUnits.AddRange(currentEnemies);
        // --- END OF UNIT INSTANTIATION LOGIC ---

        // Check if there are any units before attempting to assign positions
        if (battleUnits.Count == 0)
        {
            Debug.LogError("No units found for battle. Ending battle.");
            yield break; // Exit the coroutine if no units are present
        }

        // Correctly assign initial positions to the units
        AssignUnitPositions(playerAllies, playerSlotPositions, true);
        AssignUnitPositions(currentEnemies, enemySlotPositions, false);

        turnOrder = battleUnits.OrderByDescending(unit => unit.Dexterity).ToList();


       

        Debug.Log("Battle setup complete. Starting the battle loop.");

        StartCoroutine(BattleLoop());
    }

    // Spawns units from a setup list into a destination list, but never more than slotCount
    // (the number of battlefield positions for that side). This is the hard cap that stops a party
    // of five from spawning a fifth member with nowhere to stand -- the "max of four" guard.
    // Stats always come from each prefab's own BaseStats, so there's no second stat source to sync.
    private void SpawnBattleUnits(List<Unit> prefabs, List<Unit> destination, Transform uiParent, int slotCount, string sideLabel)
    {
        if (prefabs.Count > slotCount)
        {
            Debug.LogWarning($"{sideLabel}: {prefabs.Count} units listed but only {slotCount} slots exist. " +
                             $"Only the first {slotCount} will be spawned.");
        }

        // Stop as soon as we've filled every slot, even if more entries remain in the list.
        for (int i = 0; i < prefabs.Count && destination.Count < slotCount; i++)
        {
            Unit prefab = prefabs[i];
            if (prefab == null)
            {
                Debug.LogWarning($"{sideLabel}: entry {i} has no prefab assigned. Skipping it.");
                continue;
            }

            Unit newUnit = Instantiate(prefab);

            if (newUnit.BaseStats == null)
            {
                Debug.LogWarning($"{sideLabel}: prefab '{prefab.name}' has no BaseStats assigned. Skipping it.");
                Destroy(newUnit.gameObject);
                continue;
            }

            // Initialize from the prefab's own stats (single source of truth) at full HP/stamina.
            newUnit.InitializeUnit(newUnit.BaseStats,
                newUnit.BaseStats.baseHealth + (newUnit.BaseStats.baseConstitution * 5),
                newUnit.BaseStats.baseStamina);
            destination.Add(newUnit);

            UnitUIReferences ui = InstantiateUnitUI(newUnit, uiParent);
            newUnit.SetUIReferences(ui);
            allUnitUI.Add(ui);
        }
    }

    public Transform GetUnitStatusIconContainer(Unit unit)
    {
        if (unit != null && unit.MyUI != null)
        {
            return unit.MyUI.statusIconContainer;
        }

        Debug.LogWarning("GetUnitStatusIconContainer: The provided unit is null or has no UI references set.");
        return null;
    }



    private UnitUIReferences InstantiateUnitUI(Unit unit, Transform parentTransform)
    {
        if (unitStatusPanelPrefab == null || parentTransform == null)
        {
            Debug.LogError("UI Prefab or Parent Transform is not assigned!");
            return null;
        }

        GameObject newUI = Instantiate(unitStatusPanelPrefab, parentTransform);
        UnitUIReferences references = new UnitUIReferences();

        references.uiRoot = newUI;

        // Check if UnitRowPanel exists
        Transform unitRowPanel = newUI.transform.Find("UnitRowPanel");
        if (unitRowPanel == null)
        {
            Debug.LogError("Could not find 'UnitRowPanel' in the UI prefab!");
            return null;
        }

        // Check for NameText
        Transform nameTextTransform = unitRowPanel.Find("NameText");
        if (nameTextTransform != null)
        {
            references.nameText = nameTextTransform.GetComponent<TMP_Text>();
        }
        else
        {
            Debug.LogError("Could not find 'NameText' in the UnitRowPanel!");
            return null;
        }

            // Check for Bars Container
            Transform barAndIconContainer = unitRowPanel.Find("BarAndIconContainer");
        if (barAndIconContainer != null)
        {
            Transform barsContainer = barAndIconContainer.Find("Bars Container");

            if (barsContainer != null)
            {
                Transform hpBarParent = barsContainer.Find("HPBarParent");
                if (hpBarParent != null)
                {
                    // Check for Background
                    Transform hpBackground = hpBarParent.Find("Background");
                    if (hpBackground != null)
                    {
                        // Check for Fill
                        Transform hpFillTransform = hpBackground.Find("Fill");
                        if (hpFillTransform != null)
                        {
                            references.hpFill = hpFillTransform.GetComponent<Image>();
                        }

                        // You have to find the correct name for the text object!
                        // It is not "Image".
                        Transform hpTextTransform = hpBackground.Find("HPValueText"); // Assuming "HPValueText" is the correct name
                        if (hpTextTransform != null)
                        {
                            references.hpValueText = hpTextTransform.GetComponent<TMP_Text>();
                        }
                    }
                }
                else
                {
                    Debug.LogError("Could not find 'HPBarParent' in the Bars Container!");
                    return null;
                }

                // Check for SPBarParent

                Transform spBarParent = barsContainer.Find("SpBarParent ");
                Debug.Log($"Found SPBarParent: {spBarParent != null}");
                if (spBarParent != null)
                {
                    // STEP 5: Check Background.
                    Transform spBackground = spBarParent.Find("Background");
                    Debug.Log($"Found SP Background: {spBackground != null}");
                    if (spBackground != null)
                    {
                        // STEP 6: Check Fill.
                        Transform spFillTransform = spBackground.Find("Fill");
                        Debug.Log($"Found SP Fill: {spFillTransform != null}");
                        if (spFillTransform != null)
                        {
                            references.spFill = spFillTransform.GetComponent<Image>();
                        }

                        // STEP 7: Check SPValueText.
                        Transform spValueTextTransform = spBackground.Find("SPValueText");
                        Debug.Log($"Found SPValueText: {spValueTextTransform != null}");
                        if (spValueTextTransform != null)
                        {
                            references.spValueText = spValueTextTransform.GetComponent<TMP_Text>();
                        }
                    }
                }
                else
                {
                    Debug.LogError("Could not find 'SpBarParent' in the Bars Container!");
                    return null;
                }
            }
            else
            {
                Debug.LogError("Could not find 'Bars Container' in the BarAndIconContainer!");
                return null;
            }
            // Check for HPBarParent
           

        }
        else
        {
            Debug.LogError("Could not find 'BarAndIconContainer' in the UnitRowPanel!");
            return null;
        }

            // Check for StatusIconContainer
            Transform statusIconContainerTransform = barAndIconContainer.Find("StatusIconContainer");
        if (statusIconContainerTransform != null)
        {
            references.statusIconContainer = statusIconContainerTransform;
        }

        // Set the unit's name only if the nameText component was successfully found.
        if (references.nameText != null)
        {
            references.nameText.text = unit.unitName;
        }

        return references;
    }







    // And declare the coroutines to resolve the compiler errors
private IEnumerator PerformEnvironmentalSkill(EnvironmentInteractable target, Skill skillUsed, Unit user)
{
    
        EnvironmentInteractionOutcome outcome = interactionDatabase.FindInteractionOutcome(target.uniqueID, skillUsed);
       

        if (outcome == null)
        {
            // If no interaction rule is found, the action fails.
            StartCoroutine(InvalidEnvironmentalAction());
            yield break;
        }

        SetBattleState(BattleState.Busy);
        Debug.Log($"Performing environmental skill on {target.interactableName} with outcome: {outcome.flavorText}");

        if (outcome.visualEffectPrefab != null)
    {
        GameObject vfx = Instantiate(outcome.visualEffectPrefab, target.transform.position, Quaternion.identity);
        Destroy(vfx, 2.0f);
    }
    if (outcome.audioClip != null)
    {
        AudioSource.PlayClipAtPoint(outcome.audioClip, Camera.main.transform.position);
    }
    if (!string.IsNullOrEmpty(outcome.flavorText))
    {
        Debug.Log(outcome.flavorText);
    }
    
   if (outcome.effects != null)
        {
            foreach (var effect in outcome.effects) // <-- Loop through all effects in the outcome
            {
                List<Unit> targetUnits = new List<Unit>(); // A new list for each effect

                switch (effect.targetType) // <-- Use the target type from the individual effect
                {
                    case SkillTargetType.AllEnemies:
                        targetUnits.AddRange(currentEnemies.Where(u => u != null && u.CurrentHealth > 0));
                        break;
                    case SkillTargetType.AllAllies:
                        targetUnits.AddRange(playerAllies.Where(u => u != null && u.CurrentHealth > 0));
                        break;
                    case SkillTargetType.SingleEnemy:
                        var aliveEnemies = currentEnemies.Where(u => u != null && u.CurrentHealth > 0).ToList();
                        if (aliveEnemies.Any())
                        {
                            targetUnits.Add(aliveEnemies[Random.Range(0, aliveEnemies.Count)]);
                        }
                        break;
                    case SkillTargetType.SingleAlly:
                        var aliveAllies = playerAllies.Where(u => u != null && u.CurrentHealth > 0).ToList();
                        if (aliveAllies.Any())
                        {
                            targetUnits.Add(aliveAllies[Random.Range(0, aliveAllies.Count)]);
                        }
                        break;
                    case SkillTargetType.Self:
                        if (user != null)
                        {
                            targetUnits.Add(user);
                        }
                        break;
                    default:
                        Debug.LogWarning($"Environmental effect has an unsupported or unhandled target type: {effect.targetType}.");
                        break;
                }



                // Now, apply the effect to the units found in this specific loop
                foreach (var unit in targetUnits)
                {

                    switch (effect.effectType)
                    {
                        case SkillEffectType.Damage:
                            int damageDealt = (int)(effect.basePower + user.Intelligence - unit.Endurance);
                            if (damageDealt < 1) damageDealt = 1;
                            unit.TakeDamage(damageDealt);
                            if (FloatingTextManager.Instance != null)
                            {
                                FloatingTextManager.Instance.ShowText(damageDealt.ToString(), unit.transform.position + Vector3.up, Color.red);
                            }
                            break;
                        case SkillEffectType.Heal:
                            unit.Heal(effect.basePower + user.Intelligence);
                            if (FloatingTextManager.Instance != null)
                            {
                                FloatingTextManager.Instance.ShowText(effect.basePower.ToString(), unit.transform.position + Vector3.up, Color.green);
                            }
                            break;
                        case SkillEffectType.Buff:
                        case SkillEffectType.Debuff:
                            if (effect.statusEffectToApply != null)
                            {
                                unit.ApplyStatusEffect(effect.statusEffectToApply);
                            }
                            break;
                    }
                }
            }
        }

        // Finish the interaction: notify the object, pause, then end the turn.
        target.OnInteractionComplete();

        yield return new WaitForSeconds(1.5f);

        FinishTurn();
    }

    private IEnumerator InvalidEnvironmentalAction()
    {
        // This method will be fleshed out later as well.
        Debug.Log("But nothing happened...");
        yield return new WaitForSeconds(1.0f);
        EndPlayerTurn();
    }

    public void PrepareTargeting(SkillTargetType targetType)
    {
        if (actionMenuPanel != null) actionMenuPanel.SetActive(false);

        // This is the key: we transition to the Targeting state with a delay,
        // and then call SelectTarget after the transition is complete.
        StartCoroutine(TransitionToStateWithDelay(BattleState.Targeting, 0.2f, () => {
            SelectTarget(targetType);
        }));
    }

    private IEnumerator StartTargetingCoroutine(SkillTargetType targetType)
    {
        SetBattleState(BattleState.Busy);

        yield return new WaitForSeconds(0.5f);

        SetBattleState(BattleState.Targeting);

        SelectTarget(targetType);
    }

    private void CleanUpTargets()
    {
        isTargetingAllGroup = false; // Clear the AoE-aim flag whenever targeting ends (confirm or cancel).

        if (possibleTargets == null || possibleTargets.Count == 0) return;

        foreach (var target in possibleTargets)
        {
            if (target is Unit unit)
            {
                unit.UnitSpriteRenderer.color = Color.white;
            }
            else if (target is EnvironmentInteractable interactable)
            {
                interactable.ClearHighlight();
            }
        }
        possibleTargets.Clear();
    }

    public void SelectSkillAction()
    {
        if (CurrentState != BattleState.Playerturn)
        {
            Debug.Log("Not player's turn to select a skill!");
            return;
        }

        CurrentState = BattleState.SelectingSkill;
        if (actionCommandButtons != null) { actionCommandButtons.SetActive(false); }
        PopulateSkillSelectionPanel(activePlayerUnit);
        if (skillSelectionPanel != null) { skillSelectionPanel.SetActive(true); }
        Debug.Log("Entered Skill Selection. Choose a skill.");
    }
}
