using UnityEngine;
using System.Collections.Generic;
using System.Linq;

// PartyManager is the single, persistent source of truth for "who is currently in the party."
//
// It survives scene loads (DontDestroyOnLoad), so later an overworld scene can fill this roster as the
// player recruits/arranges characters, then load the battle scene -- and the party carries straight in.
// For now (no overworld yet) you can just drop a PartyManager into the battle scene and assign a couple
// of character prefabs in the Inspector to test. If no PartyManager exists at all, BattleManager falls
// back to its own Inspector list, so nothing breaks.
//
// The roster stores character PREFABS (the same Unit prefabs BattleManager spawns). Each prefab already
// carries its own BaseStats, so a prefab reference is all we need to represent a party member.
public class PartyManager : MonoBehaviour
{
    public static PartyManager Instance { get; private set; }

    [Tooltip("Maximum number of characters allowed in the party. Battle also caps to its slot count.")]
    [SerializeField] private int maxPartySize = 4;

    [Tooltip("The current party roster (character prefabs). Fill this in the Inspector for testing, " +
             "or let the overworld populate it at runtime.")]
    [SerializeField] private List<Unit> partyMembers = new List<Unit>();

    // Read-only access so other scripts can see the roster but only change it through the methods below.
    public IReadOnlyList<Unit> PartyMembers => partyMembers.AsReadOnly();
    public int MaxPartySize => maxPartySize;
    public bool IsFull => partyMembers.Count >= maxPartySize;

    void Awake()
    {
        // Standard singleton guard, matching InventoryManager: keep the first one, destroy any duplicate.
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // Adds a character prefab to the party. Returns false if the party is full, the prefab is null,
    // or that exact prefab is already in the party (no duplicates).
    public bool AddMember(Unit characterPrefab)
    {
        if (characterPrefab == null)
        {
            Debug.LogWarning("PartyManager: tried to add a null character to the party.");
            return false;
        }
        if (IsFull)
        {
            Debug.LogWarning($"PartyManager: party is full ({maxPartySize}). '{characterPrefab.name}' was not added.");
            return false;
        }
        if (partyMembers.Contains(characterPrefab))
        {
            Debug.LogWarning($"PartyManager: '{characterPrefab.name}' is already in the party.");
            return false;
        }

        partyMembers.Add(characterPrefab);
        Debug.Log($"PartyManager: added '{characterPrefab.name}' to the party ({partyMembers.Count}/{maxPartySize}).");
        return true;
    }

    // Removes a character prefab from the party. Returns true if it was present and removed.
    public bool RemoveMember(Unit characterPrefab)
    {
        bool removed = partyMembers.Remove(characterPrefab);
        if (removed)
        {
            Debug.Log($"PartyManager: removed '{characterPrefab.name}' from the party ({partyMembers.Count}/{maxPartySize}).");
        }
        return removed;
    }

    // Replaces the whole roster at once (e.g. the overworld handing over its current party).
    // Nulls and duplicates are dropped, and the result is clamped to maxPartySize.
    public void SetParty(IEnumerable<Unit> characterPrefabs)
    {
        partyMembers.Clear();

        if (characterPrefabs == null)
        {
            Debug.LogWarning("PartyManager: SetParty called with null; party is now empty.");
            return;
        }

        foreach (Unit prefab in characterPrefabs.Where(p => p != null).Distinct())
        {
            if (IsFull)
            {
                Debug.LogWarning($"PartyManager: SetParty exceeded {maxPartySize}; extra members were dropped.");
                break;
            }
            partyMembers.Add(prefab);
        }

        Debug.Log($"PartyManager: party set to {partyMembers.Count} member(s).");
    }

    // Empties the roster.
    public void ClearParty()
    {
        partyMembers.Clear();
        Debug.Log("PartyManager: party cleared.");
    }
}
