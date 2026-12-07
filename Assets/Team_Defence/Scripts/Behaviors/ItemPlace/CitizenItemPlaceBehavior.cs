using UnityEngine;

[CreateAssetMenu(fileName = "NewCitizenItemPlace", menuName = BehaviorConstants.ItemPlaceBehaviorMenuName + "CitizenItemPlace")]
public class CitizenItemPlaceBehavior : ScriptableItemPlaceBehavior
{
    public override void Enter(NPCBase npc)
    {
    }

    public override void UpdateBehavior(NPCBase npc)
    {
    }

    public override void Exit(NPCBase npc)
    {
    }

    public override bool PlaceItem(NPCBase npc, SearchableObject targetSearchableObject)
    {
        if (targetSearchableObject == null || !(npc is CitizenNPC citizen))
        {
            return false;
        }

        ItemObject heldItem = citizen.CurrentEquipment;
        if (heldItem == null || heldItem.ItemCategory != EquipmentCategory.Normal)
        {
            return false;
        }

        if (!heldItem.Drop())
        {
            return false;
        }

        targetSearchableObject.AddItem(heldItem);
        citizen.ClearEquipment();
        return true;
    }
}

