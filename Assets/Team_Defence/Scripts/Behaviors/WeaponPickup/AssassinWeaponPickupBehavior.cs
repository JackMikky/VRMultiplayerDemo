using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewAssassinWeaponPickup", menuName = BehaviorConstants.PickupBehaviorMenuName + "AssassinWeaponPickup")]
public class AssassinWeaponPickupBehavior : ScriptablePickupBehavior
{
    [Header("Bomb Handling After Selection")]
    [Tooltip("Probability [0..1] that an assassin arms a picked TimedBomb directly inside the source container instead of relocating to another container.")]
    [SerializeField, Range(0f, 1f)] private float directPlantInSourceContainerChance = 0.5f;

    public float DirectPlantInSourceContainerChance => directPlantInSourceContainerChance;

    public override void Enter(NPCBase npc)
    {
    }

    public override void UpdateBehavior(NPCBase npc)
    {
    }

    public override void Exit(NPCBase npc)
    {
    }

    public override float EvaluateContainerWeight(NPCBase npc, SearchableObject searchable)
    {
        if (searchable == null)
        {
            return 0f;
        }

        IReadOnlyList<ItemObject> availableWeapons = searchable.GetAvailableWeapons();
        if (availableWeapons == null || availableWeapons.Count == 0)
        {
            return 0f;
        }

        AssassinPersonalityProfile personality = ResolvePersonality(npc);
        HashSet<EquipmentCategory> seenCategories = new HashSet<EquipmentCategory>();
        float totalWeight = 0f;

        for (int i = 0; i < availableWeapons.Count; i++)
        {
            ItemObject candidate = availableWeapons[i];
            if (candidate == null || !seenCategories.Add(candidate.ItemCategory))
            {
                continue;
            }

            float weight = GetCategoryWeight(personality, candidate.ItemCategory);
            if (weight > 0f)
            {
                totalWeight += weight;
            }
        }

        return totalWeight;
    }

    public override bool ShouldPlantBombInSourceContainer(float? rollOverride = null)
    {
        if (directPlantInSourceContainerChance <= 0f)
        {
            return false;
        }

        if (directPlantInSourceContainerChance >= 1f)
        {
            return true;
        }

        float roll = rollOverride ?? UnityEngine.Random.value;
        return roll < directPlantInSourceContainerChance;
    }

    public override ItemObject SelectBestWeapon(NPCBase npc, IReadOnlyList<ItemObject> availableWeapons)
    {
        return SelectBestWeapon(npc, availableWeapons, null, null);
    }

    public ItemObject SelectBestWeapon(
        NPCBase npc,
        IReadOnlyList<ItemObject> availableWeapons,
        Func<float, float> rollSelector,
        Func<int, int> indexSelector)
    {
        if (availableWeapons == null || availableWeapons.Count == 0)
        {
            return null;
        }

        List<ItemObject> allValid = new List<ItemObject>();
        Dictionary<EquipmentCategory, List<ItemObject>> byCategory = new Dictionary<EquipmentCategory, List<ItemObject>>();
        List<EquipmentCategory> categoryOrder = new List<EquipmentCategory>();

        for (int i = 0; i < availableWeapons.Count; i++)
        {
            ItemObject candidate = availableWeapons[i];
            if (candidate == null)
            {
                continue;
            }

            allValid.Add(candidate);
            if (!byCategory.TryGetValue(candidate.ItemCategory, out List<ItemObject> bucket))
            {
                bucket = new List<ItemObject>();
                byCategory.Add(candidate.ItemCategory, bucket);
                categoryOrder.Add(candidate.ItemCategory);
            }

            bucket.Add(candidate);
        }

        if (allValid.Count == 0)
        {
            return null;
        }

        AssassinPersonalityProfile personality = ResolvePersonality(npc);
        bool hasPositiveWeight = false;
        for (int i = 0; i < categoryOrder.Count; i++)
        {
            if (GetCategoryWeight(personality, categoryOrder[i]) > 0f)
            {
                hasPositiveWeight = true;
                break;
            }
        }

        if (!hasPositiveWeight)
        {
            return PickAtRandomIndex(allValid, indexSelector);
        }

        EquipmentCategory selectedCategory = WeightedRandomSelector.Select(
            categoryOrder,
            category => GetCategoryWeight(personality, category),
            rollSelector,
            indexSelector);

        return PickAtRandomIndex(byCategory[selectedCategory], indexSelector);
    }

    private static AssassinPersonalityProfile ResolvePersonality(NPCBase npc)
    {
        return npc is AssassinNPC assassin ? assassin.PersonalityProfile : null;
    }

    private static float GetCategoryWeight(AssassinPersonalityProfile personality, EquipmentCategory category)
    {
        return personality != null ? Mathf.Max(0f, personality.GetWeaponWeight(category)) : 1f;
    }

    private static ItemObject PickAtRandomIndex(List<ItemObject> items, Func<int, int> indexSelector)
    {
        if (items == null || items.Count == 0)
        {
            return null;
        }

        int index = indexSelector != null
            ? Mathf.Clamp(indexSelector(items.Count), 0, items.Count - 1)
            : UnityEngine.Random.Range(0, items.Count);
        return items[index];
    }
}