using UnityEngine;

public class AssassinRushingState : IState
{
    private readonly AssassinNPC npc;
    private ScriptableMoveBehavior activeBehavior;
    private MoveContext context;

    public AssassinRushingState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        activeBehavior = npc.RushingBehavior;
        if (activeBehavior == null) return;

        context = activeBehavior.CreateContext(npc);
        activeBehavior.Enter(context);
    }

    public void Update()
    {
        if (npc.Target == null) return;

        Vector3 targetOffset = npc.Target.position - npc.transform.position;
        targetOffset.y = 0f;
        float horizontalDistance = targetOffset.magnitude;

        if (HasReachedAttackRange(horizontalDistance))
        {
            npc.ChangeToState(npc.AttackState, AssassinState.Attacking);
            return;
        }

        if (horizontalDistance > npc.startRunningDistance)
        {
            npc.ChangeToState(npc.ApproachingState, AssassinState.Approaching);
            return;
        }

        if (context != null)
        {
            activeBehavior?.Tick(context);
        }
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

    private bool HasReachedAttackRange(float horizontalDistance)
    {
        if (npc.Agent == null || !npc.Agent.enabled || !npc.Agent.isOnNavMesh)
        {
            return false;
        }

        ScriptableEquipmentBase equipment = npc.CurrentEquipment != null
            ? npc.CurrentEquipment.Equipment
            : null;

        return equipment != null
            ? horizontalDistance <= Mathf.Max(0f, equipment.attackDistance)
            : !npc.Agent.pathPending
                && npc.Agent.hasPath
                && npc.Agent.remainingDistance <= npc.Agent.stoppingDistance;
    }
}