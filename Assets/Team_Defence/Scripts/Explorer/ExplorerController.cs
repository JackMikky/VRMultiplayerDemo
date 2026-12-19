using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Controls the handheld danger-item explorer:
/// hold trigger to charge scan (prevents accidental tap), evaluates containers/NPCs/loose items,
/// updates indicator material Emission (Green/Yellow/Red/Off), and manages auto-recharging battery cells.
/// </summary>
public class ExplorerController : MonoBehaviour
{
    private static readonly int EmissionColorProperty = Shader.PropertyToID("_EmissionColor");
    private const string EmissionKeyword = "_EMISSION";

    [Header("Scene & Prefab References")]
    [Tooltip("Material whose _EmissionColor is driven directly for scan feedback (e.g. Explorer.mat).")]
    [SerializeField] private Material indicatorMaterial;

    [Tooltip("Optional fallback Renderer using MaterialPropertyBlock if indicatorMaterial is not assigned.")]
    [SerializeField, FormerlySerializedAs("sphereRenderer")] private Renderer fallbackRenderer;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private Collider scanTriggerCollider;
    [SerializeField] private XRGrabInteractable grabInteractable;
    [SerializeField] private DetectorBatteryViewBase batteryView;

    [Header("Battery Settings")]
    [SerializeField, Min(1)] private int maxBatteryCells = 5;

    [SerializeField, Min(1)] private int scanBatteryCost = 1;

    [Tooltip("Percentage of total battery recovered per second (e.g. 5 = +5% per second).")]
    [SerializeField, Min(0.01f)] private float rechargePercentPerSecond = 5f;

    [Header("Scan Timing & Detection")]
    [SerializeField, Min(0.1f)] private float holdToScanSeconds = 0.8f;

    [SerializeField, Min(0.2f)] private float resultDisplaySeconds = 2.5f;
    [SerializeField] private LayerMask scanLayerMask = ~0;

    [Header("Weighted Scan Thresholds")]
    [Tooltip("Danger weight ratio >= this value returns Mixed (Yellow).")]
    [SerializeField, Range(0f, 1f)] private float mixedDangerThreshold = 0.2f;

    [Tooltip("Danger weight ratio >= this value returns Dangerous (Red).")]
    [SerializeField, Range(0f, 1f)] private float dangerousRatioThreshold = 0.6f;

    [Tooltip("Safe weight assigned to an empty container or unarmed NPC.")]
    [SerializeField, Min(0f)] private float emptyTargetSafeWeight = 1f;

    [Header("Lamp Emission Colors & Blink")]
    [SerializeField, FormerlySerializedAs("offColor")] private Color offEmissionColor = Color.black;

    [SerializeField] private Color chargingColor = new Color(0.2f, 0.85f, 1f, 1f);
    [SerializeField] private Color safeColor = new Color(0.15f, 0.95f, 0.25f, 1f);
    [SerializeField] private Color mixedColor = new Color(1f, 0.82f, 0.1f, 1f);
    [SerializeField] private Color dangerousColor = Color.red;
    [SerializeField, Min(0f)] private float lampEmissionIntensity = 4f;
    [SerializeField, Min(0.5f)] private float chargeBlinkFrequency = 6f;

    [Header("Audio Clips")]
    [SerializeField] private AudioClip[] chargingStartClip;

    [SerializeField] private AudioClip safeClip;
    [SerializeField] private AudioClip mixedClip;
    [SerializeField, FormerlySerializedAs("weaponClip")] private AudioClip dangerousClip;
    [SerializeField] private AudioClip noTargetClip;
    [SerializeField] private AudioClip emptyBatteryClip;
    [SerializeField] private AudioClip batteryRecoveredClip;

    private DetectorBatteryTracker battery;
    private MaterialPropertyBlock lampPropertyBlock;
    private bool hasSavedInitialEmission;
    private Color initialMaterialEmission;

    private bool initialized;
    private bool isHoldingTrigger;
    private bool scanTriggeredDuringCurrentHold;
    private float holdElapsed;
    private float resultRemaining;
    private int previousBatteryCells;

    public DetectorBatteryTracker Battery
    {
        get
        {
            EnsureInitialized();
            return battery;
        }
    }

    public ScanDangerResult LastScanResult { get; private set; }
    public ScanDangerResult CurrentLampState { get; private set; }
    public bool IsHoldingTrigger => isHoldingTrigger;
    public float HoldProgress => holdToScanSeconds > 0f ? Mathf.Clamp01(holdElapsed / holdToScanSeconds) : 1f;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void Start()
    {
        EnsureInitialized();
        SetLampState(ScanDangerResult.None);
        SyncBatteryView();
    }

