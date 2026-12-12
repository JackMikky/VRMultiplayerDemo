using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;

public class BombHandlingTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    private sealed class StubGunAsset : ScriptableEquipmentBase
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
    public void ResumeAfterWeaponPickup_TransitionsToBombPlantStateForTimedBomb_AndWanderingForGun()
    {
        var bombAssassin = CreateAssassin("Assassin_TimedBomb", out Transform holdA);
        var bombItem = CreateTimedBombItem("TimedBombItem");
        Assert.IsTrue(bombAssassin.TryEquipWeapon(bombItem));

        bombAssassin.ResumeAfterWeaponPickup();
        Assert.AreSame(
            bombAssassin.BombPlantState,
            GetCurrentState(bombAssassin),
            "Picking up a TimedBomb must transition to BombPlantState instead of WanderingState.");

        var gunAssassin = CreateAssassin("Assassin_Gun", out _);
        var gunItem = CreateGunItem("PistolItem");
        Assert.IsTrue(gunAssassin.TryEquipWeapon(gunItem));

        gunAssassin.ResumeAfterWeaponPickup();
        Assert.AreSame(
            gunAssassin.WanderingState,
            GetCurrentState(gunAssassin),
            "Picking up a Gun must still transition to WanderingState.");
    }

    [Test]
    public void ShouldPlantBombInSourceContainer_RespectsConfiguredProbability()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        SetPrivateField(typeof(AssassinWeaponPickupBehavior), pickupBehavior, "directPlantInSourceContainerChance", 0.5f);

        Assert.IsTrue(pickupBehavior.ShouldPlantBombInSourceContainer(0.1f), "Roll below chance must choose Branch B (source plant).");
        Assert.IsFalse(pickupBehavior.ShouldPlantBombInSourceContainer(0.5f), "Roll at/above chance must choose Branch A (relocate plant).");
        Assert.IsFalse(pickupBehavior.ShouldPlantBombInSourceContainer(0.9f));

        SetPrivateField(typeof(AssassinWeaponPickupBehavior), pickupBehavior, "directPlantInSourceContainerChance", 0f);
        Assert.IsFalse(pickupBehavior.ShouldPlantBombInSourceContainer(0f), "Chance 0 must never choose Branch B.");

        SetPrivateField(typeof(AssassinWeaponPickupBehavior), pickupBehavior, "directPlantInSourceContainerChance", 1f);
        Assert.IsTrue(pickupBehavior.ShouldPlantBombInSourceContainer(0.99f), "Chance 1 must always choose Branch B.");
    }

    [Test]
    public void SearchableObject_ExcludesAlreadyPlantedBombFromAvailableWeapons()
    {
        var container = CreateSearchable("Container_Planted");
        var plantedBomb = CreateTimedBombItem("PlantedTimedBomb");
        container.AddItem(plantedBomb);

        Assert.IsTrue(container.HasWeaponItems(), "Unplanted bomb in container must count as an available weapon.");
        Assert.AreEqual(1, container.GetAvailableWeapons().Count);

        bool planted = plantedBomb.Plant(container.transform, null);
        Assert.IsTrue(planted);
        Assert.IsTrue(plantedBomb.IsPlanted);

        Assert.IsFalse(container.HasWeaponItems(), "Already-planted bomb must not count as an available weapon for other NPCs.");
        Assert.AreEqual(0, container.GetAvailableWeapons().Count);

        plantedBomb.CancelFuse();
    }

    [Test]
    public void TryReserveRandomSearchableObjectForPlacement_PrefersNonExcludedEmptyContainer_AndFallsBackWhenAlone()
    {
        var managerGo = new GameObject("SceneItemManager_PlacementTest");
        createdObjects.Add(managerGo);
        var manager = managerGo.AddComponent<SceneItemManager>();
        SetStaticProperty(typeof(SceneItemManager), "Instance", manager);

        var assassin = CreateAssassin("Assassin_Placement", out _);
        var sourceBox = CreateSearchable("SourceBox");
        var emptyNewBox = CreateSearchable("EmptyNewBox");

        manager.RegisterSearchableObject(sourceBox);
        manager.RegisterSearchableObject(emptyNewBox);

        // Even though emptyNewBox has 0 weapons, placement reservation must pick it over excluded sourceBox.
        for (int i = 0; i < 10; i++)
        {
            bool reserved = manager.TryReserveRandomSearchableObjectForPlacement(
                assassin,
                out SearchableObject chosen,
                excludedSearchable: sourceBox);

            Assert.IsTrue(reserved);
            Assert.AreSame(emptyNewBox, chosen, "Placement must prefer another available container over the source container.");
            manager.ReleaseSearchableReservation(assassin, chosen);
        }

        // If only sourceBox exists (or others unavailable), fall back to sourceBox instead of deadlocking.
        manager.UnregisterSearchableObject(emptyNewBox);
        bool fallbackReserved = manager.TryReserveRandomSearchableObjectForPlacement(
            assassin,
            out SearchableObject fallbackChosen,
            excludedSearchable: sourceBox);

        Assert.IsTrue(fallbackReserved, "Must fall back to source container if no alternative container exists.");
        Assert.AreSame(sourceBox, fallbackChosen);
    }

    [Test]
    public void WeaponPickupState_UsesPlantingAnimationForDirectBomb_AndPickingAnimationOtherwise()
    {
        var pickupBehavior = CreateSO<AssassinWeaponPickupBehavior>();
        var assassin = CreateAssassin("Assassin_AnimChoice", out _);
        SetPrivateField(typeof(AssassinNPC), assassin, "weaponPickupBehavior", pickupBehavior);

        var timedBomb = CreateTimedBombItem("TimedBomb_Anim");
        var containerWithBomb = CreateSearchable("Container_BombAnim");
        containerWithBomb.AddItem(timedBomb);

        // Branch B (chance = 1): must choose IsPlanting animation and keep bomb in container until finish
        SetPrivateField(typeof(AssassinWeaponPickupBehavior), pickupBehavior, "directPlantInSourceContainerChance", 1f);
        var pickupState = assassin.WeaponPickupState;
        bool preparedDirect = pickupState.PrepareReachedContainerAction(containerWithBomb);

        Assert.IsTrue(preparedDirect);
        Assert.IsTrue(pickupState.IsDirectBombPlanting, "Direct bomb arming must set IsDirectBombPlanting.");
        Assert.AreEqual(AnimationConstants.IsPlanting, pickupState.ActiveInteractionAnimationHash, "Direct bomb arming must play IsPlanting animation, not IsPicking.");
        Assert.IsTrue(containerWithBomb.HasWeaponItems(), "Bomb must stay in container while planting animation is playing.");

        // Branch A (chance = 0): must choose IsPicking animation to grab bomb for relocation
        SetPrivateField(typeof(AssassinWeaponPickupBehavior), pickupBehavior, "directPlantInSourceContainerChance", 0f);
        bool preparedRelocate = pickupState.PrepareReachedContainerAction(containerWithBomb);

        Assert.IsTrue(preparedRelocate);
        Assert.IsFalse(pickupState.IsDirectBombPlanting, "Relocating bomb must use pickup animation first.");
        Assert.AreEqual(AnimationConstants.IsPicking, pickupState.ActiveInteractionAnimationHash, "Relocating bomb must play IsPicking animation.");
    }

    private T CreateSO<T>() where T : ScriptableObject
    {
        T so = ScriptableObject.CreateInstance<T>();
        createdObjects.Add(so);
        return so;
    }

    private AssassinNPC CreateAssassin(string name, out Transform holdPoint)
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        go.AddComponent<NavMeshAgent>().enabled = false;
        go.AddComponent<NavMeshObstacle>().enabled = false;
        var assassin = go.AddComponent<AssassinNPC>();

        var holdGo = new GameObject("WeaponHoldPoint");
        holdGo.transform.SetParent(go.transform, false);
        holdPoint = holdGo.transform;
        SetPrivateField(typeof(AssassinNPC), assassin, "weaponHoldPoint", holdPoint);

        InvokeAwake(assassin);
        return assassin;
    }

    private BombItemObject CreateTimedBombItem(string name)
    {
        var timedBombAsset = CreateSO<TimedBomb>();
        timedBombAsset.Category = EquipmentCategory.Bomb;

        var go = new GameObject(name);
        createdObjects.Add(go);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        var bombItem = go.AddComponent<BombItemObject>();
        SetPrivateField(typeof(ItemObject), bombItem, "equipmentAsset", timedBombAsset);
        InvokeAwake(bombItem);
        return bombItem;
    }

    private ItemObject CreateGunItem(string name)
    {
        var gunAsset = CreateSO<StubGunAsset>();
        gunAsset.Category = EquipmentCategory.Gun;

        var go = new GameObject(name);
        createdObjects.Add(go);
        go.AddComponent<MeshFilter>();
        go.AddComponent<MeshRenderer>();
        var rb = go.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        var item = go.AddComponent<ItemObject>();
        SetPrivateField(typeof(ItemObject), item, "equipmentAsset", gunAsset);
        InvokeAwake(item);
        return item;
    }

    private SearchableObject CreateSearchable(string name)
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        var searchable = go.AddComponent<SearchableObject>();
        InvokeAwake(searchable);
        return searchable;
    }

    private static IState GetCurrentState(NPCBase npc)
    {
        PropertyInfo prop = typeof(NPCBase).GetProperty("StateMachine", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(prop);
        return ((StateMachine)prop.GetValue(npc))?.CurrentState;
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

