using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

#if UNITY_EDITOR

using UnityEditor;

#endif

public enum NPCType
{
    Assassin,
    Citizen,
    Police,
    VIP
}

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(NavMeshObstacle))]
public abstract class NPCBase : MonoBehaviour, IDamageable
{
    protected NPCType npcType = NPCType.Citizen;
    [HideInInspector] public NPCType NpcType => npcType;

    protected StateMachine StateMachine { get; private set; }

    [Header("NavMesh Settings")]
    protected Transform target { get; private set; }

    public Transform Target => target;

    protected NavMeshAgent agent;
    public NavMeshAgent Agent => agent;

    protected NavMeshObstacle obstacle;
    public NavMeshObstacle Obstacle => obstacle;

    [Space(10)]
    protected Renderer myRenderer;

    protected Animator anim;
    public Animator Anim => anim;

    [HideInInspector] public float nextIdleActionTime;
    [HideInInspector] public int[] cachedIdleAnimationHashes;
    [HideInInspector] public float currentWaypointStayDuration;

    [Space(10)]
    [Header("Visual Feedback")]
    [SerializeField] private GameObject mark;

    [Tooltip("Marker shown while the player suspects this NPC. Independent from 'mark', which the Interacted states toggle.")]
    [SerializeField] private GameObject suspectMark;

    [Space(10)]
    [Header("Equipment")]
    [SerializeField] protected ItemObject currentEquipment;

    public ItemObject CurrentEquipment => currentEquipment;

    [Space(10)]
    [Header("Health Settings")]
    [SerializeField] protected float maxHealth = 100f;

    [Space(10)]
    [Header("Events")]
    public UnityEvent onDead;

    public UnityEvent onDamaged;

    protected float currentHealth;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead { get; private set; }

    #region XR Settings

    private XRSimpleInteractable interactable;

    #endregion XR Settings

    #region Debug Settings

    [Space(10)]
    [Header("Debug Settings")]
    [Tooltip("Show current state, target and health info above the NPC in the Scene view")]
    [SerializeField] private bool showDebugStateLabel = false;

    [Tooltip("Vertical offset for the debug label above the NPC's head")]
    [SerializeField] private float debugLabelHeightOffset = 2.2f;

    #endregion Debug Settings

    /// <summary>
    /// Exposes the current state's type name for debugging/inspection purposes
    /// </summary>
    public string CurrentStateName => StateMachine?.CurrentState != null
        ? StateMachine.CurrentState.GetType().Name
        : "None";

    protected virtual void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        obstacle = GetComponent<NavMeshObstacle>();
        myRenderer = GetComponentInChildren<Renderer>();
        anim = GetComponentInChildren<Animator>();
        StateMachine = new StateMachine();
        if (interactable == null)
        {
            interactable = GetComponent<XRSimpleInteractable>();
        }