    private void OnEnable()
    {
        EnsureInitialized();
        if (grabInteractable != null)
        {
            grabInteractable.activated.AddListener(HandleActivated);
            grabInteractable.deactivated.AddListener(HandleDeactivated);
            grabInteractable.selectExited.AddListener(HandleSelectExited);
        }
    }

    private void OnDisable()
    {
        if (grabInteractable != null)
        {
            grabInteractable.activated.RemoveListener(HandleActivated);
            grabInteractable.deactivated.RemoveListener(HandleDeactivated);
            grabInteractable.selectExited.RemoveListener(HandleSelectExited);
        }

        isHoldingTrigger = false;
        holdElapsed = 0f;
        resultRemaining = 0f;
        SetLampState(ScanDangerResult.None);
    }

    private void OnDestroy()
    {
        if (battery != null)
        {
            battery.OnBatteryChanged -= HandleBatteryChanged;
        }

        // Restore the shared material's initial Emission color so Play Mode changes do not dirty the project asset.
        if (hasSavedInitialEmission && indicatorMaterial != null)
        {
            indicatorMaterial.SetColor(EmissionColorProperty, initialMaterialEmission);
        }
    }

    private void Update()
    {
        TickController(Time.deltaTime);
    }

    /// <summary>
    /// Advances battery auto-recovery, trigger hold progress, and result lamp timeout.
    /// Exposed publicly so EditMode tests can step time deterministically without waiting on Update().
    /// </summary>
    public void TickController(float deltaTime)
    {
        EnsureInitialized();

        battery.Tick(deltaTime);

        if (isHoldingTrigger && !scanTriggeredDuringCurrentHold)
        {
            if (!battery.CanConsume(scanBatteryCost))
            {
                CancelTriggerHold();
                return;
            }

            holdElapsed += deltaTime;
            UpdateChargingBlinkVisual();

            if (holdElapsed >= holdToScanSeconds)
            {
                scanTriggeredDuringCurrentHold = true;
                ExecuteScan();
            }

            return;
        }

        if (resultRemaining > 0f)
        {
            resultRemaining -= deltaTime;
            if (resultRemaining <= 0f)
            {
                resultRemaining = 0f;
                SetLampState(ScanDangerResult.None);
            }
        }
    }

    /// <summary>
    /// Begins trigger-hold charging if enough battery remains; prevents accidental single-frame taps.
    /// </summary>
    public void BeginTriggerHold()
    {
        EnsureInitialized();

        if (!battery.CanConsume(scanBatteryCost))
        {
            PlayOneShotSafe(emptyBatteryClip);
            SetLampState(ScanDangerResult.None);
            return;
        }

        isHoldingTrigger = true;
        scanTriggeredDuringCurrentHold = false;
        holdElapsed = 0f;
        resultRemaining = 0f;
        PlayRandomOneShotSafe(chargingStartClip);
        UpdateChargingBlinkVisual();
    }

    /// <summary>
    /// Ends trigger-hold input; turns off the charging lamp if the hold was released before completion.
    /// </summary>
    public void EndTriggerHold()
    {
        if (!isHoldingTrigger)
        {
            return;
        }

        bool scanned = scanTriggeredDuringCurrentHold;
        isHoldingTrigger = false;
        holdElapsed = 0f;

        if (!scanned && resultRemaining <= 0f)
        {
            SetLampState(ScanDangerResult.None);
        }
    }

    /// <summary>
    /// Spends battery cells (even when rescanning already-scanned containers), evaluates targets inside
    /// <see cref="scanTriggerCollider"/>, and drives lamp Emission plus result audio feedback.
    /// </summary>
    public ScanDangerResult ExecuteScan()
    {
        EnsureInitialized();

        if (!battery.TryConsume(scanBatteryCost))
        {
            PlayOneShotSafe(emptyBatteryClip);
            SetLampState(ScanDangerResult.None);
            return ScanDangerResult.None;
        }

        Collider[] overlaps = OverlapScanArea();
        Transform ignoredRoot = grabInteractable != null
            ? grabInteractable.transform
            : (transform.parent != null ? transform.parent : transform);

        var thresholds = new ScanEvaluationThresholds(mixedDangerThreshold, dangerousRatioThreshold, emptyTargetSafeWeight);
        ScanDangerResult result = ScanDangerEvaluator.EvaluateColliders(overlaps, ignoredRoot, thresholds);
        LastScanResult = result;

        if (result == ScanDangerResult.None)
        {
            resultRemaining = 0f;
            SetLampState(ScanDangerResult.None);
            PlayOneShotSafe(noTargetClip);
            return result;
        }

        resultRemaining = resultDisplaySeconds;
        SetLampState(result);
        PlayResultClip(result);
        return result;
    }

