# AlterSecond — Design & Development Doc

> Living document. Claude maintains this. At the start of a new conversation, say "read the design doc"
> and Claude will re-read this file to get back up to speed instead of you re-pasting everything.
> Last updated: 2026-07-02 (turn-order restructure completed; re-apply guard documented)

---

## 1. What the game is

AlterSecond is a **turn-based RPG** built in Unity (C#) with an action-timing layer on top:
players can **dodge** and **parry** incoming hits in real time during enemy attacks.

Core pillars:

- **Turn-based combat** with a speed-ordered turn queue (by Dexterity).
- **Dodge / parry** timing windows during multi-hit attacks (press A to dodge, P to parry).
- **Status effects** (Bleed, Weakened, Prone, and more to come), authored as ScriptableObjects.
- **Elemental magic typings** — fire, water, wind, etc. *(planned, not built yet)*.
- **The "Identify" mechanic** — the game's signature feature. A character spends their turn to
  scan the battlefield, revealing interactable environment objects (e.g. a rock). The player can
  then use a skill, item, or basic attack **on that object**. Most combinations do nothing and waste
  the turn, but specific, authored combinations trigger unique effects (e.g. basic-attacking a
  revealed rock launches it at an enemy for damage + a status effect). This is data-driven through
  an Environment Interaction Database.
- **Party system** — up to four party members are instantiated into fixed battlefield slots. Built
  now so that, later, whoever is in the party in the overworld carries into battle at set positions.

Longer-term direction: an **overworld** that transitions seamlessly into battle.

---

## 2. Characters (current)

- **Lia** — has the Identify skill. Party member.
- **Luka** — second party member currently on the field.
- Enemy units (generic for now).

Stats are authored as `CharacterStats` ScriptableObjects (LiaStats, LukaStats, AilStats, etc.).

---

## 3. How the code is organized

```
Assets/Scripts/
├── ManagerScripts/
│   ├── BattleManager.cs      ← the brain of combat (currently ~2,150 lines — too big, see §5)
│   ├── InventoryManager.cs    ← player inventory (singleton)
│   ├── PartyManager.cs        ← persistent party roster (singleton, DontDestroyOnLoad) — overworld→battle seam
│   └── FloatingTextManager.cs ← spawns floating damage/heal numbers
├── Stats Scripts/
│   ├── Unit.cs               ← per-character runtime: HP/SP, stats, status effects, damage/heal
│   ├── CharacterStats.cs     ← ScriptableObject: base stat template per character
│   └── *.asset               ← Lia/Luka/Ail stat assets
├── Skills/
│   ├── Skill.cs              ← ScriptableObject definition + SkillEffect / HitWindow / enums
│   └── *.asset               ← individual skill assets (BasicAttack, Heal, Identify, Blast, etc.)
├── Status Effect/
│   ├── StatusEffect.cs       ← ScriptableObject: an effect (Bleed, Weakened, Proned)
│   └── *.asset               ← individual status assets
├── Environment/
│   ├── EnvironmentInteractable.cs      ← a scannable/interactable object on the field
│   ├── EnvironmentInteractionData.cs   ← one interaction rule (object + skill → outcome)
│   ├── EnvironmentInteractionDatabase.cs
│   └── ScriptableObjects/Interaction Database.asset
├── Item/
│   └── Items.cs              ← ScriptableObject: consumable/usable items
├── Text/
│   └── FloatingText.cs       ← the floating-number component
└── Debug/
    └── DebugNumber.cs
```

**Data design (this part is good):** Skills, StatusEffects, CharacterStats, and Items are all
ScriptableObjects. That's exactly the right pattern for tweaking values, typings, and effects in the
Unity Inspector without touching code. Keep this approach as new content is added.

---

## 4. Key systems — how they currently work

### Turn flow
- `InitializeBattle()` (coroutine) spawns player allies and enemies from `initialPlayerAllies` /
  `initialEnemies`, builds their UI, assigns slot positions, then sorts everyone into `turnOrder`
  by Dexterity (descending).
- `StartNextTurn()` picks `turnOrder[activeUnitIndex]` and either shows the player action menu or
  launches `EnemyAction()`. `AdvanceTurn()` increments the index and calls `StartNextTurn()` again.
- `BattleState` enum gates input in `Update()` (Targeting, SelectingSkill, SelectingItem, etc.).

### Dodge / parry (multi-hit)
- Skills flagged `isMultiHit` carry a list of `HitWindow`s (start time, end time, damage).
- During `PerformMultiHitAttack`, `Update()` watches for A (dodge) / P (parry) key presses inside the
  active window. Successful parries build a counterattack; unblocked hits deal damage.

### Status effects
- `StatusEffect` SO defines type (Bleed/Weakened/Proned), duration, stat modifiers, and
  damage-per-turn %.
- `Unit` holds `ActiveStatusEffect`s, applies stat modifiers through its stat getters (Strength,
  Intelligence, Endurance, Dexterity), and counts durations down in `OnTurnEnd()`.
- Bleed damage and the Prone check are evaluated at the start of a unit's turn in `RunTurn` (moved
  out of the old `StartNextTurn()` during the turn-order restructure).
