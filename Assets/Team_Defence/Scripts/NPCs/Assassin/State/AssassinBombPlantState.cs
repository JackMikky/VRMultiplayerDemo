using UnityEngine;
using UnityEngine.AI;

public class AssassinBombPlantState : IState
{
    private const float NavMeshSampleDistance = 2.5f;
    private const float DefaultPlantingDuration = 6.2f;
    private const float DefaultStandingPlantingDuration = 5.4f;
    private const float StandingRecoveryDuration = 0.25f;

    private readonly AssassinNPC npc;
    private SearchableObject targetSearchableObject;
    private float nextSearchTime;
    private float nextPathUpdateTime;
    private float plantingStartTime;
    private bool hasPlantedBomb;
    private float standUpEndTime;

    public AssassinBombPlantState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        targetSearchableObject = null;
        nextSearchTime = Time.time;
        nextPathUpdateTime = 0f;
        plantingStartTime = 0f;
        hasPlantedBomb = false;
        standUpEndTime = 0f;

        npc.SetNavigationMode(useAgent: true);
        npc.ResetMovementAnimationFlags();

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            Debug.LogWarning($"[{npc.name}] Agent is not available for bomb planting.", npc);
            return;
        }

        npc.Agent.autoTraverseOffMeshLink = true;
        npc.SetAgentVelocity(npc.walkSpeed, isStopped: false);

        Debug.Log($"[{npc.name}] Entered BombPlantState, starting to search for target location.");
    }

    public void Update()
    {
        if (hasPlantedBomb)
        {
            if (Time.time >= standUpEndTime)
            {
                ResumeNormalBehavior();
            }
            return;
        }

        if (npc.CurrentEquipment == null || npc.CurrentEquipment.ItemCategory != EquipmentCategory.Bomb)
        {
            npc.ChangeToState(npc.WanderingState, AssassinState.Wandering);
            return;
        }

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            return;
        }

        if (targetSearchableObject != null && !targetSearchableObject.HasWeaponItems())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.BombSearchInterval;
        }

        if (targetSearchableObject == null)
        {
            npc.Agent.isStopped = true;
            npc.SyncMovementAnimation();

            if (Time.time >= nextSearchTime)
            {
                TryFindSearchableObject();
            }

            return;
        }

        if (HasReachedSearchable())
        {
            npc.Agent.isStopped = true;
            npc.LookAtTarget(targetSearchableObject.transform);
            npc.ResetMovementAnimationFlags();
            if (npc.Anim != null)
            {
                npc.Anim.SetBool(AnimationConstants.IsIdling, true);
            }

            if (plantingStartTime == 0f)
            {
                plantingStartTime = Time.time;
                if (npc.Anim != null)
                {
                    npc.Anim.SetInteger(AnimationConstants.InteractPoseIndex, targetSearchableObject.InteractionPoseIndex);
                    npc.Anim.SetBool(AnimationConstants.IsPlanting, true);
                }
            }

            float plantingDuration = npc.BombPlantBehavior != null
                ? npc.BombPlantBehavior.GetPlantingDuration(targetSearchableObject)
                : (targetSearchableObject.UsesStandingPose ? DefaultStandingPlantingDuration : DefaultPlantingDuration);
            if (Time.time - plantingStartTime >= plantingDuration)
            {
                bool usedStandingPose = targetSearchableObject.UsesStandingPose;
                npc.BombPlantBehavior?.PlantBomb(npc, targetSearchableObject);
                ReleaseTarget();

                if (npc.Anim != null)
                {
                    npc.Anim.SetBool(AnimationConstants.IsPlanting, false);
                }

                hasPlantedBomb = true;
                float recoveryDuration = usedStandingPose
                    ? Mathf.Min(npc.StandUpDuration, StandingRecoveryDuration)
                    : npc.StandUpDuration;
                standUpEndTime = Time.time + recoveryDuration;
                return;
            }

            return;
        }

        if (Time.time >= nextPathUpdateTime && !SetDestinationToTarget())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.BombSearchInterval;
            return;
        }

        if (!npc.Agent.pathPending && npc.Agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.BombSearchInterval;
            return;
        }

        npc.SyncMovementAnimation();
    }

    public void Exit()
    {
        ReleaseTarget();

        if (npc.Anim != null)
        {
            npc.Anim.SetBool(AnimationConstants.IsPlanting, false);
            npc.Anim.SetInteger(AnimationConstants.InteractPoseIndex, 0);
        }

        if (npc.Agent != null && npc.Agent.enabled)
        {
            if (npc.Agent.isOnNavMesh)
            {
                npc.Agent.ResetPath();
            }

            npc.Agent.autoTraverseOffMeshLink = false;
        }
    }

    public void Dispose()
    {
    }

    private void TryFindSearchableObject()
    {
        nextSearchTime = Time.time + npc.BombSearchInterval;

        SceneItemManager manager = SceneItemManager.Instance;
        if (manager == null)
        {
            Debug.LogWarning($"[{npc.name}] SceneItemManager not found!", npc);
            return;
        }

        if (!manager.TryReserveRandomSearchableObjectWithWeapon(npc, out targetSearchableObject))
        {
            Debug.Log($"[{npc.name}] No available searchable objects found for bomb planting.");
            return;
        }

        Debug.Log($"[{npc.name}] Found target searchable object: {targetSearchableObject.name}");

        if (!SetDestinationToTarget())
        {
            Debug.LogWarning($"[{npc.name}] Failed to set destination to target {targetSearchableObject.name}", npc);
            ReleaseTarget();
            nextSearchTime = Time.time + npc.BombSearchInterval;
        }
    }

    private bool SetDestinationToTarget()
    {
        if (targetSearchableObject == null || npc.Agent == null || !npc.Agent.isOnNavMesh)
        {
            return false;
        }

        if (!targetSearchableObject.TryGetInteractionNavMeshPosition(
                npc.transform.position,
                npc.Agent.areaMask,
                NavMeshSampleDistance,
                out Vector3 navPosition))
        {
            return false;
        }

        if (!npc.Agent.SetDestination(navPosition))
        {
            return false;
        }

        npc.Agent.isStopped = false;
        nextPathUpdateTime = Time.time + 0.25f;
        return true;
    }

    private bool HasReachedSearchable()
    {
        if (targetSearchableObject == null)
        {
            return false;
        }

        float plantDistance = Mathf.Max(npc.BombPlantDistance, npc.Agent.stoppingDistance);
        return targetSearchableObject.IsWithinInteractionRange(npc.transform.position, plantDistance)
            || (!npc.Agent.pathPending
                && npc.Agent.hasPath
                && npc.Agent.remainingDistance <= Mathf.Min(plantDistance, 0.35f));
    }

    private void ReleaseTarget()
    {
        if (targetSearchableObject != null)
        {
            SceneItemManager.Instance?.ReleaseSearchableReservation(npc, targetSearchableObject);
            targetSearchableObject = null;
        }
        plantingStartTime = 0f;
    }

    private void ResumeNormalBehavior()
    {
        npc.ChangeToState(npc.LeavingState, AssassinState.Leaving);
    }
}