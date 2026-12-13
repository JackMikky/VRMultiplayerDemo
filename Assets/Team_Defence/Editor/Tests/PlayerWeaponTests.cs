using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TeamDefence.PlayerWeapons;
using UnityEngine;
using UnityEngine.AI;

public class PlayerWeaponTests
{
    private readonly List<Object> createdObjects = new List<Object>();

    private sealed class SpyCustomWeaponSO : PlayerWeaponDataBase
    {
        public int UseCalls { get; private set; }

        protected override PlayerWeaponUseResult PerformUse(PlayerWeaponContext context)
        {
            UseCalls++;
            Vector3 origin = context.FirePoint.position;
            return PlayerWeaponUseResult.Fired(origin, origin + context.FirePoint.forward * MaxRange, false);
        }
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
    public void WeaponCooldownTracker_EnforcesThreeSecondDelay_ReportsProgressAndReadyTransition()
    {
        var tracker = new WeaponCooldownTracker();

        Assert.IsTrue(tracker.IsReady(0f), "Weapon must start ready to fire.");
        Assert.AreEqual(1f, tracker.GetChargeProgress(0f), 0.0001f);
        Assert.IsFalse(tracker.PollBecameReady(0f), "Initial ready state should not trigger recharge notification.");

        // Fire at t = 10.0s with 3.0s cooldown
        Assert.IsTrue(tracker.TryConsume(10f, 3f));
        Assert.IsFalse(tracker.IsReady(10f));
        Assert.AreEqual(0f, tracker.GetChargeProgress(10f), 0.0001f);

        // Blocked while charging
        Assert.IsFalse(tracker.TryConsume(11.5f, 3f), "Must block firing during 3s recharge.");
        Assert.AreEqual(0.5f, tracker.GetChargeProgress(11.5f), 0.0001f);
        Assert.IsFalse(tracker.PollBecameReady(11.5f));

        // Ready again at t = 13.0s
        Assert.IsTrue(tracker.IsReady(13f));
        Assert.AreEqual(1f, tracker.GetChargeProgress(13f), 0.0001f);
        Assert.IsTrue(tracker.PollBecameReady(13f), "Should report became-ready transition once recharge completes.");
        Assert.IsFalse(tracker.PollBecameReady(13.1f), "Ready transition must only fire once per recharge cycle.");

        // Can fire next shot at t = 13.0s
        Assert.IsTrue(tracker.TryConsume(13f, 3f));
    }

    [Test]
    public void SharedWeaponAsset_TwoContextsSharingSameSO_HaveIsolatedCooldownState()
    {
        var sharedTaser = CreateSO<TaserWeaponSO>();
        SetPrivateField(typeof(PlayerWeaponDataBase), sharedTaser, "cooldownSeconds", 3f);

        var firePointA = CreateFirePoint("FirePointA", Vector3.zero, Vector3.forward);
        var firePointB = CreateFirePoint("FirePointB", new Vector3(5f, 0f, 0f), Vector3.forward);

        float timeA = 0f;
        float timeB = 1f;
        var contextA = new PlayerWeaponContext(firePointA, timeProvider: () => timeA);
        var contextB = new PlayerWeaponContext(firePointB, timeProvider: () => timeB);

        Assert.IsTrue(sharedTaser.TryUse(contextA, out PlayerWeaponUseResult resA));
        Assert.IsTrue(resA.DidFire);
        Assert.IsFalse(sharedTaser.CanUse(contextA), "Weapon A should enter cooldown after firing.");
        Assert.IsTrue(sharedTaser.CanUse(contextB), "Weapon B sharing the same SO must remain ready.");

        Assert.IsTrue(sharedTaser.TryUse(contextB, out PlayerWeaponUseResult resB));
        Assert.IsTrue(resB.DidFire);

        timeA = 3f;
        timeB = 3f;
        Assert.IsTrue(sharedTaser.CanUse(contextA), "Weapon A should finish recharging at t=3.0.");
        Assert.IsFalse(sharedTaser.CanUse(contextB), "Weapon B fired at t=1.0 and must stay on cooldown until t=4.0.");
    }

