using UnityEngine;

public abstract class ScriptableItemPlaceBehavior : ScriptableBehaviorBase
{
    [Tooltip("Duration used for low/ground containers (crouching item placement).")]
    [SerializeField, Min(0f)] protected float placingDuration = 6.2f;

    [Tooltip("Duration used for standing-height containers (dumpsters, stacked boxes).")]
    [SerializeField, Min(0f)] protected float standingPlacingDuration = 5.4f;

    public float PlacingDuration => placingDuration;
    public float StandingPlacingDuration => standingPlacingDuration;

    public float GetPlacingDuration(SearchableObject searchableObject)
    {
        return searchableObject != null && searchableObject.UsesStandingPose
            ? standingPlacingDuration
            : placingDuration;
    }

    public abstract bool PlaceItem(NPCBase npc, SearchableObject targetSearchableObject);
}

