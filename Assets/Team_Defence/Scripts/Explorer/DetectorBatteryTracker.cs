using System;
using UnityEngine;

/// <summary>
/// Pure C# tracker for explorer battery cells and automatic percent-per-second recovery.
/// </summary>
public sealed class DetectorBatteryTracker
{
    public int MaxCells { get; private set; }
    public int CurrentCells { get; private set; }
    public float RechargePercentPerSecond { get; private set; }

    private float cellRecoveryRemainder;

    public bool IsDepleted => CurrentCells <= 0;
    public bool IsFull => CurrentCells >= MaxCells;

    public float CurrentCellRechargeProgress =>
        IsFull ? 0f : Mathf.Clamp01(cellRecoveryRemainder);

    public event Action<int, int, float> OnBatteryChanged;

    public DetectorBatteryTracker(int maxCells, float rechargePercentPerSecond)
    {
        Configure(maxCells, rechargePercentPerSecond);
    }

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

    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0f || IsFull)
        {
            return;
        }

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