- `ApplyStatusEffect` guards against re-applying an already-active effect: the `blockReapplyIfActive`
  flag on each `StatusEffect` decides whether a re-apply is ignored (e.g. Prone) or refreshes the
  timer (e.g. Bleed). See §5-B2.

### Identify / environment
- The Identify skill (a `Utility` effect targeting `Environment`) reveals hidden
  `EnvironmentInteractable`s on the field.
- Acting on a revealed object routes to `PerformEnvironmentalSkill()`, which looks up an outcome in
  the `EnvironmentInteractionDatabase` by object ID + skill. No matching rule → "but nothing
  happened" and the turn is spent.

---

## 5. Known issues & root causes (Claude's findings — 2026-07-02)

### A. Turn-order race: enemy/player can act during someone else's turn — ✅ FIXED (2026-07-02)
**Was:** turn flow spread across ~15 methods that each set `CurrentState` by hand and fired
`StartCoroutine` calls, so two turns could partially overlap.
**Fix:** replaced `StartNextTurn`/`AdvanceTurn` with a single authoritative `BattleLoop()` coroutine.
Each round it lines up living units by Dexterity and runs each unit's turn to *full completion*
(`RunTurn`) before starting the next — so only one turn is ever active. Actions no longer advance the
turn themselves; they call a single `FinishTurn()` signal and the loop takes over. `EndPlayerTurn`
and `AdvanceTurn` were kept as thin shims that call `FinishTurn()` so old call sites / Inspector
button hooks still work. `EndBattle` is now guarded by a `battleIsOver` flag so it runs only once.

### B. Prone status doesn't skip a turn — ✅ FIXED (2026-07-02)
Both underlying bugs resolved by the restructure: start-of-turn effects (Bleed, then Prone) are now
checked in `RunTurn` **before** the unit acts, and the Prone branch calls `OnTurnEnd()` so the
duration actually counts down and the effect wears off. A "Prone!" floating text now shows on skip.

### (Behavior note from the restructure)
Status-effect durations now tick at the **end** of a unit's turn (after it acts), which is the
standard RPG behavior. Previously the old code decremented them at turn start, before acting. This
means buffs/debuffs now last for their full intended number of the unit's actions.

### B2. Re-applying the same status effect — ✅ HANDLED (authorable per effect)
`ApplyStatusEffect` (in `Unit.cs`) now checks whether an effect of the **same `effectType`** is
already active before adding a new one:
- A new authorable flag `blockReapplyIfActive` on the `StatusEffect` ScriptableObject
  (`StatusEffect.cs`) controls the behavior — it's a checkbox in the Inspector, set per effect.
- If the effect is already active **and** `blockReapplyIfActive` is checked → the call returns early:
  no refresh, no stack. This stops effects like **Prone** from being chained forever to keep a unit
  permanently locked down.
- If already active and the flag is unchecked → the effect **refreshes** (`turnsRemaining` resets to
  full duration). This is the default for stackable/refreshable effects like Bleed.
- If not active → a brand-new `ActiveStatusEffect` is added.

This is a good example of the ScriptableObject pattern paying off: the "can this be re-applied?"
rule is data, authored per effect in the Inspector, not hard-coded per effect type.

### C. Party instantiation — ✅ STAGE 1 DONE (2026-07-02, follow-up session)
Setup: one prefab per character (PlayerUnit/Lia, Luka), each prefab carrying its own `BaseStats` SO.
4 player slots, 3 enemy slots (`playerSlotPositions` / `enemySlotPositions`, `Vector3[]`).

**The old workaround:** `BattleUnitSetup` stored a `characterStatsSO` *in addition to* the prefab's own
`BaseStats`, so units were initialized twice from two sources that had to be kept in sync by hand (and
could mismatch: max HP from one source, starting HP from the other).

