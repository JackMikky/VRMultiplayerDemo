using UnityEngine;

[CreateAssetMenu(fileName = "NewPatrolMove", menuName = BehaviorConstants.MoveBehaviorMenuName + "PatrolMove")]
public class PatrolSequentialBehavior : ScriptableMoveBehavior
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
            Debug.LogWarning($"[PatrolBehavior] {police.name} No patrol waypoints have been configured.");
            return;
        }

        police.currentWaypointIndex %= police.patrolWaypoints.Length;

        Transform currentTarget = police.patrolWaypoints[police.currentWaypointIndex];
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

        Transform completedWaypoint = police.patrolWaypoints[police.currentWaypointIndex];
        police.currentWaypointStayDuration = completedWaypoint.TryGetComponent<PatrolWaypoint>(out var waypointData)
            ? waypointData.stayDuration
            : Random.Range(police.minStayDuration, police.maxStayDuration);

        police.currentWaypointIndex = (police.currentWaypointIndex + 1) % police.patrolWaypoints.Length;
        return true;
    }
}