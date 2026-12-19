using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Final threat classification emitted by a single explorer scan.
/// </summary>
public enum ScanDangerResult
{
    None = 0,
    Safe = 1,
    Mixed = 2,
    Dangerous = 3,
}

/// <summary>
/// Ratio thresholds controlling when weighted danger resolves to Safe, Mixed, or Dangerous.
/// </summary>
public readonly struct ScanEvaluationThresholds
{
    public static readonly ScanEvaluationThresholds Default = new ScanEvaluationThresholds(0.2f, 0.6f, 1f);

    public readonly float MixedThreshold;
    public readonly float DangerousThreshold;
    public readonly float EmptyTargetSafeWeight;

    public ScanEvaluationThresholds(float mixedThreshold, float dangerousThreshold, float emptyTargetSafeWeight = 1f)
    {
        float clampedMixed = Mathf.Clamp01(mixedThreshold);
        float clampedDanger = Mathf.Clamp01(dangerousThreshold);
        // Guarantee MixedThreshold <= DangerousThreshold even if inverted values are passed from the Inspector.
        MixedThreshold = Mathf.Min(clampedMixed, clampedDanger);
        DangerousThreshold = Mathf.Max(clampedMixed, clampedDanger);
        EmptyTargetSafeWeight = Mathf.Max(0f, emptyTargetSafeWeight);
    }
}

/// <summary>
/// Evaluates all containers, NPCs, and loose items inside a scan overlap
/// using weighted danger ratio against configurable thresholds.
/// </summary>
public static class ScanDangerEvaluator
{
    private struct DangerAccumulator
    {
        public bool HasTarget;
        public float SafeWeight;
        public float SuspiciousWeight;
        public float DangerousWeight;

        public void Record(ItemDangerLevel level, float weight)
        {
            HasTarget = true;
            float w = Mathf.Max(0.01f, weight);
            switch (level)
            {
                case ItemDangerLevel.Dangerous:
                    DangerousWeight += w;
                    break;
                case ItemDangerLevel.Suspicious:
                    SuspiciousWeight += w;
                    break;
                default:
                    SafeWeight += w;
                    break;
            }
        }

        public void RecordEmptyTarget(float safeWeight)
        {
            HasTarget = true;
            SafeWeight += Mathf.Max(0f, safeWeight);
        }

        public ScanDangerResult Resolve(ScanEvaluationThresholds thresholds)
        {
            if (!HasTarget)
            {
                return ScanDangerResult.None;
            }

            float totalWeight = SafeWeight + SuspiciousWeight + DangerousWeight;
            if (totalWeight <= 0f)
            {
                return ScanDangerResult.Safe;
            }

            // Pure shortcuts avoid threshold ambiguity when only Safe or only Dangerous items exist.
            if (DangerousWeight <= 0f && SuspiciousWeight <= 0f)
            {
                return ScanDangerResult.Safe;
            }

            if (SafeWeight <= 0f && SuspiciousWeight <= 0f)
            {
                return ScanDangerResult.Dangerous;
            }

            // Suspicious items contribute half weight so multiple suspicious items escalate toward Mixed/Dangerous.
            float weightedDanger = DangerousWeight + (SuspiciousWeight * 0.5f);
            float dangerRatio = weightedDanger / totalWeight;

            if (dangerRatio >= thresholds.DangerousThreshold)
            {
                return ScanDangerResult.Dangerous;
            }

            if (dangerRatio >= thresholds.MixedThreshold)
            {
                return ScanDangerResult.Mixed;
            }

            return ScanDangerResult.Safe;
        }
    }

    /// <summary>
    /// Evaluates overlapped colliders using default weighted thresholds.
    /// </summary>
    public static ScanDangerResult EvaluateColliders(IEnumerable<Collider> colliders, Transform ignoredRoot)
    {
        return EvaluateColliders(colliders, ignoredRoot, ScanEvaluationThresholds.Default);
    }

    /// <summary>
    /// Evaluates overlapped containers, NPCs, and loose items once per entity, ignoring colliders under <paramref name="ignoredRoot"/>.
    /// </summary>
    public static ScanDangerResult EvaluateColliders(
        IEnumerable<Collider> colliders,
        Transform ignoredRoot,
        ScanEvaluationThresholds thresholds)
    {
        if (colliders == null)
        {
            return ScanDangerResult.None;
        }

        // Deduplicate multi-collider entities so each container/NPC/item is counted only once per scan.
        var scannedContainers = new HashSet<SearchableObject>();
        var scannedNpcs = new HashSet<NPCBase>();
        var scannedLooseItems = new HashSet<ItemObject>();
        var accumulator = new DangerAccumulator();

        foreach (Collider col in colliders)
        {
            if (col == null)
            {
                continue;
            }

            // Skip the detector's own colliders (and grab hand hierarchy if parented).
            if (ignoredRoot != null && col.transform.IsChildOf(ignoredRoot))
            {
                continue;
            }

            SearchableObject container = col.GetComponentInParent<SearchableObject>();
            if (container != null)
            {
                if (scannedContainers.Add(container))
                {
                    EvaluateContainer(container, thresholds.EmptyTargetSafeWeight, ref accumulator);
                }

                continue;
            }

            NPCBase npc = col.GetComponentInParent<NPCBase>();
            if (npc != null)
            {
                if (scannedNpcs.Add(npc))
                {
                    EvaluateNpc(npc, thresholds.EmptyTargetSafeWeight, ref accumulator);
                }

                continue;
            }

            ItemObject item = col.GetComponentInParent<ItemObject>();
            if (item != null && scannedLooseItems.Add(item))
            {
                accumulator.Record(item.DangerLevel, item.ScanWeight);
            }
        }

        return accumulator.Resolve(thresholds);
    }

    private static void EvaluateContainer(SearchableObject container, float emptyWeight, ref DangerAccumulator accumulator)
    {
        // Reveal container contents in UI and start/refresh its auto-reset timer.
        container.SetScanned();
        IReadOnlyList<ItemObject> items = container.RefernceItems();
        if (items == null || items.Count == 0)
        {
            accumulator.RecordEmptyTarget(emptyWeight);
            return;
        }

        bool foundItem = false;
        for (int i = 0; i < items.Count; i++)
        {
            ItemObject item = items[i];
            if (item == null)
            {
                continue;
            }

            foundItem = true;
            accumulator.Record(item.DangerLevel, item.ScanWeight);
        }

        if (!foundItem)
        {
            accumulator.RecordEmptyTarget(emptyWeight);
        }
    }

    private static void EvaluateNpc(NPCBase npc, float emptyWeight, ref DangerAccumulator accumulator)
    {
        if (npc.IsDead || npc.IsArrested)
        {
            return;
        }

        ItemObject heldItem = npc.CurrentEquipment;
        if (heldItem == null)
        {
            accumulator.RecordEmptyTarget(emptyWeight);
            return;
        }

        accumulator.Record(heldItem.DangerLevel, heldItem.ScanWeight);
    }
}
