using System;
using UnityEngine;

/// <summary>
/// Pure C# tracker for explorer battery cells and automatic percent-per-second recovery.
/// Kept independent from MonoBehaviour so battery rules can be unit-tested directly.
/// </summary>
public sealed class DetectorBatteryTracker
{
    public int MaxCells { get; private set; }
    public int CurrentCells { get; private set; }
    public float RechargePercentPerSecond { get; private set; }

    // Fractional progress (0..1) accumulated toward the next recovered battery cell.
    private float cellRecoveryRemainder;

    public bool IsDepleted => CurrentCells <= 0;
    public bool IsFull => CurrentCells >= MaxCells;

    public float CurrentCellRechargeProgress =>
        IsFull ? 0f : Mathf.Clamp01(cellRecoveryRemainder);

    /// <summary>
    /// Raised whenever cell count or fractional recharge progress changes: (currentCells, maxCells, rechargeProgress).
    /// </summary>
    public event Action<int, int, float> OnBatteryChanged;

    public DetectorBatteryTracker(int maxCells, float rechargePercentPerSecond)
    {
        Configure(maxCells, rechargePercentPerSecond);
    }

    /// <summary>
    /// Resets capacity and recovery rate, filling the battery to full.
    /// </summary>
    public void Configure(int maxCells, float rechargePercentPerSecond)
    {
        MaxCells = Mathf.Max(1, maxCells);
        RechargePercentPerSecond = Mathf.Max(0.01f, rechargePercentPerSecond);
        CurrentCells = MaxCells;
        cellRecoveryRemainder = 0f;
        NotifyChanged();
    }

    public bool CanConsume(int amount = 1)
    {
        return amount > 0 && CurrentCells >= amount;
    }

    /// <summary>
    /// Attempts to spend the requested number of cells; preserves any fractional recovery already accumulated.
    /// </summary>
    public bool TryConsume(int amount = 1)
    {
        if (!CanConsume(amount))
        {
            return false;
        }

        CurrentCells -= amount;
        NotifyChanged();
        return true;
    }

    /// <summary>
    /// Advances passive recharge by <paramref name="deltaTime"/> seconds using total-capacity percentage.
    /// </summary>
    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || IsFull)
        {
            return;
        }

        // Convert percent-per-second of total battery capacity into cell units for this frame.
        float cellsToAdd = (RechargePercentPerSecond / 100f) * MaxCells * deltaTime;
        cellRecoveryRemainder += cellsToAdd;

        while (cellRecoveryRemainder >= 1f && CurrentCells < MaxCells)
        {
            cellRecoveryRemainder -= 1f;
            CurrentCells++;
        }

        if (IsFull)
        {
            cellRecoveryRemainder = 0f;
        }

        NotifyChanged();
    }

    private void NotifyChanged()
    {
        OnBatteryChanged?.Invoke(CurrentCells, MaxCells, CurrentCellRechargeProgress);
    }
}
