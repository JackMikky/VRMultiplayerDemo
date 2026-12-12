using UnityEngine;

public class AssassinApproachingState : IState
{
    private const float FallbackPathUpdateInterval = 0.25f;

    private readonly AssassinNPC npc;
    private ScriptableMoveBehavior activeBehavior;
    private MoveContext context;
    private float fallbackNextPathUpdateTime;

    public AssassinApproachingState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        activeBehavior = npc.ApproachingBehavior;
        if (activeBehavior != null)
        {
            context = activeBehavior.CreateContext(npc);
            activeBehavior.Enter(context);
            return;
        }

        npc.SetAgentVelocity(npc.walkSpeed, isStopped: false);
        npc.ResetMovementAnimationFlags();
        if (npc.Anim != null) npc.Anim.SetBool(AnimationConstants.IsWalking, true);
        npc.SetDestinationToTarget();
        fallbackNextPathUpdateTime = Time.time + FallbackPathUpdateInterval;
    }

    public void Update()
    {
        if (npc.Target == null) return;

        float distance = Vector3.Distance(npc.transform.position, npc.Target.position);
        if (distance <= npc.startRunningDistance)
        {
            npc.ChangeToState(npc.RushingState, AssassinState.Rushing);
            return;
        }

        if (activeBehavior != null && context != null)
        {
            activeBehavior.Tick(context);
            return;
        }

        if (Time.time >= fallbackNextPathUpdateTime)
        {
            fallbackNextPathUpdateTime = Time.time + FallbackPathUpdateInterval;
            npc.SetDestinationToTarget();
        }
        npc.SyncMovementAnimation();
    }

    public void Exit()
    {
        if (context != null)
        {
            activeBehavior?.Exit(context);
        }
        activeBehavior = null;
        context = null;
    }

    public void Dispose()
    {
    }
}