    [Test]
    public void TaserWeaponSO_RaycastIgnoresOwnColliders_AndRoutesHitsThroughNPCJudgmentManager()
    {
        var judgmentGo = new GameObject("NPCJudgmentManager_TaserTest");
        createdObjects.Add(judgmentGo);
        var judgment = judgmentGo.AddComponent<NPCJudgmentManager>();
        InvokeAwake(judgment);

        var npcManagerGo = new GameObject("NPCManager_TaserTest");
        createdObjects.Add(npcManagerGo);
        var npcManager = npcManagerGo.AddComponent<NPCManager>();
        SetStaticProperty(typeof(NPCManager), "Instance", npcManager);

        NPCBase arrestedNpc = null;
        ulong arrestedByClient = ulong.MaxValue;
        NPCBase innocentNpc = null;
        ulong penalizedClient = ulong.MaxValue;

        judgment.SuspectArrested += (npc, clientId) =>
        {
            arrestedNpc = npc;
            arrestedByClient = clientId;
        };
        judgment.InnocentHit += (npc, clientId) =>
        {
            innocentNpc = npc;
            penalizedClient = clientId;
        };

        // Self collider sitting right in front of muzzle (simulating weapon body collider overlap)
        var gunRoot = new GameObject("TaserGun_Root");
        createdObjects.Add(gunRoot);
        gunRoot.transform.position = Vector3.zero;
        var selfCollider = gunRoot.AddComponent<BoxCollider>();
        selfCollider.center = new Vector3(0f, 0f, 0.2f);
        selfCollider.size = new Vector3(0.2f, 0.2f, 0.5f);

        var firePoint = CreateFirePoint("Muzzle", Vector3.zero, Vector3.forward);
        firePoint.SetParent(gunRoot.transform, false);

        // Target 1: Assassin at z = 6m (within 15m default range)
        var assassin = CreateNpcWithCollider<AssassinNPC>("TargetAssassin", new Vector3(0f, 0f, 6f));
        var interactedBehavior = CreateSO<AssassinInteractedBehavior>();
        SetPrivateField(typeof(AssassinNPC), assassin, "interactedBehavior", interactedBehavior);
        InvokeAwake(assassin);
        npcManager.RegisterAssassin(assassin);

        Physics.SyncTransforms();

        var taserSo = CreateSO<TaserWeaponSO>();
        SetPrivateField(typeof(PlayerWeaponDataBase), taserSo, "cooldownSeconds", 3f);
        SetPrivateField(typeof(PlayerWeaponDataBase), taserSo, "maxRange", 15f);
        SetPrivateField(typeof(RaycastPlayerWeaponSO), taserSo, "hitMask", (LayerMask)(~0));

        float now = 0f;
        var ctx = new PlayerWeaponContext(
            firePoint,
            ignoredColliders: new Collider[] { selfCollider },
            timeProvider: () => now)
        {
            OwnerClientId = 7UL
        };

        // Shot 1 hits Assassin behind selfCollider
        bool fired1 = taserSo.TryUse(ctx, out PlayerWeaponUseResult shot1);
        Assert.IsTrue(fired1);
        Assert.IsTrue(shot1.DidHit, "Taser raycast must ignore weapon's own collider and hit the NPC.");
        Assert.AreSame(assassin, arrestedNpc);
        Assert.AreEqual(7UL, arrestedByClient);
        Assert.IsTrue(assassin.IsArrested);

        // Move assassin aside, place Citizen at z = 8m
        assassin.transform.position = new Vector3(20f, 0f, 6f);
        var citizen = CreateNpcWithCollider<CitizenNPC>("TargetCitizen", new Vector3(0f, 0f, 8f));
        InvokeAwake(citizen);
        Physics.SyncTransforms();

        // Shot during cooldown (t = 1.0s) must be blocked and not report innocent hit
        now = 1f;
        Assert.IsFalse(taserSo.TryUse(ctx, out PlayerWeaponUseResult blockedShot));
        Assert.IsFalse(blockedShot.DidFire);
        Assert.IsNull(innocentNpc);

        // Shot 2 after 3s recharge (t = 3.0s) hits Citizen -> InnocentHit
        now = 3f;
        Assert.IsTrue(taserSo.TryUse(ctx, out PlayerWeaponUseResult shot2));
        Assert.IsTrue(shot2.DidHit);
        Assert.AreSame(citizen, innocentNpc);
        Assert.AreEqual(7UL, penalizedClient);

        // Target beyond 15m range (z = 20m) must miss
        citizen.transform.position = new Vector3(0f, 0f, 20f);
        Physics.SyncTransforms();
        now = 6f;
        Assert.IsTrue(taserSo.TryUse(ctx, out PlayerWeaponUseResult outOfRangeShot));
        Assert.IsTrue(outOfRangeShot.DidFire);
        Assert.IsFalse(outOfRangeShot.DidHit, "Targets beyond 15m maxRange must not be hit.");
    }

