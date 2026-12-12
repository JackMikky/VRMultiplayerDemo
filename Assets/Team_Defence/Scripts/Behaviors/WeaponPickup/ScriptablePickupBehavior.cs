using System.Collections.Generic;
using UnityEngine;

public abstract class ScriptablePickupBehavior : ScriptableBehaviorBase
{
    [Tooltip("Duration used for low/ground containers (crouching pickup).")]
    [SerializeField, Min(0f)] protected float pickupDuration = 7.2f;

    [Tooltip("Duration used for standing-height containers (dumpsters, stacked boxes).")]
    [SerializeField, Min(0f)] protected float standingPickupDuration = 6f;

    public float PickupDuration => pickupDuration;
    public float StandingPickupDuration => standingPickupDuration;

    public float GetPickupDuration(SearchableObject searchableObject)
    {
        return searchableObject != null && searchableObject.UsesStandingPose
            ? standingPickupDuration
            : pickupDuration;
    }

    public virtual float EvaluateContainerWeight(NPCBase npc, SearchableObject searchable) => 1f;

    public virtual bool ShouldPlantBombInSourceContainer(float? rollOverride = null) => false;

    public abstract ItemObject SelectBestWeapon(NPCBase npc, IReadOnlyList<ItemObject> availableWeapons);
}