**Stage 1 fix (code):**
- `BattleUnitSetup` reduced to just `unitPrefab`; stats now come solely from the prefab's `BaseStats`.
- New `SpawnBattleUnits(setups, destination, uiParent, slotCount, sideLabel)` helper replaces the two
  duplicate spawn loops. It **hard-caps each side to its slot count** (the "max of four" guard) and
  skips/warns on missing prefab or missing `BaseStats` instead of throwing a null-reference error.
- The "jumbled positions when adding a 3rd/4th unit" was **empty slot data**, not a code bug: the
  positioning code was correct; the unused `Vector3` slots were left at default `(0,0,0)`. Fix is in
  the Inspector — fill every slot you use, and size the enemy array to the real count (3).

**Stage 2 — ✅ DONE (2026-07-03): overworld-ready party roster.** Added `PartyManager.cs` — a persistent
singleton (`DontDestroyOnLoad`, same pattern as `InventoryManager`) that holds the party roster as a list
of character prefabs. API: `PartyMembers` (read-only), `AddMember` / `RemoveMember` / `SetParty` /
`ClearParty`, capped at `maxPartySize` (default 4), no duplicates.

BattleManager's `InitializeBattle` now chooses the player prefabs like this:
- If `PartyManager.Instance` exists AND its roster is non-empty → spawn from the roster (the overworld ->
  battle handoff).
- Otherwise → fall back to the Inspector `initialPlayerAllies` list, so pressing Play directly in the
  battle scene still works for testing.

`SpawnBattleUnits` was generalized to take a `List<Unit>` prefab list (was `List<BattleUnitSetup>`), which
is the common denominator between the roster and the Inspector list. `BattleUnitSetup` remains (now a thin
`{ Unit unitPrefab }` wrapper) only as the element type of the Inspector `initialPlayerAllies` /
`initialEnemies` lists, to avoid re-touching that Inspector data.

**Testing the roster now (no overworld yet):** drop a `PartyManager` GameObject into the battle scene and
drag character prefabs into its `Party Members` list; or add none and the fallback path runs. Future: the
overworld scene owns the PartyManager and fills the roster before loading battle. A future extension point
is carrying per-member runtime state (current HP, level) rather than re-initializing to full each battle.

### D. Smaller things noticed — mostly ✅ DONE (2026-07-03)
- ~~Garbled whitespace characters~~ ✅ Verified clean: a byte scan for non-ASCII across **all** scripts
  found nothing. This was already resolved in a prior session.
- ~~Leftover `DIAGNOSTIC` logs and dead commented code~~ ✅ Removed: 10 `Debug.Log("DIAGNOSTIC: ...")`
  lines, ~20 stray `// Inside BattleManager.cs` paste-scaffold comments, and misleading
  `// ... your existing code goes here ...` placeholders (rewritten as accurate section labels).
  Also removed the unused `activeUnitIndex` field and the never-called `CheckWinLossCondition()` method.
  BattleManager went from 2,278 → 2,224 lines; brace/paren balance verified after edits.
- Single-hit vs multi-hit turn-advance: unified by the issue-A restructure (both now call `FinishTurn()`
  and let `BattleLoop` advance). Considered resolved.
