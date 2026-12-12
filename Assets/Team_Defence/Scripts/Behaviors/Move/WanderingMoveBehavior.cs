using UnityEngine;
using UnityEngine.AI;

[CreateAssetMenu(fileName = "NewWanderingMove", menuName = BehaviorConstants.MoveBehaviorMenuName + "WanderingMove")]
public class WanderingMoveBehavior : ScriptableMoveBehavior
{
    [SerializeField] private float wanderRadius = 5f;

    public override void Enter(NPCBase npc)
    {
        if (npc.Agent == null) return;
        if (npc.Anim == null) return;
        npc.SetNavigationMode(true);

        // defaultAnimationTrigger may be empty or a parameter name; fall back to IsWalking when unset
        if (string.IsNullOrEmpty(this.defaultAnimationTrigger) || this.defaultAnimationTrigger == AnimationConstants.IsWalkingString)
            npc.Anim.SetBool(AnimationConstants.IsWalking, true);
        else
            npc.Anim.SetBool(this.defaultAnimationTrigger, true);

        Vector3 randomDirection = Random.insideUnitSphere * wanderRadius;
        randomDirection += npc.transform.position;
        if (NavMesh.SamplePosition(randomDirection, out NavMeshHit hit, wanderRadius, npc.Agent.areaMask)
            && npc.Agent.enabled
            && npc.Agent.isOnNavMesh)
        {
            npc.Agent.SetDestination(hit.position);
        }
    }

    public override void Exit(NPCBase npc)
    {
    }

    public override void UpdateBehavior(NPCBase npc)
    {
    }
}