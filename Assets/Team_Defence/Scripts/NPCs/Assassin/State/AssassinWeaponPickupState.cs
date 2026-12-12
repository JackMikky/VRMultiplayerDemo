using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

public class AssassinWeaponPickupState : IState
{
    private const float NavMeshSampleDistance = 2.5f;
    private const float DefaultPickupDuration = 7.2f;
    private const float DefaultStandingPickupDuration = 6.0f;
    private const float StandingRecoveryDuration = 0.25f;

    private readonly AssassinNPC npc;
    private SearchableObject targetSearchableObject;
    private float nextSearchTime;
    private float nextPathUpdateTime;
    private float pickupStartTime;
    private bool isStandingUp;
    private float standUpEndTime;

    public AssassinWeaponPickupState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        targetSearchableObject = null;
        nextSearchTime = Time.time;
        nextPathUpdateTime = 0f;
        pickupStartTime = 0f;
        isStandingUp = false;
        standUpEndTime = 0f;

        npc.SetNavigationMode(useAgent: true);
        npc.ResetMovementAnimationFlags();

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            return;
        }

        npc.Agent.autoTraverseOffMeshLink = true;
        npc.SetAgentVelocity(npc.walkSpeed, isStopped: false);
    }

    public void Update()
    {
        if (isStandingUp)
        {
            if (Time.time >= standUpEndTime)
            {
                npc.ResumeAfterWeaponPickup();
            }
            return;
        }

        if (npc.CurrentEquipment != null)
        {
            npc.ResumeAfterWeaponPickup();
            return;
        }

        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            return;
        }

        if (targetSearchableObject != null && !targetSearchableObject.HasWeaponItems())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.WeaponSearchInterval;
        }

        if (targetSearchableObject == null)
        {
            npc.Agent.isStopped = true;
            npc.SyncMovementAnimation();

            if (Time.time >= nextSearchTime)
            {
                TryFindWeapon();
            }

            return;
        }

        if (HasReachedWeapon())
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
            }

            float pickupDuration = npc.WeaponPickupBehavior != null
                ? npc.WeaponPickupBehavior.GetPickupDuration(targetSearchableObject)
                : (targetSearchableObject.UsesStandingPose ? DefaultStandingPickupDuration : DefaultPickupDuration);
            if (Time.time - pickupStartTime < pickupDuration)
            {
                return;
            }

            if (targetSearchableObject != null)
            {
                bool usedStandingPose = targetSearchableObject.UsesStandingPose;
                ItemObject weapon = SelectBestWeapon(targetSearchableObject);
                if (weapon != null)
                {
                    if (npc.TryEquipWeapon(weapon))
                    {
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

                    targetSearchableObject.AddItem(weapon);
                    weapon.SetEnabled(false);
                }
            }

            ReleaseTarget();
            pickupStartTime = 0f;
            nextSearchTime = Time.time + npc.WeaponSearchInterval;
            return;
        }

        if (Time.time >= nextPathUpdateTime && !SetDestinationToTarget())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.WeaponSearchInterval;
            return;
        }

        if (!npc.Agent.pathPending && npc.Agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.WeaponSearchInterval;
            return;
        }

        npc.SyncMovementAnimation();
    }

    public void Exit()
    {
        ReleaseTarget();

        if (npc.Anim != null)
        {
            npc.Anim.SetBool(AnimationConstants.IsPicking, false);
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

    private void TryFindWeapon()
    {
        nextSearchTime = Time.time + npc.WeaponSearchInterval;

        SceneItemManager manager = SceneItemManager.Instance;
        if (manager == null)
        {
            return;
        }

        bool reserved = npc.WeaponPickupBehavior != null
            ? manager.TryReserveWeightedSearchableObjectWithWeapon(
                npc,
                searchable => npc.WeaponPickupBehavior.EvaluateContainerWeight(npc, searchable),
                out targetSearchableObject)
            : manager.TryReserveRandomSearchableObjectWithWeapon(npc, out targetSearchableObject);

        if (!reserved)
        {
            return;
        }

        if (!SetDestinationToTarget())
        {
            ReleaseTarget();
            nextSearchTime = Time.time + npc.WeaponSearchInterval;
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
        nextPathUpdateTime = Time.time + npc.WeaponSearchInterval;
        return true;
    }

    private bool HasReachedWeapon()
    {
        if (targetSearchableObject == null)
        {
            return false;
        }

        float pickupDistance = Mathf.Max(npc.WeaponPickupDistance, npc.Agent.stoppingDistance);
        return targetSearchableObject.IsWithinInteractionRange(npc.transform.position, pickupDistance)
            || (!npc.Agent.pathPending
                && npc.Agent.hasPath
                && npc.Agent.remainingDistance <= Mathf.Min(pickupDistance, 0.35f));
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

    private ItemObject SelectBestWeapon(SearchableObject searchable)
    {
        IReadOnlyList<ItemObject> availableWeapons = searchable.GetAvailableWeapons();
        if (availableWeapons == null || availableWeapons.Count == 0)
        {
            return null;
        }

        ItemObject selectedWeapon = npc.WeaponPickupBehavior != null
            ? npc.WeaponPickupBehavior.SelectBestWeapon(npc, availableWeapons)
            : availableWeapons.FirstOrDefault(item => item != null);

        if (selectedWeapon != null)
        {
            searchable.RemoveItem(selectedWeapon);
        }

        return selectedWeapon;
    }
}