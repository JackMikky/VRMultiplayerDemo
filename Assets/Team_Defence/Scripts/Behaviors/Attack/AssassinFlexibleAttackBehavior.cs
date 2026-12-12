using UnityEngine;

[CreateAssetMenu(fileName = "NewAssassinFlexibleAttack", menuName = BehaviorConstants.AttackBehaviorMenuName + "AssassinFlexibleAttack")]
public class AssassinFlexibleAttackBehavior : ScriptableAttackBehavior
{
    [Header("Attack Settings")]
    [Tooltip("Animator trigger used for ranged/default attacks (e.g. Gun).")]
    [SerializeField] private string attackTriggerName = "Attack";

    [Tooltip("Animator trigger used for melee attacks (Standing Torch Melee Attack).")]
    [SerializeField] private string meleeAttackTriggerName = "MeleeAttack";

    [Tooltip("Delay in seconds before applying melee damage (aligned to ~frame 28 at 30 fps = 0.933s).")]
    [SerializeField, Min(0f)] private float meleeHitDelay = 0.933f;

    [Tooltip("Total shots per attack when using a gun")]
    [SerializeField, Min(1)] private int gunShotCount = 3;

    [Tooltip("Seconds between gun shots")]
    [SerializeField, Min(0.05f)] private float gunShotInterval = 0.8f;

    public int GunShotCount => gunShotCount;
    public float GunShotInterval => gunShotInterval;
    public float MeleeHitDelay => meleeHitDelay;

    public override void Enter(AttackContext context)
    {
        if (context == null || context.NPC == null) return;

        NPCBase npc = context.NPC;
        context.ShotsFired = 0;
        context.MeleeStrikePending = false;
        context.MeleeHitTime = 0f;
        context.IsFinished = false;

        npc.SetAgentVelocity(0f, isStopped: true);
        npc.ResetMovementAnimationFlags();

        ItemObject equipment = npc.CurrentEquipment;
        if (equipment != null)
        {
            equipment.SetVisible(true);
        }

        if (equipment == null || !IsValidLiveTarget(npc.Target))
        {
            context.IsFinished = true;
            return;
        }

        if (equipment.ItemCategory == EquipmentCategory.Melee)
        {
            FaceTarget(npc);
            TriggerAnimation(npc, meleeAttackTriggerName);

            if (meleeHitDelay > 0f)
            {
                // Defer melee hit to match the swing impact frame (~frame 28 / 30 fps).
                context.MeleeStrikePending = true;
                context.MeleeHitTime = context.CurrentTime + meleeHitDelay;
            }
            else
            {
                ApplyEquipmentUse(npc);
                context.ShotsFired = 1;
                context.IsFinished = true;
            }
            return;
        }

        Fire(npc);
        context.ShotsFired = 1;

        if (equipment.ItemCategory == EquipmentCategory.Gun && context.ShotsFired < gunShotCount)
        {
            context.NextShotTime = context.CurrentTime + gunShotInterval;
        }
        else
        {
            context.IsFinished = true;
        }
    }

    public override void Tick(AttackContext context)
    {
        if (context == null || context.IsFinished || context.NPC == null) return;

        NPCBase npc = context.NPC;
        ItemObject equipment = npc.CurrentEquipment;

        if (context.MeleeStrikePending)
        {
            if (equipment == null || !IsValidLiveTarget(npc.Target))
            {
                context.MeleeStrikePending = false;
                context.IsFinished = true;
                return;
            }

            if (context.CurrentTime >= context.MeleeHitTime)
            {
                FaceTarget(npc);
                ApplyEquipmentUse(npc);
                context.ShotsFired = 1;
                context.MeleeStrikePending = false;
                context.IsFinished = true;
            }
            return;
        }

        if (equipment == null
            || equipment.ItemCategory != EquipmentCategory.Gun
            || !IsValidLiveTarget(npc.Target)
            || context.ShotsFired >= gunShotCount)
        {
            context.IsFinished = true;
            return;
        }

        float now = context.CurrentTime;
        if (now >= context.NextShotTime)
        {
            context.ShotsFired++;
            context.NextShotTime = now + gunShotInterval;
            Fire(npc);

            if (context.ShotsFired >= gunShotCount)
            {
                context.IsFinished = true;
            }
        }
    }

    public override void Exit(AttackContext context)
    {
        if (context == null) return;

        context.MeleeStrikePending = false;
        if (context.NPC?.CurrentEquipment != null)
        {
            context.NPC.CurrentEquipment.SetVisible(false);
        }
    }

    public override void Enter(NPCBase npc)
    {
        Enter(CreateContext(npc));
    }

    public void Fire(NPCBase npc)
    {
        if (npc == null) return;

        FaceTarget(npc);

        string trigger = npc.CurrentEquipment != null && npc.CurrentEquipment.ItemCategory == EquipmentCategory.Melee
            ? meleeAttackTriggerName
            : attackTriggerName;
        TriggerAnimation(npc, trigger);

        ApplyEquipmentUse(npc);
    }

    private static void FaceTarget(NPCBase npc)
    {
        if (npc.Target == null) return;

        Vector3 lookTarget = new Vector3(npc.Target.position.x, npc.transform.position.y, npc.Target.position.z);
        npc.transform.LookAt(lookTarget);
    }

    private static void TriggerAnimation(NPCBase npc, string triggerName)
    {
        if (npc.Anim != null && !string.IsNullOrEmpty(triggerName))
        {
            npc.Anim.SetTrigger(Animator.StringToHash(triggerName));
        }
    }

    private static void ApplyEquipmentUse(NPCBase npc)
    {
        if (npc.CurrentEquipment != null)
        {
            npc.CurrentEquipment.UsItem(npc.transform, npc.Target);
        }

        Debug.Log("[Behavior] The assassin successfully launches an attack!");
    }

    public override void UpdateBehavior(NPCBase npc)
    { }

    public override void Exit(NPCBase npc)
    {
        if (npc?.CurrentEquipment != null)
        {
            npc.CurrentEquipment.SetVisible(false);
        }
    }

    private static bool IsValidLiveTarget(Transform target)
    {
        return target != null && !(target.TryGetComponent(out NPCBase targetNpc) && targetNpc.IsDead);
    }
}