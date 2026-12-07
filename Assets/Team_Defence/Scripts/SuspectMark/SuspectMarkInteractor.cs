using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Put this on a controller's Near-Far Interactor (or XRRayInteractor) object.
/// Hold the trigger while aiming at an NPC: a fill UI counts up, and when full
/// the NPC is marked as a suspect. Holding on an already marked NPC removes the mark
/// (with a shorter hold time).
/// </summary>
public class SuspectMarkInteractor : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Interactor that provides the aiming ray. Accepts NearFarInteractor or XRRayInteractor. If empty, it is searched on this object and its parents.")]
    [SerializeField] private Component rayProviderSource;

    [Tooltip("Trigger (not grip) input of this controller.")]
    [SerializeField] private InputActionProperty holdAction;

    [Header("Raycast")]
    [SerializeField] private LayerMask raycastMask = ~0;

    [SerializeField, Min(0.5f)] private float maxDistance = 30f;
    [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;

    [Header("Hold Time")]
    [SerializeField, Min(0.1f)] private float markHoldSeconds = 1.0f;

    [SerializeField, Min(0.1f)] private float unmarkHoldSeconds = 0.4f;

    [Header("Fill UI")]
    [Tooltip("Root of the fill UI (world space). Shown only while holding.")]
    [SerializeField] private GameObject fillRoot;

    [Tooltip("Image with Image Type = Filled.")]
    [SerializeField] private Image fillImage;

    [Tooltip("Moves the UI from the ray hit point toward the player's head, so it is not buried in the NPC collider.")]
    [SerializeField, Min(0f)] private float towardCameraOffset = 0.15f;

    [Tooltip("Keep the UI roughly the same apparent size regardless of distance.")]
    [SerializeField] private bool scaleWithDistance = true;

    [Tooltip("Distance at which the UI keeps its original scale.")]
    [SerializeField, Min(0.1f)] private float referenceDistance = 2f;

    private Vector3 baseFillScale = Vector3.one;
    private Vector3 lastHitPoint;

    private NPCBase holdTarget;
    private float elapsed;
    private float required;
    private bool completed;
    private bool blocked;

    private IXRRayProvider rayProvider;

    private void Reset()
    {
        rayProviderSource = GetComponentInParent<NearFarInteractor>();
        if (rayProviderSource == null)
        {
            rayProviderSource = GetComponentInParent<XRRayInteractor>();
        }
    }

    private void Awake()
    {
        rayProvider = rayProviderSource as IXRRayProvider;

        if (rayProvider == null)
        {
            rayProvider = GetComponentInParent<NearFarInteractor>();
        }

        if (rayProvider == null)
        {
            rayProvider = GetComponentInParent<XRRayInteractor>();
        }

        if (rayProvider == null)
        {
            Debug.LogError("[SuspectMark] No NearFarInteractor or XRRayInteractor found.", this);
        }

        if (fillRoot != null)
        {
            baseFillScale = fillRoot.transform.localScale;
        }
    }

    private void OnEnable()
    {
        holdAction.action?.Enable();
        SetFillVisible(false);
    }

    private void OnDisable()
    {
        CancelHold();
    }

    private void Update()
    {
        if (SuspectMarkManager.Instance == null || holdAction.action == null)
        {
            return;
        }

        if (!holdAction.action.IsPressed())
        {
            CancelHold();
            return;
        }

        NPCBase aimed = GetAimedNpc();
        if (aimed == null)
        {
            CancelHold();
            return;
        }

        if (aimed != holdTarget)
        {
            BeginHold(aimed);
        }

        if (completed || blocked)
        {
            return;
        }

        elapsed += Time.deltaTime;
        UpdateFillUI(aimed, Mathf.Clamp01(elapsed / required));

        if (elapsed >= required)
        {
            CompleteHold(aimed);
        }
    }

    private NPCBase GetAimedNpc()
    {
        if (rayProvider == null)
        {
            return null;
        }

        Transform origin = rayProvider.GetOrCreateRayOrigin();
        if (origin == null)
        {
            return null;
        }

        if (!Physics.Raycast(origin.position, origin.forward, out RaycastHit hit, maxDistance, raycastMask, triggerInteraction))
        {
            return null;
        }

        NPCBase npc = hit.collider.GetComponentInParent<NPCBase>();
        if (npc == null || npc.IsDead)
        {
            return null;
        }

        lastHitPoint = hit.point;
        return npc;
    }

    private void BeginHold(NPCBase npc)
    {
        SuspectMarkManager manager = SuspectMarkManager.Instance;
        bool alreadyMarked = manager.IsMarked(npc);

        holdTarget = npc;
        elapsed = 0f;
        completed = false;
        required = alreadyMarked ? unmarkHoldSeconds : markHoldSeconds;
        blocked = !alreadyMarked && !manager.CanMark;

        if (blocked)
        {
            Debug.Log($"[SuspectMark] Mark limit reached ({manager.MaxMarks}).");
            SetFillVisible(false);
            return;
        }

        UpdateFillUI(npc, 0f);
    }

    private void CompleteHold(NPCBase npc)
    {
        completed = true;
        SetFillVisible(false);

        SuspectMarkManager manager = SuspectMarkManager.Instance;
        if (manager.IsMarked(npc))
        {
            manager.Unmark(npc);
        }
        else
        {
            manager.TryMark(npc);
        }
    }

    private void CancelHold()
    {
        holdTarget = null;
        elapsed = 0f;
        completed = false;
        blocked = false;
        SetFillVisible(false);
    }

    private void UpdateFillUI(NPCBase npc, float amount)
    {
        if (fillRoot == null)
        {
            return;
        }

        SetFillVisible(true);

        if (fillImage != null)
        {
            fillImage.fillAmount = amount;
        }

        Transform root = fillRoot.transform;
        Camera cam = Camera.main;

        Vector3 position = lastHitPoint;
        if (cam != null)
        {
            Vector3 toCamera = cam.transform.position - lastHitPoint;
            float distance = toCamera.magnitude;

            if (distance > 0.0001f)
            {
                position += toCamera / distance * Mathf.Min(towardCameraOffset, distance);
            }

            if (scaleWithDistance)
            {
                root.localScale = baseFillScale * (distance / referenceDistance);
            }

            Vector3 away = position - cam.transform.position;
            if (away.sqrMagnitude > 0.0001f)
            {
                root.rotation = Quaternion.LookRotation(away);
            }
        }

        root.position = position;
    }

    private void SetFillVisible(bool visible)
    {
        if (fillRoot != null && fillRoot.activeSelf != visible)
        {
            fillRoot.SetActive(visible);
        }
    }
}