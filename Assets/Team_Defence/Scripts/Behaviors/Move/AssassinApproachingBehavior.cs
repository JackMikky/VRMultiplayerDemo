using UnityEngine;

[CreateAssetMenu(fileName = "NewAssassinApproaching", menuName = BehaviorConstants.MoveBehaviorMenuName + "AssassinApproaching")]
public class AssassinApproachingBehavior : ScriptableMoveBehavior
{
    [Header("Pursuit Settings")]
    [Tooltip("Pathfinding path refresh interval (seconds)")]
    [SerializeField] private float pathUpdateInterval = 0.25f;

    public override void Enter(MoveContext context)
    {
        if (context?.NPC is not AssassinNPC assassin) return;

        assassin.SetAgentVelocity(assassin.walkSpeed, isStopped: false);
        assassin.ResetMovementAnimationFlags();
        if (assassin.Anim != null)
        {
            assassin.Anim.SetBool(AnimationConstants.IsWalking, true);
        }

        assassin.SetDestinationToTarget();
        context.NextPathUpdateTime = Time.time + pathUpdateInterval;
    }

    public override void Tick(MoveContext context)
    {
        if (context?.NPC is not AssassinNPC assassin) return;
        if (assassin.Target == null) return;

        if (Time.time >= context.NextPathUpdateTime)
        {
            context.NextPathUpdateTime = Time.time + pathUpdateInterval;
            assassin.SetDestinationToTarget();
        }

        assassin.SyncMovementAnimation();
    }

    public override void Exit(MoveContext context)
    {
    }

    public override void Enter(NPCBase npc)
    {
        if (npc != null) Enter(CreateContext(npc));
    }

    public override void UpdateBehavior(NPCBase npc)
    {
    }

    public override void Exit(NPCBase npc)
    {
    }
}