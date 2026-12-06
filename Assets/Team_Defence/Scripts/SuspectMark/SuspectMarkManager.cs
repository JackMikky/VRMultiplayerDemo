using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holds the NPCs the player currently suspects. Enforces a global mark limit
/// and removes each mark automatically after a fixed duration.
/// Local (single player) only for now.
/// </summary>
public class SuspectMarkManager : MonoBehaviour
{
    public static SuspectMarkManager Instance { get; private set; }

    [Header("Mark Settings")]
    [SerializeField, Min(1)] private int maxMarks = 5;

    [Tooltip("Seconds until a mark disappears, counted from the moment it was placed.")]
    [SerializeField, Min(1f)] private float markDuration = 30f;

    [Header("Mark Prefab")]
    [Tooltip("Marker spawned on an NPC the first time it is marked. Used when the NPC has no 'Suspect Mark' object assigned.")]
    [SerializeField] private GameObject markPrefab;

    [Tooltip("Height above the top of the NPC's renderers where the marker is placed.")]
    [SerializeField] private float markHeightOffset = 0.4f;

    public GameObject MarkPrefab => markPrefab;
    public float MarkHeightOffset => markHeightOffset;

    private class Entry
    {
        public NPCBase npc;
        public float remaining;
    }

    private readonly List<Entry> entries = new List<Entry>();

    public int MaxMarks => maxMarks;
    public int MarkCount => entries.Count;
    public float MarkDuration => markDuration;
    public bool CanMark => entries.Count < maxMarks;

    /// <summary>Raised after a mark is placed (true) or removed (false).</summary>
    public event Action<NPCBase, bool> MarkChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry entry = entries[i];

            if (entry.npc == null || entry.npc.IsDead)
            {
                RemoveAt(i);
                continue;
            }

            entry.remaining -= Time.deltaTime;
            if (entry.remaining <= 0f)
            {
                RemoveAt(i);
            }
        }
    }

    public bool IsMarked(NPCBase npc)
    {
        return IndexOf(npc) >= 0;
    }

    public float GetRemainingTime(NPCBase npc)
    {
        int index = IndexOf(npc);
        return index >= 0 ? entries[index].remaining : 0f;
    }

    public bool TryMark(NPCBase npc)
    {
        if (npc == null || npc.IsDead || IsMarked(npc) || !CanMark)
        {
            return false;
        }

        entries.Add(new Entry { npc = npc, remaining = markDuration });
        npc.SetSuspectMarked(true);
        MarkChanged?.Invoke(npc, true);
        return true;
    }

    public bool Unmark(NPCBase npc)
    {
        int index = IndexOf(npc);
        if (index < 0)
        {
            return false;
        }

        RemoveAt(index);
        return true;
    }

    private int IndexOf(NPCBase npc)
    {
        if (npc == null)
        {
            return -1;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].npc == npc)
            {
                return i;
            }
        }

        return -1;
    }

    private void RemoveAt(int index)
    {
        NPCBase npc = entries[index].npc;
        entries.RemoveAt(index);

        if (npc != null)
        {
            npc.SetSuspectMarked(false);
        }

        MarkChanged?.Invoke(npc, false);
    }
}