    [Test]
    public void CustomPlayerWeaponSubclass_ExtendsBasePipelineCleanly()
    {
        var customWeapon = CreateSO<SpyCustomWeaponSO>();
        SetPrivateField(typeof(PlayerWeaponDataBase), customWeapon, "cooldownSeconds", 1.5f);
        SetPrivateField(typeof(PlayerWeaponDataBase), customWeapon, "maxRange", 10f);

        float now = 0f;
        var firePoint = CreateFirePoint("CustomMuzzle", Vector3.zero, Vector3.forward);
        var ctx = new PlayerWeaponContext(firePoint, timeProvider: () => now);

        Assert.IsTrue(customWeapon.TryUse(ctx, out _));
        Assert.AreEqual(1, customWeapon.UseCalls);
        Assert.IsFalse(customWeapon.TryUse(ctx, out _));

        now = 1.5f;
        Assert.IsTrue(customWeapon.TryUse(ctx, out _));
        Assert.AreEqual(2, customWeapon.UseCalls);
    }

    [Test]
    public void AudioPitchRandomizer_RandomizesPitchWithinRange_AcrossWeaponPlayback()
    {
        var audioGo = new GameObject("WeaponAudio_Test");
        createdObjects.Add(audioGo);
        var source = audioGo.AddComponent<AudioSource>();
        var randomizer = audioGo.AddComponent<AudioPitchRandomizer>();
        randomizer.ConfigurePitchRange(0.85f, 1.15f);

        AudioClip dummyClip = AudioClip.Create("DummyShot", 128, 1, 44100, false);
        createdObjects.Add(dummyClip);

        var customWeapon = CreateSO<SpyCustomWeaponSO>();
        SetPrivateField(typeof(PlayerWeaponDataBase), customWeapon, "cooldownSeconds", 0f);
        SetPrivateField(typeof(PlayerWeaponDataBase), customWeapon, "fireClips", new[] { dummyClip });

        var firePoint = CreateFirePoint("PitchMuzzle", Vector3.zero, Vector3.forward);
        var ctx = new PlayerWeaponContext(firePoint, audioSource: source);

        bool sawVariation = false;
        float? firstPitch = null;

        for (int i = 0; i < 16; i++)
        {
            Assert.IsTrue(customWeapon.TryUse(ctx, out _));
            Assert.GreaterOrEqual(source.pitch, 0.85f, "Pitch must not drop below minPitch.");
            Assert.LessOrEqual(source.pitch, 1.15f, "Pitch must not exceed maxPitch.");

            if (!firstPitch.HasValue)
            {
                firstPitch = source.pitch;
            }
            else if (Mathf.Abs(source.pitch - firstPitch.Value) > 0.0001f)
            {
                sawVariation = true;
            }
        }

        Assert.IsTrue(sawVariation, "Repeated clip playback should vary AudioSource.pitch across shots.");
    }

    private T CreateSO<T>() where T : ScriptableObject
    {
        T so = ScriptableObject.CreateInstance<T>();
        createdObjects.Add(so);
        return so;
    }

    private Transform CreateFirePoint(string name, Vector3 position, Vector3 forward)
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(forward);
        return go.transform;
    }

    private T CreateNpcWithCollider<T>(string name, Vector3 position) where T : NPCBase
    {
        var go = new GameObject(name);
        createdObjects.Add(go);
        go.transform.position = position;

        var agent = go.AddComponent<NavMeshAgent>();
        agent.enabled = false;
        var obstacle = go.AddComponent<NavMeshObstacle>();
        obstacle.enabled = false;

        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.center = new Vector3(0f, 1f, 0f);
        capsule.height = 2f;
        capsule.radius = 0.4f;

        return go.AddComponent<T>();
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

    private static void InvokeAwake(object component)
    {
        MethodInfo awake = component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        awake?.Invoke(component, null);
    }
}