    private void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        lampPropertyBlock = new MaterialPropertyBlock();

        if (scanTriggerCollider == null)
        {
            scanTriggerCollider = ResolveFallbackScanCollider();
        }

        if (grabInteractable == null)
        {
            grabInteractable = GetComponentInParent<XRGrabInteractable>();
        }

        if (audioSource == null)
        {
            audioSource = GetComponentInParent<AudioSource>();
        }

        if (batteryView == null)
        {
            batteryView = GetComponentInParent<DetectorBatteryViewBase>();
        }

        if (indicatorMaterial != null)
        {
            if (Application.isPlaying && !hasSavedInitialEmission && indicatorMaterial.HasProperty(EmissionColorProperty))
            {
                initialMaterialEmission = indicatorMaterial.GetColor(EmissionColorProperty);
                hasSavedInitialEmission = true;
            }

            indicatorMaterial.EnableKeyword(EmissionKeyword);
        }

        battery = new DetectorBatteryTracker(maxBatteryCells, rechargePercentPerSecond);
        previousBatteryCells = battery.CurrentCells;
        battery.OnBatteryChanged += HandleBatteryChanged;
    }

    private void HandleActivated(ActivateEventArgs args)
    {
        BeginTriggerHold();
    }

    private void HandleDeactivated(DeactivateEventArgs args)
    {
        EndTriggerHold();
    }

    private void HandleSelectExited(SelectExitEventArgs args)
    {
        // Only cancel charging if no hand/interactor is still holding the explorer.
        if (grabInteractable != null && grabInteractable.isSelected)
        {
            return;
        }

        CancelTriggerHold();
    }

    private void CancelTriggerHold()
    {
        isHoldingTrigger = false;
        scanTriggeredDuringCurrentHold = false;
        holdElapsed = 0f;

        if (resultRemaining <= 0f)
        {
            SetLampState(ScanDangerResult.None);
        }
    }

    private void HandleBatteryChanged(int currentCells, int maxCells, float rechargeProgress)
    {
        // Play recovery cue only on the 0 -> >0 cell transition so continuous recharge stays quiet.
        if (previousBatteryCells <= 0 && currentCells > 0)
        {
            PlayOneShotSafe(batteryRecoveredClip);
        }

        previousBatteryCells = currentCells;
        SyncBatteryView();
    }

    private void SyncBatteryView()
    {
        if (batteryView == null || battery == null)
        {
            return;
        }

        batteryView.UpdateBattery(
            battery.CurrentCells,
            battery.MaxCells,
            battery.CurrentCellRechargeProgress,
            battery.IsDepleted);
    }

    private Collider ResolveFallbackScanCollider()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            Collider col = colliders[i];
            if (col != null && col.isTrigger)
            {
                return col;
            }
        }

        return GetComponent<Collider>();
    }

    /// <summary>
    /// Queries physics colliders matching the shape and world rotation of <see cref="scanTriggerCollider"/>.
    /// Using shape-exact Overlap calls handles rotated BoxColliders accurately instead of axis-aligned Bounds.
    /// </summary>
    private Collider[] OverlapScanArea()
    {
        if (scanTriggerCollider == null)
        {
            return Physics.OverlapSphere(transform.position, 0.5f, scanLayerMask, QueryTriggerInteraction.Collide);
        }

        Transform colTransform = scanTriggerCollider.transform;
        Vector3 lossy = colTransform.lossyScale;
        Vector3 absScale = new Vector3(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), Mathf.Abs(lossy.z));

        if (scanTriggerCollider is BoxCollider box)
        {
            Vector3 center = colTransform.TransformPoint(box.center);
            Vector3 halfExtents = Vector3.Scale(box.size * 0.5f, absScale);
            return Physics.OverlapBox(center, halfExtents, colTransform.rotation, scanLayerMask, QueryTriggerInteraction.Collide);
        }

        if (scanTriggerCollider is SphereCollider sphere)
        {
            Vector3 center = colTransform.TransformPoint(sphere.center);
            float radius = Mathf.Max(0.01f, sphere.radius * Mathf.Max(absScale.x, absScale.y, absScale.z));
            return Physics.OverlapSphere(center, radius, scanLayerMask, QueryTriggerInteraction.Collide);
        }

        if (scanTriggerCollider is CapsuleCollider capsule)
        {
            GetCapsuleWorldPoints(capsule, colTransform, absScale, out Vector3 point0, out Vector3 point1, out float radius);
            return Physics.OverlapCapsule(point0, point1, radius, scanLayerMask, QueryTriggerInteraction.Collide);
        }

        Bounds bounds = scanTriggerCollider.bounds;
        return Physics.OverlapBox(bounds.center, bounds.extents, Quaternion.identity, scanLayerMask, QueryTriggerInteraction.Collide);
    }

    private static void GetCapsuleWorldPoints(
        CapsuleCollider capsule,
        Transform colTransform,
        Vector3 absScale,
        out Vector3 point0,
        out Vector3 point1,
        out float radius)
    {
        Vector3 localAxis;
        float axisScale;
        float radialScale;

        switch (capsule.direction)
        {
            case 0:
                localAxis = Vector3.right;
                axisScale = absScale.x;
                radialScale = Mathf.Max(absScale.y, absScale.z);
                break;

            case 2:
                localAxis = Vector3.forward;
                axisScale = absScale.z;
                radialScale = Mathf.Max(absScale.x, absScale.y);
                break;

            default:
                localAxis = Vector3.up;
                axisScale = absScale.y;
                radialScale = Mathf.Max(absScale.x, absScale.z);
                break;
        }

        radius = Mathf.Max(0.01f, capsule.radius * radialScale);
        float halfCylinder = Mathf.Max(0f, (capsule.height * axisScale * 0.5f) - radius);
        Vector3 worldCenter = colTransform.TransformPoint(capsule.center);
        Vector3 worldAxis = (colTransform.rotation * localAxis).normalized;

        point0 = worldCenter + worldAxis * halfCylinder;
        point1 = worldCenter - worldAxis * halfCylinder;
    }

    private void UpdateChargingBlinkVisual()
    {
        float blink = 0.5f + 0.5f * Mathf.Sin(holdElapsed * chargeBlinkFrequency * Mathf.PI * 2f);
        ApplyEmissionColor(Color.Lerp(offEmissionColor, chargingColor * lampEmissionIntensity, blink));
    }

    private void SetLampState(ScanDangerResult state)
    {
        CurrentLampState = state;
        switch (state)
        {
            case ScanDangerResult.Safe:
                ApplyEmissionColor(safeColor * lampEmissionIntensity);
                break;

            case ScanDangerResult.Mixed:
                ApplyEmissionColor(mixedColor * lampEmissionIntensity);
                break;

            case ScanDangerResult.Dangerous:
                ApplyEmissionColor(dangerousColor * lampEmissionIntensity);
                break;

            default:
                ApplyEmissionColor(offEmissionColor);
                break;
        }
    }

    private void ApplyEmissionColor(Color emissionColor)
    {
        if (indicatorMaterial != null)
        {
            indicatorMaterial.EnableKeyword(EmissionKeyword);
            indicatorMaterial.SetColor(EmissionColorProperty, emissionColor);
            return;
        }

        if (fallbackRenderer == null)
        {
            return;
        }

        fallbackRenderer.GetPropertyBlock(lampPropertyBlock);
        lampPropertyBlock.SetColor(EmissionColorProperty, emissionColor);
        fallbackRenderer.SetPropertyBlock(lampPropertyBlock);
    }

    private void PlayResultClip(ScanDangerResult result)
    {
        switch (result)
        {
            case ScanDangerResult.Safe:
                PlayOneShotSafe(safeClip);
                break;

            case ScanDangerResult.Mixed:
                PlayOneShotSafe(mixedClip != null ? mixedClip : dangerousClip);
                break;

            case ScanDangerResult.Dangerous:
                PlayOneShotSafe(dangerousClip);
                break;
        }
    }

    private void PlayRandomOneShotSafe(AudioClip[] clips)
    {
        if (audioSource == null || clips == null || clips.Length == 0)
        {
            return;
        }

        AudioClip chosen = clips[Random.Range(0, clips.Length)];
        if (chosen != null)
        {
            audioSource.PlayOneShot(chosen);
        }
    }

    private void PlayOneShotSafe(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            // Stop any lingering charging loop/clip so result feedback is heard cleanly.
            if (audioSource.isPlaying)
            {
                audioSource.Stop();
            }
            audioSource.PlayOneShot(clip);
        }
    }
}