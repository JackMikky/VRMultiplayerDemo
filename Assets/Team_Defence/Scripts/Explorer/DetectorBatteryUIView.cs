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

    public override void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted)
    {
        if (batterySegments == null || batterySegments.Length == 0)
        {
            return;
        }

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
                segment.color = Color.Lerp(emptyColor, rechargingColor, 0.25f + 0.75f * blinkWave);
            }
            else
            {
                segment.color = emptyColor;
            }
        }
    }
}