        currentHealth = maxHealth;
    }

    protected virtual void Start()
    {
        Initialize();
    }

    protected virtual void OnEnable()
    {
        if (interactable != null)
        {
            interactable.selectEntered.AddListener(HandleSelectEntered);
        }
    }

    protected virtual void OnDisable()
    {
        if (interactable != null)
        {
            interactable.selectEntered.RemoveListener(HandleSelectEntered);
        }
    }

    private void HandleSelectEntered(SelectEnterEventArgs args)
    {
        OnInteracted();
    }

    private void Update()
    {
        if (IsDead) return;

        StateMachine.Update();

        OnUpdate();
    }

    protected virtual void OnUpdate()
    {
    }

    public void LookAtPlayer(Transform player)
    {
        LookAtTarget(player);
    }

    public void LookAtTarget(Transform lookTarget)
    {
        if (lookTarget == null) return;

        Vector3 direction = lookTarget.position - transform.position;
        direction.y = 0;

        if (direction != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 5f);
        }
    }

    public virtual void Initialize()
    {
        OnSetupBehavior();
    }

    public void SetNavMeshTarget(Transform target)
    {
        this.target = target;
    }

    public void SetNavigationMode(bool useAgent)
    {
        if (useAgent)
        {
            if (obstacle != null) obstacle.enabled = false;
            if (agent != null) agent.enabled = true;
        }
        else
        {
            if (agent != null) agent.enabled = false;
            if (obstacle != null) obstacle.enabled = true;
        }
    }

    /// <summary>
    /// Safely reset all base locomotion animation state flags.
    /// Prevent blending errors where walking or idle animations play while running
    /// </summary>
    public void ResetMovementAnimationFlags()
    {
        if (anim == null) return;

        SetBoolIfExists(AnimationConstants.IsWalking, false);
        SetBoolIfExists(AnimationConstants.IsRunning, false);
        SetBoolIfExists(AnimationConstants.IsIdling, false);
    }

    private System.Collections.Generic.HashSet<int> animParameterHashes;

    /// <summary>
    /// Set a bool parameter only if the Animator Controller defines it (different NPC controllers have different parameters).
    /// </summary>
    public void SetBoolIfExists(int hash, bool value)
    {
        if (anim == null || anim.runtimeAnimatorController == null) return;

        if (animParameterHashes == null)
        {
            animParameterHashes = new System.Collections.Generic.HashSet<int>();
            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                animParameterHashes.Add(p.nameHash);
            }
        }

        if (animParameterHashes.Contains(hash)) anim.SetBool(hash, value);
    }

    /// <summary>
    /// Safely modify the movement speed and halt state of pathfinding entities
    /// Includes built-in safety checks for component activation status and mesh baking bounds
    /// </summary>
    public void SetAgentVelocity(float speed, bool isStopped)
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.speed = speed;
            agent.isStopped = isStopped;
        }
    }

    // ==========================================

    protected abstract void OnSetupBehavior();

    public virtual void OnInteracted()
    {
    }

    public bool IsArrested { get; private set; }

    public virtual void OnArrested()
    {
        IsArrested = true;
    }

    public void ShowMark(bool show)
    {
        if (mark != null) mark.SetActive(show);
    }

    public bool IsSuspectMarked { get; private set; }

    public void SetSuspectMarked(bool marked)
    {
        IsSuspectMarked = marked;

        if (suspectMark == null && marked)
        {
            SpawnSuspectMark();
        }

        if (suspectMark != null) suspectMark.SetActive(marked);
    }

    private void SpawnSuspectMark()
    {
        SuspectMarkManager manager = SuspectMarkManager.Instance;
        if (manager == null || manager.MarkPrefab == null) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!hasBounds)
            {
                bounds = renderers[i].bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
        }

        Vector3 worldPos = new Vector3(transform.position.x, bounds.max.y + manager.MarkHeightOffset, transform.position.z);
        suspectMark = Instantiate(manager.MarkPrefab, worldPos, Quaternion.identity, transform);
    }

    public virtual void TakeDamage(float amount, GameObject attacker)
    {
        if (IsDead) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        onDamaged?.Invoke();

        if (currentHealth <= 0f)
        {
            Die(attacker);
        }
    }

    protected virtual void Die(GameObject attacker)
    {
        IsDead = true;
        SceneItemManager.Instance?.ReleaseAllReservations(this);
        onDead?.Invoke();
        Debug.Log($"[{name}] has died, killed by {attacker?.name ?? "Unknown"}");

        SetAgentVelocity(0f, isStopped: true);
    }

    protected void PlayDeathAnimation()
    {
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            agent.ResetPath();
        }

        if (anim == null) return;

        anim.SetBool(AnimationConstants.IsWalking, false);
        anim.SetBool(AnimationConstants.IsRunning, false);
        anim.SetBool(AnimationConstants.IsIdling, false);
        anim.SetBool(AnimationConstants.Staying, false);
        anim.SetBool(AnimationConstants.IsPanic, false);
        anim.SetBool(AnimationConstants.IsDead, true);
    }

#if UNITY_EDITOR

    private void OnDrawGizmos()
    {
        if (!showDebugStateLabel) return;

        Vector3 labelPosition = transform.position + Vector3.up * debugLabelHeightOffset;

        string stateName = Application.isPlaying ? CurrentStateName : "N/A";
        string targetName = target != null ? target.name : "None";
        string healthInfo = Application.isPlaying ? $"{currentHealth:0}/{maxHealth:0}" : $"{maxHealth:0}/{maxHealth:0}";

        string label = $"[{npcType}] {name}\nState: {stateName}\nTarget: {targetName}\nHP: {healthInfo}";

        DrawDebugLabelWithBackground(labelPosition, label, IsDead ? Color.red : Color.white);
    }

    private void DrawDebugLabelWithBackground(Vector3 worldPosition, string text, Color textColor)
    {
        Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;

        GUIStyle style = new GUIStyle(EditorStyles.boldLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = textColor },
            fontSize = 12
        };

        Handles.BeginGUI();

        Vector2 screenPoint = HandleUtility.WorldToGUIPoint(worldPosition);
        Vector2 size = style.CalcSize(new GUIContent(text));
        Rect backgroundRect = new Rect(screenPoint.x - size.x / 2f - 4f, screenPoint.y - size.y / 2f - 2f, size.x + 8f, size.y + 4f);

        Color previousColor = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(backgroundRect, EditorGUIUtility.whiteTexture);
        GUI.color = previousColor;

        GUI.Label(backgroundRect, text, style);

        Handles.EndGUI();

        Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
    }

#endif
}