- **Deferred (Silva's call, 2026-07-03):** splitting BattleManager into `partial class` files. The file
  is clean and working at 2,224 lines; the split is pure organization, so it's parked as a future task
  to revisit when the file grows or navigation becomes painful. Proposed partition (for when we do it):
  Core / Targeting / Actions / Enemy / Items / Environment / UI.
- ~~Open question: is `SelectBasicAttack()` dead code?~~ ✅ Resolved (2026-07-03): the Attack button's
  OnClick() is wired to `SelectBasicAttack()`, so it is **live — keep it.** (Note: this means the Attack
  button uses the `StartTargetingCoroutine` path; `HandlePlayerAction("Attack")` is a separate/parallel
  entry point still used conceptually. Not worth reconciling now.)

### E. Targeting fixes — ✅ FIXED (2026-07-02, follow-up session)
Three combat-input issues found and fixed while playtesting:
- **Basic attack (and item targeting) couldn't select a target.** Root cause: `TransitionToStateWithDelay`
  accepted an `onComplete` callback but never invoked it, so `PrepareTargeting` entered the Targeting
  state without ever calling `SelectTarget` to build the target list. Fixed by adding
  `onComplete?.Invoke()` after the state change. This path is used by basic attack and by item
  targeting, so both are fixed.
- **Basic attack dealt no damage** — this one was *data*, not code: the BasicAttack skill asset's
  `Effects` list / `Player Basic Attack Skill` field were misconfigured in the Inspector. Damage only
  fires when an effect is `effectType = Damage` **and** `targetType = SingleEnemy`. Resolved in the
  Inspector. (Note: `PerformSkill` damage uses `caster.Intelligence`, not `Strength` — odd for a
  physical basic attack; flagged for a possible later tweak.)
- **AoE skills (AllEnemies/AllAllies) fired instantly with no confirm.** Now routed through the
  targeting step so the player can confirm (Enter) or cancel (Escape). Added an `isTargetingAllGroup`
  flag so AoE aiming highlights *all* valid targets and disables single-target arrow cycling.

---

## 6. Priorities

**Now (fix + streamline):**
1. ~~Turn-order race condition (issue A)~~ ✅ done 2026-07-02.
2. ~~Prone status effect (issue B)~~ ✅ done 2026-07-02 (fell out of the same restructure).
3. **In-Unity playtest** of the turn loop (next step — see §8).
4. Party instantiation cleanup (issue C) — ✅ Stage 1 done (stats single-sourced, spawn capped);
   ✅ Stage 2 done (persistent PartyManager + BattleManager reads roster with Inspector fallback).
5. Make status effects fully authorable in the Inspector (streamline for future additions).
6. Cleanup pass (issue D) — ✅ mostly done 2026-07-03: removed DIAGNOSTIC logs, dead comments, unused
   `activeUnitIndex` + `CheckWinLossCondition()`; whitespace verified clean. **Deferred:** the
   `partial class` split (parked as a future task). **Open:** confirm `SelectBasicAttack()` isn't wired
   to a button before deleting it.

**Next (new features):**
5. **Elemental typings + weaknesses for magic** (fire/water/wind/etc.):
   - Give skills (and possibly units) an element type.
   - Add per-unit elemental **weaknesses/resistances** (e.g. a fire enemy takes extra from water).
   - Fold this into the **damage calculation**: an elemental multiplier applied on top of the current
     `basePower + attackerStat - defense` formula (e.g. ×1.5 on weakness, ×0.5 on resist). Author the
     element data as ScriptableObjects, consistent with the rest of the project.
6. **Flesh out the EnvironmentInteractable system** (currently only the rock exists): make it easy to
   author many interactable objects, each responding to **different skills with different outcomes**,
   via the existing `EnvironmentInteractionDatabase` (object + skill → effect). Goal is data-driven
   authoring of new interactions without code changes, so the Identify mechanic has real depth.
7. Flesh out the item system (currently only two items exist).
8. UI polish (incl. the floating-text placement / on-screen fit issues noticed during Stage 1 playtest).

**Later:**
8. Overworld, and a seamless overworld → battle transition (party carries over).

---

## 8. Playtest checklist for the turn-loop change (do this in Unity next)

After Unity recompiles, press Play and confirm:

1. **Turns take proper turns** — units act one at a time in Dexterity order; the enemy never acts
   while the action menu is open or while you're selecting a skill/item/target. (This was the main bug.)
2. **Prone** — apply Prone to a unit; on its next turn it should show "Prone!", skip acting, and the
   effect should wear off after its duration (it no longer lasts forever).
3. **Bleed** — still ticks damage at the start of the affected unit's turn.
4. **A full battle resolves** — win by defeating all enemies and lose by having all allies downed;
   the end screen should trigger once (not repeatedly).
5. **Dodge/parry** during an enemy multi-hit attack still works (A = dodge, P = parry).

If anything misbehaves, note *which* step and what happened, and share the Unity Console output —
Claude left the `Debug.Log` turn messages in place specifically to make this easy to trace.

## 7. How we work together (conventions)

- The user (Silva) is newer to coding and understands code at a mild level. Explain *why*, not just
  *what*, and show concrete before/after when changing code.
- Prefer surgical, well-commented edits over sweeping rewrites unless a rewrite is clearly justified
  (and if so, explain the justification first). One changed line can ripple — call out ripple effects.
- Work one system at a time. Keep conversations focused on a single system/feature where possible.
- The project folder is connected, so Claude reads the actual `.cs` files directly rather than
  relying on pasted code. Claude keeps this doc updated as systems change.
