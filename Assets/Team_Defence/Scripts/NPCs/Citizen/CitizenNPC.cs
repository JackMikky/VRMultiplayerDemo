using System.Collections;
using UnityEngine;

public class CitizenNPC : NPCBase
{
    #region StateMachine

    public CitizenWatchingState WatchingState { get; private set; }
    public CitizenWalkingState WalkingState { get; private set; }
    public CitizenStayingState StayingState { get; private set; }
    public CitizenPasserbyState PasserbyState { get; private set; }
    public CitizenLeavingState LeavingState { get; private set; }

    public CitizenPanicState PanicState { get; private set; }

    public CitizenInteractedState InteractedState
    { get; private set; }

    public CitizenItemPickupState ItemPickupState { get; private set; }
    public CitizenItemPlaceState ItemPlaceState { get; private set; }

    [HideInInspector] public IState previousState;
    [HideInInspector] public CitizenState previousEnumState;
    [HideInInspector] public float interactionEndTime;

    #endregion StateMachine

    [Header("Citizen Type")]
    public CitizenType CitizenType = CitizenType.Audience;

    [Header("Stay Setting")]
    [Tooltip("Number of Staying animations selectable by StayingIndex")]
    [SerializeField, Min(1)] private int stayingAnimationCount = 1;

    public int StayingAnimationCount => stayingAnimationCount;

    [Header("Panic Setting")]
    [Tooltip("Number of Panic animations selectable by PanicIndex")]
    [SerializeField, Min(1)] private int panicAnimationCount = 1;

    public int PanicAnimationCount => panicAnimationCount;

    [Tooltip("How long a citizen stays panicked before calming down and returning to idle.")]
    [Min(0f)] public float panicDuration = 10f;

    [Header("Audience Settings")]
    [Tooltip("How long an audience member stays in Idle between two random Staying animations.")]
    [Min(0f)] public float minIdleInterval = 2f;

    [Min(0f)] public float maxIdleInterval = 6f;

    [Header("Passerby Settings")]
    [Tooltip("Total time a passerby stays at the venue before leaving.")]
    [Min(0f)] public float minVisitDuration = 40f;

    [Min(0f)] public float maxVisitDuration = 90f;

    [Tooltip("How long a passerby stands and watches the speech each time.")]
    [Min(0f)] public float minWatchDuration = 5f;

    [Min(0f)] public float maxWatchDuration = 12f;

    [Tooltip("How long a passerby pauses after reaching a roaming point.")]
    [Min(0f)] public float minPauseDuration = 2f;

    [Min(0f)] public float maxPauseDuration = 6f;

    [Tooltip("Idle time after standing still (and between animations) before the next random Staying animation starts.")]
    [Min(0.1f)] public float minReactionInterval = 4f;

    [Min(0.1f)] public float maxReactionInterval = 10f;

    [Tooltip("Chance to play another random animation after one finishes, if the stay time has not run out.")]
    [Range(0f, 1f)] public float animationRepeatChance = 0.5f;

    [Header("Passerby Item Decoy Settings")]
    [Tooltip("Enable passerby citizens to pick up or place normal items to confuse players.")]
    [SerializeField] private bool enableItemDecoyActions = true;

    [SerializeField] private Transform itemHoldPoint;

    [Tooltip("Keep held normal items visible in the citizen's hand. False matches assassins (hidden in hand).")]
    [SerializeField] private bool showHeldItemInHand = false;

    [Tooltip("Chance (0-1) for an empty-handed passerby to spawn carrying a random normal item.")]
    [SerializeField, Range(0f, 1f)] private float initialNormalItemChance = 0.3f;

    [Tooltip("Normal item prefabs (EquipmentCategory.Normal) that a passerby may spawn carrying.")]
    [SerializeField] private ItemObject[] initialNormalItemPrefabs;

    [Tooltip("Chance (0-1) to go pick up or place a normal item immediately upon entering, mimicking an assassin.")]
    [SerializeField, Range(0f, 1f)] private float immediateItemActionChance = 0.2f;

    [Tooltip("Chance (0-1) after each pause while roaming to go pick up (if empty-handed) or place (if holding an item) a normal item.")]
    [SerializeField, Range(0f, 1f)] private float roamItemActionChance = 0.3f;

    [Tooltip("Minimum cooldown in seconds between two item pickup/place actions for the same citizen.")]
    [SerializeField, Min(0f)] private float itemActionCooldown = 15f;

