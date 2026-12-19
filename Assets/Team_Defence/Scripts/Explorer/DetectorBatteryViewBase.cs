using UnityEngine;

/// <summary>
/// Base MonoBehaviour for displaying explorer battery state.
/// Decouples <see cref="ExplorerController"/> from concrete visuals (segmented UI, 3D gauge, LEDs, etc.).
/// </summary>
public abstract class DetectorBatteryViewBase : MonoBehaviour
{
    /// <summary>
    /// Updates the visual representation of the battery.
    /// </summary>
    /// <param name="currentCells">Number of fully charged battery cells currently available.</param>
    /// <param name="maxCells">Total battery cell capacity.</param>
    /// <param name="rechargeProgress">Normalized [0..1] progress toward recovering the next cell.</param>
    /// <param name="isDepleted">True when zero full cells remain.</param>
    public abstract void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted);
}

