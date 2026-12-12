using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;

public class NpcStateBehaviorTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    private sealed class SpyEquipmentAsset : ScriptableEquipmentBase
    {
        public int UseCount { get; private set; }
        public readonly List<Transform> Users = new List<Transform>();

        public override void UseEquipment(Transform user, Transform target, ItemObject weaponContext)
        {
            UseCount++;
            Users.Add(user);
        }
    }

    private sealed class CustomTestAttackBehavior : ScriptableAttackBehavior
    {
        public int EnterCalls { get; private set; }
        public int TickCalls { get; private set; }
        public int ExitCalls { get; private set; }

        public override void Enter(AttackContext context) => EnterCalls++;
        public override void Tick(AttackContext context) => TickCalls++;
        public override void Exit(AttackContext context) => ExitCalls++;

        public override void Enter(NPCBase npc) { }
        public override void UpdateBehavior(NPCBase npc) { }
        public override void Exit(NPCBase npc) { }
    }

    private sealed class DummyState : IState
    {
        public int EnterCount { get; private set; }
        public int ExitCount { get; private set; }

        public void Enter() => EnterCount++;
        public void Exit() => ExitCount++;
        public void Update() { }
        public void Dispose() { }
    }

    [TearDown]
    public void TearDown()
    {
        SetStaticProperty(typeof(NPCManager), "Instance", null);
        SetStaticProperty(typeof(NPCJudgmentManager), "Instance", null);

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
    public void AssassinAttackState_DelegatesExclusivelyToAbstractBehaviorContract()
    {
        var customAttack = CreateSO<CustomTestAttackBehavior>();
        var assassin = CreateNpc<AssassinNPC>("Assassin_AbstractTest");
        SetPrivateField(typeof(AssassinNPC), assassin, "attackBehavior", customAttack);
        InvokeAwake(assassin);

        var attackState = new AssassinAttackState(assassin);
        attackState.Enter();
        attackState.Update();
        attackState.Update();
        attackState.Exit();

        Assert.AreEqual(1, customAttack.EnterCalls, "AttackState.Enter must invoke ScriptableAttackBehavior.Enter(AttackContext).");
        Assert.AreEqual(2, customAttack.TickCalls, "AttackState.Update must invoke ScriptableAttackBehavior.Tick(AttackContext).");
        Assert.AreEqual(1, customAttack.ExitCalls, "AttackState.Exit must invoke ScriptableAttackBehavior.Exit(AttackContext).");
    }

    [Test]
    public void FlexibleAttackBehavior_TwoAssassinsSharingSameAsset_HaveIsolatedShotTimingAndVisibility()
    {
        var sharedBehavior = CreateSO<AssassinFlexibleAttackBehavior>();
        SetPrivateField(typeof(AssassinFlexibleAttackBehavior), sharedBehavior, "gunShotCount", 3);
        SetPrivateField(typeof(AssassinFlexibleAttackBehavior), sharedBehavior, "gunShotInterval", 1.0f);

        var targetVip = CreateNpc<VipNPC>("TargetVIP");
        InvokeAwake(targetVip);

        var gunAssetA = CreateEquipment(EquipmentCategory.Gun);
        var gunAssetB = CreateEquipment(EquipmentCategory.Gun);

        var assassinA = CreateEquippedAssassin("AssassinA", sharedBehavior, gunAssetA, targetVip.transform, out ItemObject gunItemA, out MeshRenderer rendA);
        var assassinB = CreateEquippedAssassin("AssassinB", sharedBehavior, gunAssetB, targetVip.transform, out ItemObject gunItemB, out MeshRenderer rendB);

        float timeA = 10f;
        float timeB = 10.5f;
        var ctxA = new AttackContext(assassinA, () => timeA);
        var ctxB = new AttackContext(assassinB, () => timeB);

        // A enters at t=10.0 -> fires shot 1
        sharedBehavior.Enter(ctxA);
        Assert.AreEqual(1, ctxA.ShotsFired);
        Assert.AreEqual(1, gunAssetA.UseCount);
        Assert.IsTrue(rendA.enabled, "Assassin A weapon should become visible on Enter.");

        // B enters at t=10.5 -> fires shot 1 independently
        sharedBehavior.Enter(ctxB);
        Assert.AreEqual(1, ctxB.ShotsFired);
        Assert.AreEqual(1, gunAssetB.UseCount);
        Assert.IsTrue(rendB.enabled, "Assassin B weapon should become visible on Enter.");

        // Advance A to 10.9 (not yet 11.0) -> still 1 shot
        timeA = 10.9f;
        sharedBehavior.Tick(ctxA);
        Assert.AreEqual(1, gunAssetA.UseCount);

        // Advance A to 11.0 -> fires shot 2; B at 11.0 (< 11.5) -> still 1 shot
        timeA = 11.0f;
        timeB = 11.0f;
        sharedBehavior.Tick(ctxA);
        sharedBehavior.Tick(ctxB);
        Assert.AreEqual(2, gunAssetA.UseCount, "Assassin A should fire shot 2 at t=11.0.");
        Assert.AreEqual(1, gunAssetB.UseCount, "Assassin B must not fire shot 2 before t=11.5.");

        // Assassin A gets interrupted/exits early -> hides A's gun without affecting B!
        sharedBehavior.Exit(ctxA);
        Assert.IsFalse(rendA.enabled, "Assassin A weapon must hide on Exit.");
        Assert.IsTrue(rendB.enabled, "Assassin B weapon must stay visible while B is still attacking.");

        // Assassin B fires shots 2 and 3 at 11.5 and 12.5, then stops at 3 shots
        timeB = 11.5f;
        sharedBehavior.Tick(ctxB);
        Assert.AreEqual(2, gunAssetB.UseCount);

        timeB = 12.5f;
        sharedBehavior.Tick(ctxB);
        Assert.AreEqual(3, gunAssetB.UseCount);
        Assert.IsTrue(ctxB.IsFinished);

        timeB = 14.0f;
        sharedBehavior.Tick(ctxB);
        Assert.AreEqual(3, gunAssetB.UseCount, "Must not exceed gunShotCount.");
    }

    [Test]
    public void FlexibleAttackBehavior_StopsFiringWhenTargetDies_AndFiresOnlyOnceForMelee()
    {
        var sharedBehavior = CreateSO<AssassinFlexibleAttackBehavior>();
        SetPrivateField(typeof(AssassinFlexibleAttackBehavior), sharedBehavior, "gunShotCount", 3);
        SetPrivateField(typeof(AssassinFlexibleAttackBehavior), sharedBehavior, "gunShotInterval", 0.5f);

        var targetCitizen = CreateNpc<CitizenNPC>("TargetCitizen");
        InvokeAwake(targetCitizen);

        // 1. Gun stops firing once target is dead
        var gunAsset = CreateEquipment(EquipmentCategory.Gun);
        var gunAssassin = CreateEquippedAssassin("GunAssassin", sharedBehavior, gunAsset, targetCitizen.transform, out _, out _);

        float now = 0f;
        var gunCtx = new AttackContext(gunAssassin, () => now);
        sharedBehavior.Enter(gunCtx);
        Assert.AreEqual(1, gunAsset.UseCount);

        // Kill target before shot 2
        targetCitizen.TakeDamage(999f, gunAssassin.gameObject);
        Assert.IsTrue(targetCitizen.IsDead);

        now = 1.0f;
        sharedBehavior.Tick(gunCtx);
        Assert.AreEqual(1, gunAsset.UseCount, "Must not fire subsequent shots at a dead target.");
        Assert.IsTrue(gunCtx.IsFinished);

        // 2. Melee weapon delays hit until meleeHitDelay (~frame 28), hits once, and cancels on Exit/death
        var liveTarget = CreateNpc<CitizenNPC>("LiveTarget");
        InvokeAwake(liveTarget);
        var meleeAsset = CreateEquipment(EquipmentCategory.Melee);
        var meleeAssassin = CreateEquippedAssassin("MeleeAssassin", sharedBehavior, meleeAsset, liveTarget.transform, out _, out _);

        float meleeTime = 0f;
        var meleeCtx = new AttackContext(meleeAssassin, () => meleeTime);
        sharedBehavior.Enter(meleeCtx);
        Assert.AreEqual(0, meleeAsset.UseCount, "Melee hit must wait until meleeHitDelay.");
        Assert.IsTrue(meleeCtx.MeleeStrikePending);
        Assert.IsFalse(meleeCtx.IsFinished);

        meleeTime = sharedBehavior.MeleeHitDelay * 0.5f;
        sharedBehavior.Tick(meleeCtx);
        Assert.AreEqual(0, meleeAsset.UseCount, "Melee hit must not trigger before meleeHitDelay.");

        meleeTime = sharedBehavior.MeleeHitDelay;
        sharedBehavior.Tick(meleeCtx);
        Assert.AreEqual(1, meleeAsset.UseCount, "Melee hit must trigger once meleeHitDelay elapses.");
        Assert.IsFalse(meleeCtx.MeleeStrikePending);
        Assert.IsTrue(meleeCtx.IsFinished);

        meleeTime = 2.0f;
        sharedBehavior.Tick(meleeCtx);
        Assert.AreEqual(1, meleeAsset.UseCount, "Melee equipment must not repeat attacks.");

        // Interrupting before meleeHitDelay must cancel pending strike
        var cancelledMeleeAsset = CreateEquipment(EquipmentCategory.Melee);
        var cancelledAssassin = CreateEquippedAssassin("CancelledMeleeAssassin", sharedBehavior, cancelledMeleeAsset, liveTarget.transform, out _, out _);
        float cancelTime = 0f;
        var cancelCtx = new AttackContext(cancelledAssassin, () => cancelTime);
        sharedBehavior.Enter(cancelCtx);
        sharedBehavior.Exit(cancelCtx);
        cancelTime = 2.0f;
        sharedBehavior.Tick(cancelCtx);
        Assert.AreEqual(0, cancelledMeleeAsset.UseCount, "Exiting before meleeHitDelay must cancel the pending strike.");
    }

    [Test]
    public void JumpNavLinkBehavior_HasNoMutableInstanceFieldsOnScriptableObject()
    {
        FieldInfo[] fields = typeof(AssassinJumpNavLinkBehavior).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        foreach (FieldInfo field in fields)
        {
            Assert.AreNotEqual(
                typeof(Coroutine),
                field.FieldType,
                $"Shared ScriptableObject AssassinJumpNavLinkBehavior must not store runtime Coroutine field '{field.Name}'.");
        }
    }

    [Test]
    public void StateMachine_NullTransitionIgnored_AndPoliceInteractedRecordsPreviousStateAndEndTime()
    {
        var sm = new StateMachine();
        var initial = new DummyState();
        sm.ChangeState(initial);
        Assert.AreEqual(1, initial.EnterCount);

        Assert.DoesNotThrow(() => sm.ChangeState(null), "StateMachine.ChangeState(null) must not throw.");
        Assert.AreSame(initial, sm.CurrentState);
        Assert.AreEqual(0, initial.ExitCount, "Null state transition must not exit active state.");

        // Police interaction state recording & end time assignment without Camera.main crash
        var interactedBehavior = CreateSO<FlexibleInteractedBehavior>();
        SetPrivateField(typeof(FlexibleInteractedBehavior), interactedBehavior, "interactionDuration", 2.5f);

        var police = CreateNpc<PoliceNPC>("OfficerTest");
        SetPrivateField(typeof(PoliceNPC), police, "interactedBehavior", interactedBehavior);
        InvokeAwake(police);

        police.ChangeToState(police.PatrolingState, PoliceState.Patrolling);
        float beforeTime = Time.time;
        police.OnInteracted();

        Assert.AreSame(police.PatrolingState, police.previousState, "PoliceNPC.OnInteracted must record previousState.");
        Assert.AreEqual(PoliceState.Patrolling, police.previousEnumState, "PoliceNPC.OnInteracted must record previousEnumState.");
        Assert.GreaterOrEqual(police.interactionEndTime, beforeTime + 2.4f, "FlexibleInteractedBehavior must assign interactionEndTime on PoliceNPC.");
    }

    [Test]
    public void CatchSuspectInEditor_ArrestsThroughJudgmentManagerAndFallsBackAcrossSuspectList()
    {
        var npcManagerGo = new GameObject("NPCManager_Test");
        createdObjects.Add(npcManagerGo);
        var npcManager = npcManagerGo.AddComponent<NPCManager>();
        SetStaticProperty(typeof(NPCManager), "Instance", npcManager);

        var judgmentGo = new GameObject("NPCJudgmentManager_Test");
        createdObjects.Add(judgmentGo);
        var judgmentManager = judgmentGo.AddComponent<NPCJudgmentManager>();
        InvokeAwake(judgmentManager);

        int arrestedEvents = 0;
        judgmentManager.SuspectArrested += (_, _) => arrestedEvents++;

        var attackBehavior = CreateSO<AssassinFlexibleAttackBehavior>();
        var interactedBehavior = CreateSO<AssassinInteractedBehavior>();
        var targetVip = CreateNpc<VipNPC>("VIP_Test");
        InvokeAwake(targetVip);

        var gunAssetA = CreateEquipment(EquipmentCategory.Gun);
        var assassinA = CreateEquippedAssassin("AssassinA_Arrest", attackBehavior, gunAssetA, targetVip.transform, out _, out MeshRenderer rendA);
        SetPrivateField(typeof(AssassinNPC), assassinA, "interactedBehavior", interactedBehavior);

        var gunAssetB = CreateEquipment(EquipmentCategory.Gun);
        var assassinB = CreateEquippedAssassin("AssassinB_Arrest", attackBehavior, gunAssetB, targetVip.transform, out _, out _);
        SetPrivateField(typeof(AssassinNPC), assassinB, "interactedBehavior", interactedBehavior);

        // Register A then B (cachedSuspect becomes B), put A into AttackState
        npcManager.RegisterAssassin(assassinA);
        npcManager.RegisterAssassin(assassinB);
        assassinB.ChangeToState(assassinB.AttackState, AssassinState.Attacking);

        // 1. Arrests cachedSuspect (B) via NPCJudgmentManager
        npcManager.CatchSuspectInEditor();
        Assert.IsTrue(assassinB.IsArrested, "Cached suspect B should be arrested via judgment pipeline.");
        Assert.AreEqual(1, arrestedEvents, "SuspectArrested event should fire when NPCJudgmentManager is present.");
        Assert.IsFalse(assassinA.IsArrested, "Assassin A should remain active until next CatchSuspectInEditor call.");

        // 2. Put A in AttackState then remove judgment manager to test direct fallback & list fallback
        assassinA.ChangeToState(assassinA.AttackState, AssassinState.Attacking);
        Assert.IsTrue(rendA.enabled);
        SetStaticProperty(typeof(NPCJudgmentManager), "Instance", null);

        npcManager.CatchSuspectInEditor();
        Assert.IsTrue(assassinA.IsArrested, "Fallback must resolve unarrested Assassin A from assassinNPCs and arrest directly.");
        Assert.AreSame(assassinA.InteractedState, GetCurrentState(assassinA), "Arrested assassin must transition to InteractedState.");
        Assert.IsFalse(rendA.enabled, "Transitioning out of AttackState on arrest must hide weapon.");

        // 3. Calling again when no active suspects remain logs warning cleanly
        LogAssert.Expect(LogType.Warning, "No active, unarrested Assassin suspect is available in the scene!");
        Assert.DoesNotThrow(() => npcManager.CatchSuspectInEditor());
    }

    private T CreateSO<T>() where T : ScriptableObject
    {
        T so = ScriptableObject.CreateInstance<T>();
        createdObjects.Add(so);
        return so;
    }

    private T CreateNpc<T>(string name) where T : NPCBase
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        var agent = go.AddComponent<NavMeshAgent>();
        agent.enabled = false;
        var obstacle = go.AddComponent<NavMeshObstacle>();
        obstacle.enabled = false;
        return go.AddComponent<T>();
    }

    private SpyEquipmentAsset CreateEquipment(EquipmentCategory category)
    {
        var asset = CreateSO<SpyEquipmentAsset>();
        asset.Category = category;
        asset.attackDistance = 2.0f;
        return asset;
    }

    private AssassinNPC CreateEquippedAssassin(
        string name,
        ScriptableAttackBehavior attackBehavior,
        SpyEquipmentAsset equipmentAsset,
        Transform target,
        out ItemObject itemObject,
        out MeshRenderer itemRenderer)
    {
        var assassin = CreateNpc<AssassinNPC>(name);
        var holdPointGo = new GameObject("weaponHoldPoint");
        holdPointGo.transform.SetParent(assassin.transform, false);

        SetPrivateField(typeof(AssassinNPC), assassin, "weaponHoldPoint", holdPointGo.transform);
        SetPrivateField(typeof(AssassinNPC), assassin, "attackBehavior", attackBehavior);
        InvokeAwake(assassin);
        assassin.SetNavMeshTarget(target);

        var itemGo = new GameObject($"{name}_Weapon");
        createdObjects.Add(itemGo);
        itemGo.AddComponent<MeshFilter>();
        itemRenderer = itemGo.AddComponent<MeshRenderer>();
        itemRenderer.enabled = true;
        var rb = itemGo.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
        itemObject = itemGo.AddComponent<ItemObject>();
        SetPrivateField(typeof(ItemObject), itemObject, "equipmentAsset", equipmentAsset);
        InvokeAwake(itemObject);

        bool equipped = assassin.TryEquipWeapon(itemObject);
        Assert.IsTrue(equipped, "Failed to equip test weapon onto assassin.");
        return assassin;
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
        Assert.IsNotNull(prop, $"Static property '{propertyName}' not found on {type.Name}.");
        prop.SetValue(null, value);
    }

    private static IState GetCurrentState(NPCBase npc)
    {
        PropertyInfo prop = typeof(NPCBase).GetProperty("StateMachine", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.IsNotNull(prop);
        var sm = (StateMachine)prop.GetValue(npc);
        return sm?.CurrentState;
    }

    private static void InvokeAwake(object component)
    {
        MethodInfo awake = component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        awake?.Invoke(component, null);
    }
}
