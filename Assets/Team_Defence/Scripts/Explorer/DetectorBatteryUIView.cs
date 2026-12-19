using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Temporary UI-based battery display using Image segments until replaced by a 3D model view.
/// </summary>
public class DetectorBatteryUIView : DetectorBatteryViewBase
{
    [SerializeField, FormerlySerializedAs("Butterys")]
    private Image[] batterySegments;

    [Header("Segment Colors")]
    [SerializeField] private Color fullColor = new Color(0.588f, 1f, 0.259f, 1f);
    [SerializeField] private Color emptyColor = Color.black;
    [SerializeField] private Color rechargingColor = new Color(1f, 0.8f, 0.2f, 1f);
    [SerializeField] private float rechargeBlinkFrequency = 4f;

    /// <summary>
    /// Updates each discrete segment image color based on available cells and active recharge blink.
    /// </summary>
    public override void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted)
    {
        if (batterySegments == null || batterySegments.Length == 0)
        {
            return;
        }

        // Sine wave drives the blink on whichever cell is currently recharging.
        float blinkWave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * rechargeBlinkFrequency * Mathf.PI * 2f);

        for (int i = 0; i < batterySegments.Length; i++)
        {
            Image segment = batterySegments[i];
            if (segment == null)
            {
                continue;
            }

            if (i < currentCells)
            {
                segment.color = fullColor;
            }
            else if (i == currentCells && currentCells < maxCells && rechargeProgress > 0f)
            {
                // Highlight the next cell slot while partial recovery is in progress.
                segment.color = Color.Lerp(emptyColor, rechargingColor, 0.25f + 0.75f * blinkWave);
            }
            else
            {
                segment.color = emptyColor;
            }
        }
    }
}

