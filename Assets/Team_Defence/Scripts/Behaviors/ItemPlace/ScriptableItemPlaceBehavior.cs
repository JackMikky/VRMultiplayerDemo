using UnityEngine;

public abstract class ScriptableItemPlaceBehavior : ScriptableBehaviorBase
{
    [SerializeField, Min(0f)] protected float placingDuration = 11f;

    public float PlacingDuration => placingDuration;

    public abstract bool PlaceItem(NPCBase npc, SearchableObject targetSearchableObject);
}

