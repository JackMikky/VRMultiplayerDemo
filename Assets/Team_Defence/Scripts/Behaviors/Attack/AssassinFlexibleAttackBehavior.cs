using UnityEngine;

[CreateAssetMenu(fileName = "NewAssassinFlexibleAttack", menuName = BehaviorConstants.AttackBehaviorMenuName + "AssassinFlexibleAttack")]
public class AssassinFlexibleAttackBehavior : ScriptableAttackBehavior
{
    [Header("Attack Settings")]
    [SerializeField] private string attackTriggerName = "Attack";

    [Tooltip("Total shots per attack when using a gun")]
    [SerializeField, Min(1)] private int gunShotCount = 3;

    [Tooltip("Seconds between gun shots")]
    [SerializeField, Min(0.05f)] private float gunShotInterval = 0.8f;

    public int GunShotCount => gunShotCount;
    public float GunShotInterval => gunShotInterval;

    public override void Enter(AttackContext context)
    {
        if (context == null || context.NPC == null) return;

        NPCBase npc = context.NPC;
        context.ShotsFired = 0;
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
        if (context?.NPC?.CurrentEquipment != null)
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

        if (npc.Target != null)
        {
            Vector3 lookTarget = new Vector3(npc.Target.position.x, npc.transform.position.y, npc.Target.position.z);
            npc.transform.LookAt(lookTarget);
        }

        if (npc.Anim != null && !string.IsNullOrEmpty(attackTriggerName))
        {
            npc.Anim.SetTrigger(Animator.StringToHash(attackTriggerName));
        }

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