using UnityEngine;

/// <summary>
/// Abstraction for displaying explorer battery state (UI segments now, 3D model indicators later).
/// </summary>
public abstract class DetectorBatteryViewBase : MonoBehaviour
{
    public abstract void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted);
}

