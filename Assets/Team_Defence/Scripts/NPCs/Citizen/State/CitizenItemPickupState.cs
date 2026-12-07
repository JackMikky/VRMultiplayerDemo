using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

public class CitizenItemPickupState : IState
{
    private const float NavMeshSampleDistance = 2.5f;
    private const float DefaultPickupDuration = 7.2f;
    private const float DefaultStandingPickupDuration = 6.0f;
    private const float StandingRecoveryDuration = 0.25f;

    private readonly CitizenNPC npc;
    private SearchableObject targetSearchableObject;
    private float nextSearchTime;
    private float nextPathUpdateTime;
    private float pickupStartTime;
    private float searchDeadlineTime;
    private bool isStandingUp;
    private float standUpEndTime;

    public CitizenItemPickupState(CitizenNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        targetSearchableObject = null;
        nextSearchTime = Time.time;
        nextPathUpdateTime = 0f;
        pickupStartTime = 0f;
        searchDeadlineTime = Time.time + npc.ItemSearchTimeout;
        isStandingUp = false;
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
        if (isStandingUp)
        {
            if (Time.time >= standUpEndTime)
            {
                npc.ResumeAfterItemPickup();
            }
            return;
        }

        if (npc.CurrentEquipment != null)
        {
            npc.ResumeAfterItemPickup();
            return;
        }

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            npc.ResumeAfterItemPickup();
            return;
        }

        if (targetSearchableObject != null && !targetSearchableObject.HasNormalItems())
        {
            ReleaseTarget();
            searchDeadlineTime = Time.time + npc.ItemSearchTimeout;
            nextSearchTime = Time.time + npc.ItemSearchInterval;
        }

        if (targetSearchableObject == null)
        {
            npc.Agent.isStopped = true;
            npc.SyncPasserbyMovementAnimation();

            if (Time.time >= nextSearchTime)
            {
                TryFindNormalItemContainer();
            }

            if (targetSearchableObject == null && Time.time >= searchDeadlineTime)
            {
                npc.ResumeAfterItemPickup();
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
                npc.Anim.SetInteger(AnimationConstants.InteractPoseIndex, targetSearchableObject.InteractionPoseIndex);
                npc.Anim.SetBool(AnimationConstants.IsPicking, true);
            }

            if (pickupStartTime == 0f)
            {
                pickupStartTime = Time.time;
                npc.ItemPickupBehavior?.Enter(npc);
            }

            npc.ItemPickupBehavior?.UpdateBehavior(npc);

            float pickupDuration = npc.ItemPickupBehavior != null
                ? npc.ItemPickupBehavior.GetPickupDuration(targetSearchableObject)
                : (targetSearchableObject.UsesStandingPose ? DefaultStandingPickupDuration : DefaultPickupDuration);

            if (Time.time - pickupStartTime < pickupDuration)
            {
                return;
            }

            if (targetSearchableObject != null)
            {
                bool usedStandingPose = targetSearchableObject.UsesStandingPose;
                ItemObject normalItem = SelectNormalItem(targetSearchableObject);
                if (normalItem != null)
                {
                    if (npc.TryEquipNormalItem(normalItem))
                    {
                        npc.ItemPickupBehavior?.Exit(npc);
                        ReleaseTarget();

                        if (npc.Anim != null)
                        {
                            npc.Anim.SetBool(AnimationConstants.IsPicking, false);
                        }

                        isStandingUp = true;
                        float recoveryDuration = usedStandingPose
                            ? Mathf.Min(npc.StandUpDuration, StandingRecoveryDuration)
                            : npc.StandUpDuration;
                        standUpEndTime = Time.time + recoveryDuration;
                        return;
                    }

                    targetSearchableObject.AddItem(normalItem);
                    normalItem.SetEnabled(false);
                }
            }

            npc.ItemPickupBehavior?.Exit(npc);
            ReleaseTarget();
            npc.ResumeAfterItemPickup();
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
        if (pickupStartTime > 0f && !isStandingUp)
        {
            npc.ItemPickupBehavior?.Exit(npc);
        }

        ReleaseTarget();

        if (npc.Anim != null)
        {
            npc.Anim.SetBool(AnimationConstants.IsPicking, false);
            npc.Anim.SetInteger(AnimationConstants.InteractPoseIndex, 0);
        }

        if (npc.Agent != null && npc.Agent.enabled && npc.Agent.isOnNavMesh)
        {
            npc.Agent.ResetPath();
        }
    }

    public void Dispose()
    {
    }

    private void TryFindNormalItemContainer()
    {
        nextSearchTime = Time.time + npc.ItemSearchInterval;

        SceneItemManager manager = SceneItemManager.Instance;
        if (manager == null || !manager.TryReserveRandomSearchableObjectWithNormalItem(npc, out targetSearchableObject))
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
        nextPathUpdateTime = Time.time + npc.ItemSearchInterval;
        return true;
    }

    private bool HasReachedTarget()
    {
        if (targetSearchableObject == null)
        {
            return false;
        }

        float interactDistance = Mathf.Max(npc.ItemInteractDistance, npc.Agent.stoppingDistance);
        return targetSearchableObject.IsWithinInteractionRange(npc.transform.position, interactDistance)
            || (!npc.Agent.pathPending
                && npc.Agent.hasPath
                && npc.Agent.remainingDistance <= Mathf.Min(interactDistance, 0.35f));
    }

    private void ReleaseTarget()
    {
        if (targetSearchableObject != null)
        {
            SceneItemManager.Instance?.ReleaseSearchableReservation(npc, targetSearchableObject);
            targetSearchableObject = null;
        }
        pickupStartTime = 0f;
    }

    private ItemObject SelectNormalItem(SearchableObject searchable)
    {
        IReadOnlyList<ItemObject> availableNormalItems = searchable.GetAvailableNormalItems();
        if (availableNormalItems == null || availableNormalItems.Count == 0)
        {
            return null;
        }

        ItemObject selectedItem = npc.ItemPickupBehavior != null
            ? npc.ItemPickupBehavior.SelectBestWeapon(npc, availableNormalItems)
            : availableNormalItems.FirstOrDefault(item => item != null && item.ItemCategory == EquipmentCategory.Normal);

        if (selectedItem != null)
        {
            searchable.RemoveItem(selectedItem);
        }

        return selectedItem;
    }
}

