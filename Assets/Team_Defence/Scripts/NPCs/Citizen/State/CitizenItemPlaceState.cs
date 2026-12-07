using UnityEngine;
using UnityEngine.AI;

public class CitizenItemPlaceState : IState
{
    private const float NavMeshSampleDistance = 2f;
    private const float DefaultPlacingDuration = 11f;

    private readonly CitizenNPC npc;
    private SearchableObject targetSearchableObject;
    private float nextSearchTime;
    private float nextPathUpdateTime;
    private float placingStartTime;
    private float searchDeadlineTime;
    private bool hasPlacedItem;
    private float standUpEndTime;

    public CitizenItemPlaceState(CitizenNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        targetSearchableObject = null;
        nextSearchTime = Time.time;
        nextPathUpdateTime = 0f;
        placingStartTime = 0f;
        searchDeadlineTime = Time.time + npc.ItemSearchTimeout;
        hasPlacedItem = false;
        standUpEndTime = 0f;

        npc.SetNavigationMode(useAgent: true);
        npc.ResetMovementAnimationFlags();

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            return;
        }

        npc.Agent.autoTraverseOffMeshLink = true;
        npc.SetAgentVelocity(npc.Agent.speed, isStopped: false);
    }

    public void Update()
    {
        if (hasPlacedItem)
        {
            if (Time.time >= standUpEndTime)
            {
                npc.ResumeAfterItemPlace(placedSuccessfully: true);
            }
            return;
        }

        if (npc.CurrentEquipment == null || npc.CurrentEquipment.ItemCategory != EquipmentCategory.Normal)
        {
            npc.ResumeAfterItemPlace(placedSuccessfully: false);
            return;
        }

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            npc.ResumeAfterItemPlace(placedSuccessfully: false);
            return;
        }

        if (targetSearchableObject == null)
        {
            npc.Agent.isStopped = true;
            npc.SyncPasserbyMovementAnimation();

            if (Time.time >= nextSearchTime)
            {
                TryFindPlacementContainer();
            }

            if (targetSearchableObject == null && Time.time >= searchDeadlineTime)
            {
                npc.ResumeAfterItemPlace(placedSuccessfully: false);
            }

            return;
        }

        if (HasReachedTarget())
        {
            npc.Agent.isStopped = true;
            npc.LookAtTarget(targetSearchableObject.transform);
            npc.ResetMovementAnimationFlags();

            if (npc.Anim != null)
            {
                npc.Anim.SetBool(AnimationConstants.IsIdling, true);
            }

            if (placingStartTime == 0f)
            {
                placingStartTime = Time.time;
                if (npc.Anim != null)
                {
                    npc.Anim.SetBool(AnimationConstants.IsPlanting, true);
                }
                npc.ItemPlaceBehavior?.Enter(npc);
            }

            npc.ItemPlaceBehavior?.UpdateBehavior(npc);

            float placingDuration = npc.ItemPlaceBehavior != null
                ? npc.ItemPlaceBehavior.PlacingDuration
                : DefaultPlacingDuration;

            if (Time.time - placingStartTime >= placingDuration)
            {
                bool placed = PlaceNormalItem();
                npc.ItemPlaceBehavior?.Exit(npc);
                ReleaseTarget();

                if (npc.Anim != null)
                {
                    npc.Anim.SetBool(AnimationConstants.IsPlanting, false);
                }

                if (!placed)
                {
                    npc.ResumeAfterItemPlace(placedSuccessfully: false);
                    return;
                }

                hasPlacedItem = true;
                standUpEndTime = Time.time + npc.StandUpDuration;
            }

            return;
        }

        if (Time.time >= nextPathUpdateTime && !SetDestinationToTarget())
        {
            ReleaseTarget();
            searchDeadlineTime = Time.time + npc.ItemSearchTimeout;
            nextSearchTime = Time.time + npc.ItemSearchInterval;
            return;
        }

        if (!npc.Agent.pathPending && npc.Agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            ReleaseTarget();
            searchDeadlineTime = Time.time + npc.ItemSearchTimeout;
            nextSearchTime = Time.time + npc.ItemSearchInterval;
            return;
        }

        npc.SyncPasserbyMovementAnimation();
    }

    public void Exit()
    {
        if (placingStartTime > 0f && !hasPlacedItem)
        {
            npc.ItemPlaceBehavior?.Exit(npc);
        }

        ReleaseTarget();

        if (npc.Anim != null)
        {
            npc.Anim.SetBool(AnimationConstants.IsPlanting, false);
        }

        if (npc.Agent != null && npc.Agent.enabled && npc.Agent.isOnNavMesh)
        {
            npc.Agent.ResetPath();
        }
    }

    public void Dispose()
    {
    }

    private bool PlaceNormalItem()
    {
        if (targetSearchableObject == null || npc.CurrentEquipment == null)
        {
            return false;
        }

        if (npc.ItemPlaceBehavior != null)
        {
            return npc.ItemPlaceBehavior.PlaceItem(npc, targetSearchableObject);
        }

        ItemObject heldItem = npc.CurrentEquipment;
        if (heldItem.ItemCategory != EquipmentCategory.Normal || !heldItem.Drop())
        {
            return false;
        }

        targetSearchableObject.AddItem(heldItem);
        npc.ClearEquipment();
        return true;
    }

    private void TryFindPlacementContainer()
    {
        nextSearchTime = Time.time + npc.ItemSearchInterval;

        SceneItemManager manager = SceneItemManager.Instance;
        if (manager == null || !manager.TryReserveRandomSearchableObjectForPlacement(npc, out targetSearchableObject))
        {
            return;
        }

        if (!SetDestinationToTarget())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.ItemSearchInterval;
        }
    }

    private bool SetDestinationToTarget()
    {
        if (targetSearchableObject == null || npc.Agent == null || !npc.Agent.isOnNavMesh)
        {
            return false;
        }

        if (!NavMesh.SamplePosition(
                targetSearchableObject.transform.position,
                out NavMeshHit navHit,
                NavMeshSampleDistance,
                npc.Agent.areaMask))
        {
            return false;
        }

        if (!npc.Agent.SetDestination(navHit.position))
        {
            return false;
        }

        npc.Agent.isStopped = false;
        nextPathUpdateTime = Time.time + 0.25f;
        return true;
    }

    private bool HasReachedTarget()
    {
        if (targetSearchableObject == null)
        {
            return false;
        }

        Vector3 offset = targetSearchableObject.transform.position - npc.transform.position;
        offset.y = 0f;

        float interactDistance = Mathf.Max(npc.ItemInteractDistance, npc.Agent.stoppingDistance);
        return offset.sqrMagnitude <= interactDistance * interactDistance
            || (!npc.Agent.pathPending
                && npc.Agent.hasPath
                && npc.Agent.remainingDistance <= interactDistance);
    }

    private void ReleaseTarget()
    {
        if (targetSearchableObject != null)
        {
            SceneItemManager.Instance?.ReleaseSearchableReservation(npc, targetSearchableObject);
            targetSearchableObject = null;
        }
        placingStartTime = 0f;
    }
}