    [Tooltip("Chance (0-1) to leave the venue immediately after placing an item, mimicking a bomber leaving after planting.")]
    [SerializeField, Range(0f, 1f)] private float leaveAfterPlacingChance = 0.45f;

    [SerializeField, Min(0.1f)] private float itemInteractDistance = 1.15f;
    [SerializeField, Min(0.05f)] private float itemSearchInterval = 0.5f;

    [Tooltip("Maximum seconds to wait for an available SearchableObject before resuming normal roaming.")]
    [SerializeField, Min(0.5f)] private float itemSearchTimeout = 2.5f;

    [Tooltip("Extra time to wait after a crouch/pickup/place action completes so the stand-up animation can finish.")]
    [SerializeField, Min(0f)] private float standUpDuration = 0.5f;

    public bool EnableItemDecoyActions => enableItemDecoyActions;
    public Transform ItemHoldPoint => itemHoldPoint;
    public bool ShowHeldItemInHand => showHeldItemInHand;
    public float RoamItemActionChance => roamItemActionChance;
    public float ItemInteractDistance => itemInteractDistance;
    public float ItemSearchInterval => itemSearchInterval;
    public float ItemSearchTimeout => itemSearchTimeout;
    public float StandUpDuration => standUpDuration;

    #region Behavior Settings

    [Header("Behavior Assets")]
    [Header("Movement")]
    [SerializeField] private ScriptableMoveBehavior moveBehavior;

    public ScriptableMoveBehavior MoveBehavior => moveBehavior;

    [Header("Idle")]
    [SerializeField] private ScriptableIdleBehavior idleBehavior;

    public ScriptableIdleBehavior IdleBehavior => idleBehavior;

    [Header("Panic")]
    [SerializeField] private ScriptablePanicBehavior panicBehavior;

    public ScriptablePanicBehavior PanicBehavior => panicBehavior;

    [Header("Interacted")]
    [SerializeField] private ScriptableInteractedBehavior interactedBehavior;

    public ScriptableInteractedBehavior InteractedBehavior => interactedBehavior;

    [Header("Item Pickup / Place")]
    [SerializeField] private ScriptablePickupBehavior itemPickupBehavior;

    public ScriptablePickupBehavior ItemPickupBehavior => itemPickupBehavior;

    [SerializeField] private ScriptableItemPlaceBehavior itemPlaceBehavior;

    public ScriptableItemPlaceBehavior ItemPlaceBehavior => itemPlaceBehavior;

    [HideInInspector] public ScriptableBehaviorBase activePanicBehavior;

    private bool isMovingToGatheringPoint;
    private Vector3 gatheringPosition;
    private Transform audienceLookTarget;
    private Coroutine panicRoutine;
    private float nextAllowedItemActionTime;

    public bool IsMovingToGatheringPoint => isMovingToGatheringPoint;
    public Transform LookTarget => audienceLookTarget;

    #endregion Behavior Settings

    [Space(10)]
    [Header("Debug")]
    [SerializeField] private CitizenState currentState = CitizenState.Staying;

    protected override void Awake()
    {
        base.Awake();
        this.npcType = NPCType.Citizen;

        WatchingState = new CitizenWatchingState(this);
        WalkingState = new CitizenWalkingState(this);
        StayingState = new CitizenStayingState(this);
        PasserbyState = new CitizenPasserbyState(this);
        LeavingState = new CitizenLeavingState(this);
        InteractedState = new CitizenInteractedState(this);
        PanicState = new CitizenPanicState(this);
        ItemPickupState = new CitizenItemPickupState(this);
        ItemPlaceState = new CitizenItemPlaceState(this);

        EnsureItemHoldPoint();
    }

    protected override void OnSetupBehavior()
    {
        switch (this.CitizenType)
        {
            case CitizenType.Audience:
                ChangeToState(WatchingState, CitizenState.Watching);
                break;

            case CitizenType.Passerby:
                SetupInitialPasserbyEquipment();
                if (enableItemDecoyActions && Random.value < immediateItemActionChance && TryStartAvailableItemAction())
                {
                    break;
                }

                if (isMovingToGatheringPoint)
                    ChangeToState(WalkingState, CitizenState.Wandering);
                else
                    ChangeToState(PasserbyState, CitizenState.Roaming);
                break;

            case CitizenType.None:
            default:
                break;
        }
        NPCManager.Instance.RegisterCitizen(this);
    }

