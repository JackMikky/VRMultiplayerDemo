using UnityEngine;

[CreateAssetMenu(fileName = "NewPatrolPingPong", menuName = BehaviorConstants.MoveBehaviorMenuName + "PatrolPingPong")]
public class PatrolPingPongBehavior : ScriptableMoveBehavior
{
    [SerializeField] private float patrolSpeed = 2.5f;
    [SerializeField] private float stoppingDistance = 1.2f;

    public override void Enter(MoveContext context)
    {
        if (context == null) return;
        context.ReachedWaypoint = false;
        Enter(context.NPC);
    }

    public override void Tick(MoveContext context)
    {
        if (context == null) return;
        context.ReachedWaypoint = AdvanceWaypointIfArrived(context.NPC);
    }

    public override void Enter(NPCBase npc)
    {
        if (npc is not PoliceNPC police) return;

        if (police.patrolWaypoints == null || police.patrolWaypoints.Length == 0)
        {
            Debug.LogWarning($"[PatrolPingPong] {police.name} No patrol waypoints configured.");
            return;
        }

        int actualIndex = GetPingPongIndex(police.currentWaypointIndex, police.patrolWaypoints.Length);
        Transform currentTarget = police.patrolWaypoints[actualIndex];

        police.SetNavMeshTarget(currentTarget);
        police.SetNavigationMode(true);
        police.SetAgentVelocity(patrolSpeed, isStopped: false);
        police.Agent.stoppingDistance = stoppingDistance;

        if (police.Agent.enabled && police.Agent.isOnNavMesh)
        {
            police.Agent.SetDestination(currentTarget.position);
        }

        if (police.Anim != null)
        {
            police.Anim.SetBool(AnimationConstants.IsWalking, true);
            police.Anim.SetBool(AnimationConstants.IsIdling, false);
        }
    }

    public override void UpdateBehavior(NPCBase npc)
    {
        AdvanceWaypointIfArrived(npc);
    }

    public override void Exit(NPCBase npc)
    {
        if (npc.Agent != null && npc.Agent.enabled && npc.Agent.isOnNavMesh)
        {
            npc.Agent.ResetPath();
        }
    }

    private bool AdvanceWaypointIfArrived(NPCBase npc)
    {
        if (npc is not PoliceNPC police) return false;
        if (police.Agent == null || police.Target == null || !police.Agent.enabled || !police.Agent.isOnNavMesh)
            return false;

        police.Agent.SetDestination(police.Target.position);

        if (police.Agent.pathPending || !police.Agent.hasPath || police.Agent.remainingDistance > police.Agent.stoppingDistance)
            return false;

        int length = police.patrolWaypoints.Length;
        int actualIndex = GetPingPongIndex(police.currentWaypointIndex, length);
        Transform completedWaypoint = police.patrolWaypoints[actualIndex];

        if (completedWaypoint.TryGetComponent<PatrolWaypoint>(out var waypointData))
        {
            police.currentWaypointStayDuration = waypointData.stayDuration;
        }
        else
        {
            police.currentWaypointStayDuration = Random.Range(police.minStayDuration, police.maxStayDuration);
        }

        int cycleLength = (length * 2) - 2;
        police.currentWaypointIndex = cycleLength > 0
            ? (police.currentWaypointIndex + 1) % cycleLength
            : 0;

        return true;
    }

    private int GetPingPongIndex(int virtualIndex, int waypointCount)
    {
        if (waypointCount <= 1) return 0;

        int cycle = (waypointCount * 2) - 2;
        int absIndex = virtualIndex % cycle;

        return absIndex >= waypointCount ? cycle - absIndex : absIndex;
    }
}