using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class WeaponSelectionWeightTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    private sealed class StubEquipmentAsset : ScriptableEquipmentBase
    {
        public override void UseEquipment(Transform user, Transform target, ItemObject weaponContext) { }
    }

    [TearDown]
    public void TearDown()
    {
        SetStaticProperty(typeof(SceneItemManager), "Instance", null);

        for (int i = createdObjects.Count - 1; i >= 0; i--)
        {
            if (createdObjects[i] != null)
            {
                Object.DestroyImmediate(createdObjects[i]);
            }
        }
        createdObjects.Clear();
    }

    [Test]
    public void SelectBestWeapon_NeverPicksZeroWeightCategory_EvenWhenRollIsZero()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var profile = CreateProfile(
            (EquipmentCategory.Melee, 0f),
            (EquipmentCategory.Gun, 100f));
        var assassin = CreateAssassin("Assassin_ZeroWeight", profile, pickupBehavior);

        var knife = CreateWeaponItem("Knife", EquipmentCategory.Melee);
        var pistol = CreateWeaponItem("Pistol", EquipmentCategory.Gun);

        // Even with roll=0 on [Knife(0), Pistol(100)], Knife must never be chosen.
        ItemObject picked = pickupBehavior.SelectBestWeapon(
            assassin,
            new List<ItemObject> { knife, pistol },
            rollSelector: _ => 0f,
            indexSelector: _ => 0);

        Assert.AreSame(pistol, picked, "Zero-weight weapon category must be excluded even when roll equals 0.");
    }

    [Test]
    public void SelectBestWeapon_DeduplicatesCategories_SoMultipleKnivesDoNotDiluteGunWeight()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var profile = CreateProfile(
            (EquipmentCategory.Melee, 50f),
            (EquipmentCategory.Gun, 50f));
        var assassin = CreateAssassin("Assassin_CategoryDedup", profile, pickupBehavior);

        var knife1 = CreateWeaponItem("Knife_1", EquipmentCategory.Melee);
        var knife2 = CreateWeaponItem("Knife_2", EquipmentCategory.Melee);
        var knife3 = CreateWeaponItem("Knife_3", EquipmentCategory.Melee);
        var pistol = CreateWeaponItem("Pistol", EquipmentCategory.Gun);

        var candidates = new List<ItemObject> { knife1, knife2, knife3, pistol };

        // Total category weight should be 50 (Melee) + 50 (Gun) = 100, NOT 150 + 50 = 200.
        float observedTotalWeight = -1f;
        ItemObject picked = pickupBehavior.SelectBestWeapon(
            assassin,
            candidates,
            rollSelector: total =>
            {
                observedTotalWeight = total;
                return total * 0.6f; // > 50, must land in Gun (50..100)
            },
            indexSelector: _ => 0);

        Assert.AreEqual(100f, observedTotalWeight, 0.001f, "Category deduplication must sum each category weight once.");
        Assert.AreSame(pistol, picked, "Roll at 60% of total weight must pick Gun when Melee and Gun are 50/50.");
    }

    [Test]
    public void SelectBestWeapon_FallsBackGracefully_WhenAllAvailableWeightsAreZero()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var profile = CreateProfile(
            (EquipmentCategory.Melee, 0f),
            (EquipmentCategory.Bomb, 0f));
        var assassin = CreateAssassin("Assassin_AllZeroFallback", profile, pickupBehavior);

        var knife = CreateWeaponItem("Knife", EquipmentCategory.Melee);
        var bomb = CreateWeaponItem("Bomb", EquipmentCategory.Bomb);

        ItemObject picked = pickupBehavior.SelectBestWeapon(
            assassin,
            new List<ItemObject> { knife, bomb },
            rollSelector: _ => 0f,
            indexSelector: count => count - 1);

        Assert.AreSame(bomb, picked, "Should fall back cleanly among non-null candidates when all weights are zero.");
    }

    [Test]
    public void EvaluateContainerWeight_DeduplicatesCategoriesAndIgnoresZeroWeights()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var profile = CreateProfile(
            (EquipmentCategory.Melee, 80f),
            (EquipmentCategory.Gun, 20f),
            (EquipmentCategory.Bomb, 0f));
        var assassin = CreateAssassin("Assassin_EvalContainer", profile, pickupBehavior);

        var containerWithMeleeAndGun = CreateSearchable(
            "Container_MeleeGun",
            CreateWeaponItem("Knife_A", EquipmentCategory.Melee),
            CreateWeaponItem("Knife_B", EquipmentCategory.Melee),
            CreateWeaponItem("Pistol", EquipmentCategory.Gun));
        var containerWithOnlyBomb = CreateSearchable(
            "Container_BombOnly",
            CreateWeaponItem("Bomb", EquipmentCategory.Bomb));

        float weightA = pickupBehavior.EvaluateContainerWeight(assassin, containerWithMeleeAndGun);
        float weightB = pickupBehavior.EvaluateContainerWeight(assassin, containerWithOnlyBomb);

        Assert.AreEqual(100f, weightA, 0.001f, "Container weight must deduplicate Melee(80) + Gun(20) = 100.");
        Assert.AreEqual(0f, weightB, 0.001f, "Container with only 0-weight weapons must evaluate to 0.");
    }

    [Test]
    public void TryReserveWeightedSearchableObjectWithWeapon_UsesWeightsAndSkipsZeroWeightUnlessNoPositiveExists()
    {
        var managerGo = new GameObject("SceneItemManager_Test");
        createdObjects.Add(managerGo);
        var manager = managerGo.AddComponent<SceneItemManager>();
        SetStaticProperty(typeof(SceneItemManager), "Instance", manager);

        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var profile = CreateProfile(
            (EquipmentCategory.Melee, 0f),
            (EquipmentCategory.Gun, 15f),
            (EquipmentCategory.Bomb, 85f));
        var assassin = CreateAssassin("Assassin_WeightedContainer", profile, pickupBehavior);

        var meleeOnlyBox = CreateSearchable("Box_MeleeOnly", CreateWeaponItem("Knife", EquipmentCategory.Melee));
        var gunBox = CreateSearchable("Box_Gun", CreateWeaponItem("Pistol", EquipmentCategory.Gun));
        var bombBox = CreateSearchable("Box_Bomb", CreateWeaponItem("Bomb", EquipmentCategory.Bomb));

        manager.RegisterSearchableObject(meleeOnlyBox);
        manager.RegisterSearchableObject(gunBox);
        manager.RegisterSearchableObject(bombBox);

        // roll = 0 must skip meleeOnlyBox (weight 0) and select gunBox (0..15)
        float observedTotal = -1f;
        bool reservedGun = manager.TryReserveWeightedSearchableObjectWithWeapon(
            assassin,
            searchable => pickupBehavior.EvaluateContainerWeight(assassin, searchable),
            out SearchableObject firstReserved,
            rollSelector: total =>
            {
                observedTotal = total;
                return 0f;
            });

        Assert.IsTrue(reservedGun);
        Assert.AreEqual(100f, observedTotal, 0.001f, "Total weight should be 15 (Gun) + 85 (Bomb) = 100, excluding 0-weight Melee container.");
        Assert.AreSame(gunBox, firstReserved);

        manager.ReleaseSearchableReservation(assassin, firstReserved);

        // roll = 20 (> 15) must select bombBox
        bool reservedBomb = manager.TryReserveWeightedSearchableObjectWithWeapon(
            assassin,
            searchable => pickupBehavior.EvaluateContainerWeight(assassin, searchable),
            out SearchableObject secondReserved,
            rollSelector: _ => 20f);

        Assert.IsTrue(reservedBomb);
        Assert.AreSame(bombBox, secondReserved);
        manager.ReleaseSearchableReservation(assassin, secondReserved);

        // When only 0-weight container remains unreserved, must still fall back and reserve it
        var secondAssassin = CreateAssassin("Assassin_2", profile, pickupBehavior);
        var thirdAssassin = CreateAssassin("Assassin_3", profile, pickupBehavior);
        Assert.IsTrue(manager.TryReserveSearchableObject(secondAssassin, gunBox));
        Assert.IsTrue(manager.TryReserveSearchableObject(thirdAssassin, bombBox));

        bool fallbackReserved = manager.TryReserveWeightedSearchableObjectWithWeapon(
            assassin,
            searchable => pickupBehavior.EvaluateContainerWeight(assassin, searchable),
            out SearchableObject fallbackContainer,
            rollSelector: _ => 0f);

        Assert.IsTrue(fallbackReserved, "Must fall back to available 0-weight weapon container when no positive-weight container exists.");
        Assert.AreSame(meleeOnlyBox, fallbackContainer);
    }

    private T CreateSO<T>() where T : ScriptableObject
    {
        T so = ScriptableObject.CreateInstance<T>();
        createdObjects.Add(so);
        return so;
    }

    private AssassinPersonalityProfile CreateProfile(params (EquipmentCategory category, float weight)[] entries)
    {
        var profile = CreateSO<AssassinPersonalityProfile>();
        FieldInfo listField = typeof(AssassinPersonalityProfile).GetField("weaponPreferences", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(listField);

        var prefType = typeof(AssassinPersonalityProfile).GetNestedType("WeaponPreference", BindingFlags.NonPublic);
        Assert.IsNotNull(prefType);

        var list = (System.Collections.IList)System.Activator.CreateInstance(typeof(List<>).MakeGenericType(prefType));
        FieldInfo catField = prefType.GetField("category");
        FieldInfo weightField = prefType.GetField("weight");

        foreach (var (category, weight) in entries)
        {
            object pref = System.Activator.CreateInstance(prefType);
            catField.SetValue(pref, category);
            weightField.SetValue(pref, weight);
            list.Add(pref);
        }

        listField.SetValue(profile, list);
        return profile;
    }

    private AssassinNPC CreateAssassin(string name, AssassinPersonalityProfile profile, ScriptablePickupBehavior pickupBehavior)
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        go.AddComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
        go.AddComponent<UnityEngine.AI.NavMeshObstacle>().enabled = false;
        var assassin = go.AddComponent<AssassinNPC>();

        SetPrivateField(typeof(AssassinNPC), assassin, "personalityProfile", profile);
        SetPrivateField(typeof(AssassinNPC), assassin, "weaponPickupBehavior", pickupBehavior);
        InvokeAwake(assassin);
        return assassin;
    }

    private ItemObject CreateWeaponItem(string name, EquipmentCategory category)
    {
        var asset = CreateSO<StubEquipmentAsset>();
        asset.Category = category;

        var go = new GameObject(name);
        createdObjects.Add(go);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        var item = go.AddComponent<ItemObject>();
        SetPrivateField(typeof(ItemObject), item, "equipmentAsset", asset);
        InvokeAwake(item);
        return item;
    }

    private SearchableObject CreateSearchable(string name, params ItemObject[] items)
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        var searchable = go.AddComponent<SearchableObject>();
        InvokeAwake(searchable);
        foreach (ItemObject item in items)
        {
            searchable.AddItem(item);
        }
        return searchable;
    }

    private static void SetPrivateField(System.Type type, object target, string fieldName, object value)
    {
        FieldInfo field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(field, $"Field '{fieldName}' not found on {type.Name}.");
        field.SetValue(target, value);
    }

    private static void SetStaticProperty(System.Type type, string propertyName, object value)
    {
        PropertyInfo prop = type.GetProperty(propertyName, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.IsNotNull(prop);
        prop.SetValue(null, value);
    }

    private static void InvokeAwake(object component)
    {
        MethodInfo awake = component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        awake?.Invoke(component, null);
    }
}