    protected override void OnUpdate()
    {
        if (StateMachine.CurrentState == WatchingState && audienceLookTarget != null)
        {
            LookAtPlayer(audienceLookTarget);
        }
    }

    public void ConfigureAudienceGathering(Vector3 position, Transform lookTarget)
    {
        gatheringPosition = position;
        audienceLookTarget = lookTarget;
        isMovingToGatheringPoint = true;
    }

    public void StartGatheringMovement()
    {
        SetNavigationMode(useAgent: true);
        SetAgentVelocity(Agent.speed, isStopped: false);
        ResetMovementAnimationFlags();

        if (Anim != null) Anim.SetBool(AnimationConstants.IsWalking, true);
        if (Agent != null && Agent.enabled && Agent.isOnNavMesh) Agent.SetDestination(gatheringPosition);
    }

    public void CompleteAudienceGathering()
    {
        isMovingToGatheringPoint = false;

        if (CitizenType == CitizenType.Passerby)
            ChangeToState(PasserbyState, CitizenState.Roaming);
        else
            ChangeToState(WatchingState, CitizenState.Watching);
    }

    public void ChangeToState(IState newState, CitizenState enumState)
    {
        StateMachine.ChangeState(newState);
        currentState = enumState;
    }

    public void Leave()
    {
        if (IsDead || StateMachine.CurrentState == LeavingState) return;

        ChangeToState(LeavingState, CitizenState.Leaving);
    }

    public void TriggerPanic(float delay = 0f)
    {
        if (IsDead || StateMachine.CurrentState == PanicState || StateMachine.CurrentState == LeavingState) return;

        if (delay > 0f)
        {
            if (panicRoutine == null) panicRoutine = StartCoroutine(PanicAfterDelay(delay));
            return;
        }

        EnterPanic();
    }

    private IEnumerator PanicAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        panicRoutine = null;

