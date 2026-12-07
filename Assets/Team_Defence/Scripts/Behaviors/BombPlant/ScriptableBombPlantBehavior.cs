using UnityEngine;

public abstract class ScriptableBombPlantBehavior : ScriptableBehaviorBase
{
    [Tooltip("Duration used for low/ground containers (crouching bomb plant).")]
    [SerializeField, Min(0f)] protected float plantingDuration = 6.2f;

    [Tooltip("Duration used for standing-height containers (dumpsters, stacked boxes).")]
    [SerializeField, Min(0f)] protected float standingPlantingDuration = 5.4f;

    public float PlantingDuration => plantingDuration;
    public float StandingPlantingDuration => standingPlantingDuration;

    public float GetPlantingDuration(SearchableObject searchableObject)
    {
        return searchableObject != null && searchableObject.UsesStandingPose
            ? standingPlantingDuration
            : plantingDuration;
    }

    public abstract void PlantBomb(NPCBase npc, SearchableObject targetSearchableObject);
}