using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewCitizenItemPickup", menuName = BehaviorConstants.PickupBehaviorMenuName + "CitizenItemPickup")]
public class CitizenItemPickupBehavior : ScriptablePickupBehavior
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

    public override ItemObject SelectBestWeapon(NPCBase npc, IReadOnlyList<ItemObject> availableItems)
    {
        if (availableItems == null || availableItems.Count == 0)
        {
            return null;
        }

        List<ItemObject> normalCandidates = new List<ItemObject>();
        for (int i = 0; i < availableItems.Count; i++)
        {
            ItemObject candidate = availableItems[i];
            if (candidate != null && candidate.ItemCategory == EquipmentCategory.Normal)
            {
                normalCandidates.Add(candidate);
            }
        }

        if (normalCandidates.Count == 0)
        {
            return null;
        }

        return normalCandidates[Random.Range(0, normalCandidates.Count)];
    }
}