        if (IsDead || StateMachine.CurrentState == PanicState || StateMachine.CurrentState == LeavingState) yield break;
        EnterPanic();
    }

    private void EnterPanic()
    {
        ChangeToState(PanicState, CitizenState.Panic);
    }

    public void RecoverFromPanic()
    {
        if (CitizenType == CitizenType.Audience)
            ChangeToState(WatchingState, CitizenState.Watching);
        else
            ChangeToState(PasserbyState, CitizenState.Roaming);
    }

    public bool TryEquipNormalItem(ItemObject item)
    {
        if (currentEquipment != null || item == null || itemHoldPoint == null)
        {
            return false;
        }

        if (item.ItemCategory != EquipmentCategory.Normal)
        {
            Debug.LogWarning($"[{name}] Citizens can only equip Normal items; rejected {item.name} ({item.ItemCategory}).", this);
            return false;
        }

        if (!item.PickUp(itemHoldPoint))
        {
            return false;
        }

        item.SetVisible(showHeldItemInHand);
        currentEquipment = item;
        return true;
    }

    public void ClearEquipment()
    {
        currentEquipment = null;
    }

    public bool TryStartAvailableItemAction()
    {
        if (!enableItemDecoyActions || CitizenType != CitizenType.Passerby || IsDead)
        {
            return false;
        }

        if (Time.time < nextAllowedItemActionTime)
        {
            return false;
        }

        SceneItemManager manager = SceneItemManager.Instance;
        if (manager == null || itemHoldPoint == null)
        {
            return false;
        }

        if (currentEquipment == null)
        {
            if (!manager.HasAvailableSearchableObjectWithNormalItem())
            {
                return false;
            }

            isMovingToGatheringPoint = false;
            ChangeToState(ItemPickupState, CitizenState.ItemPicking);
            return true;
        }

        if (currentEquipment.ItemCategory == EquipmentCategory.Normal)
        {
            if (!manager.HasAvailableSearchableObjectForPlacement())
            {
                return false;
            }

            isMovingToGatheringPoint = false;
            ChangeToState(ItemPlaceState, CitizenState.ItemPlacing);
            return true;
        }

        return false;
    }

    public void ResumeAfterItemPickup()
    {
        nextAllowedItemActionTime = Time.time + itemActionCooldown;
        ChangeToState(PasserbyState, CitizenState.Roaming);
    }

    public void ResumeAfterItemPlace(bool placedSuccessfully)
    {
        nextAllowedItemActionTime = Time.time + itemActionCooldown;

        if (placedSuccessfully && Random.value < leaveAfterPlacingChance)
        {
            ChangeToState(LeavingState, CitizenState.Leaving);
            return;
        }

        ChangeToState(PasserbyState, CitizenState.Roaming);
    }

    public void SyncPasserbyMovementAnimation()
    {
        if (anim == null || agent == null || !agent.enabled)
        {
            return;
        }

        Vector3 horizontalVelocity = new Vector3(agent.velocity.x, 0f, agent.velocity.z);
        if (horizontalVelocity.sqrMagnitude > 0.0225f)
        {
            anim.SetBool(AnimationConstants.IsIdling, false);
            anim.SetBool(AnimationConstants.IsWalking, true);
        }
        else
        {
            anim.SetBool(AnimationConstants.IsWalking, false);
            anim.SetBool(AnimationConstants.IsIdling, true);
        }
    }

    private void EnsureItemHoldPoint()
    {
        if (itemHoldPoint != null)
        {
            return;
        }

        Transform[] children = GetComponentsInChildren<Transform>(true);
        Transform rightHand = null;
        for (int i = 0; i < children.Length; i++)
        {
            string childName = children[i].name;
            if (childName == "itemHoldPoint" || childName == "weaponHoldPoint")
            {
                itemHoldPoint = children[i];
                return;
            }

            if (rightHand == null && childName == "Hand_R")
            {
                rightHand = children[i];
            }
        }

        if (rightHand != null)
        {
            GameObject holdPointObject = new GameObject("itemHoldPoint");
            itemHoldPoint = holdPointObject.transform;
            itemHoldPoint.SetParent(rightHand, false);
            itemHoldPoint.localPosition = new Vector3(0.10740025f, 0.032399863f, -0.0012999382f);
            itemHoldPoint.localRotation = new Quaternion(-0.00000032037488f, 0.7071071f, -0.7071065f, 0.00000028125936f);
        }
    }

    private void SetupInitialPasserbyEquipment()
    {
        if (!enableItemDecoyActions || itemHoldPoint == null)
        {
            return;
        }

        if (currentEquipment != null)
        {
            if (currentEquipment.ItemCategory != EquipmentCategory.Normal)
            {
                Debug.LogWarning($"[{name}] Citizen initial equipment {currentEquipment.name} is not a Normal item; clearing reference.", this);
                currentEquipment = null;
                return;
            }

            currentEquipment.SetEnabled(false);
            currentEquipment.PickUp(itemHoldPoint);
            currentEquipment.SetVisible(showHeldItemInHand);
            return;
        }

        if (initialNormalItemPrefabs == null || initialNormalItemPrefabs.Length == 0 || Random.value >= initialNormalItemChance)
        {
            return;
        }

        int validCount = 0;
        for (int i = 0; i < initialNormalItemPrefabs.Length; i++)
        {
            if (initialNormalItemPrefabs[i] != null && initialNormalItemPrefabs[i].ItemCategory == EquipmentCategory.Normal)
            {
                validCount++;
            }
        }

        if (validCount == 0)
        {
            return;
        }

        int pick = Random.Range(0, validCount);
        for (int i = 0; i < initialNormalItemPrefabs.Length; i++)
        {
            ItemObject prefab = initialNormalItemPrefabs[i];
            if (prefab == null || prefab.ItemCategory != EquipmentCategory.Normal)
            {
                continue;
            }

            if (pick == 0)
            {
                ItemObject spawnedItem = Instantiate(prefab, itemHoldPoint.position, itemHoldPoint.rotation);
                if (!TryEquipNormalItem(spawnedItem))
                {
                    Destroy(spawnedItem.gameObject);
                }
                break;
            }

            pick--;
        }
    }

    protected override void Die(GameObject attacker)
    {
        if (StateMachine.CurrentState == ItemPickupState || StateMachine.CurrentState == ItemPlaceState)
        {
            StateMachine.CurrentState.Exit();
        }

        base.Die(attacker);

        if (panicRoutine != null)
        {
            StopCoroutine(panicRoutine);
            panicRoutine = null;
        }

        PlayDeathAnimation();
        NPCManager.Instance?.UnregisterCitizen(this);
    }

    public override void OnInteracted()
    {
        if (IsDead) return;

        base.OnInteracted();

        if (StateMachine.CurrentState != InteractedState)
        {
            previousState = StateMachine.CurrentState;
            previousEnumState = currentState;
        }

        ChangeToState(InteractedState, CitizenState.Interacted);
        Debug.Log($"{this.gameObject.name}:I'm Citizen");
    }
}