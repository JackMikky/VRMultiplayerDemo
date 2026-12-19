using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Battery view for a Filled GUI bar + percentage TMP_Text (e.g. ExplorerModel).
/// Changes bar and optional text colors when battery drops below low/medium thresholds.
/// </summary>
public class DetectorBatteryGaugeView : DetectorBatteryViewBase
{
    [Header("UI References")]
    [Tooltip("Image with Image.Type = Filled (for example, the Mask Image) whose fillAmount represents battery level.")]
    [SerializeField] private Image fillImage;

    [Tooltip("Optional separate Image whose Color changes with battery level (for example, the masked fill graphic). Defaults to fillImage if unset.")]
    [SerializeField] private Image colorTargetImage;

    [SerializeField] private TMP_Text percentageText;

    [Header("Display Options")]
    [Tooltip("Include partial recovery progress in the gauge fill and percentage.")]
    [SerializeField] private bool showSmoothRecovery = true;

    [SerializeField, Range(0f, 1f)] private float lowBatteryThreshold = 0.30f;
    [SerializeField, Range(0f, 1f)] private float mediumBatteryThreshold = 0.60f;

    [Header("Colors")]
    [SerializeField] private Color normalColor = new Color(0f, 1f, 0.555f, 1f);
    [SerializeField] private Color mediumColor = new Color(1f, 0.8f, 0.15f, 1f);
    [SerializeField] private Color lowColor = new Color(1f, 0.22f, 0.18f, 1f);
    [SerializeField] private Color depletedColor = new Color(0.55f, 0.12f, 0.12f, 1f);

    [SerializeField] private bool tintTextOnLowBattery = true;
    [SerializeField] private Color healthyTextColor = Color.white;

    /// <summary>
    /// Updates the filled bar amount, percentage label, and warning tint colors.
    /// </summary>
    public override void UpdateBattery(int currentCells, int maxCells, float rechargeProgress, bool isDepleted)
    {
        float ratio = ResolveDisplayRatio(currentCells, maxCells, rechargeProgress);

        if (fillImage != null)
        {
            fillImage.fillAmount = ratio;
        }

        Color gaugeColor = ResolveColor(ratio, isDepleted);
        // Allow tinting a masked child graphic independently while keeping fillImage as the Filled mask.
        Image colorImage = colorTargetImage != null ? colorTargetImage : fillImage;
        if (colorImage != null)
        {
            colorImage.color = gaugeColor;
        }

        if (percentageText != null)
        {
            int percent = Mathf.RoundToInt(ratio * 100f);
            percentageText.text = $"{percent}%";
            if (tintTextOnLowBattery)
            {
                percentageText.color = (isDepleted || ratio <= lowBatteryThreshold) ? gaugeColor : healthyTextColor;
            }
        }
    }

    /// <summary>
    /// Converts discrete cells (plus optional smooth recovery remainder) into a [0..1] display ratio.
    /// </summary>
    private float ResolveDisplayRatio(int currentCells, int maxCells, float rechargeProgress)
    {
        if (maxCells <= 0)
        {
            return 0f;
        }

        float effectiveCells = currentCells;
        if (showSmoothRecovery && currentCells < maxCells)
        {
            effectiveCells += Mathf.Clamp01(rechargeProgress);
        }

        return Mathf.Clamp01(effectiveCells / maxCells);
    }

    private Color ResolveColor(float ratio, bool isDepleted)
    {
        if (isDepleted && ratio <= 0.001f)
        {
            return depletedColor;
        }

        if (ratio <= lowBatteryThreshold)
        {
            return lowColor;
        }

        if (ratio <= mediumBatteryThreshold)
        {
            return mediumColor;
        }

        return normalColor;
    }
}

