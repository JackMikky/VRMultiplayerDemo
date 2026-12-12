using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[CreateAssetMenu(fileName = "NewAssassinJumpNavLink", menuName = BehaviorConstants.NavLinkBehaviorMenuName + "AssassinJumpNavLink")]
public class AssassinJumpNavLinkBehavior : ScriptableNavLinkBehavior
{
    [Header("Jump Settings")]
    [SerializeField] private float jumpDuration = 0.8f;

    [SerializeField] private float jumpHeight = 1.2f;

    public override void Enter(NavLinkContext context)
    {
        if (context == null || context.NPC == null) return;

        NPCBase npc = context.NPC;
        context.IsCompleted = false;

        npc.ResetMovementAnimationFlags();
        if (npc.Anim != null)
        {
            npc.Anim.SetTrigger(AnimationConstants.JumpingNavLinkAnim);
        }

        context.ActiveCoroutine = npc.StartCoroutine(TraverseNavLinkCoroutine(context));
    }

    public override void Tick(NavLinkContext context)
    {
    }

    public override void Exit(NavLinkContext context)
    {
        if (context?.ActiveCoroutine != null && context.NPC != null)
        {
            context.NPC.StopCoroutine(context.ActiveCoroutine);
            context.ActiveCoroutine = null;
        }
    }

    public override void Enter(NPCBase npc)
    {
        if (npc != null)
        {
            Enter(CreateContext(npc));
        }
    }

    public override void UpdateBehavior(NPCBase npc)
    {
    }

    public override void Exit(NPCBase npc)
    {
    }

    private IEnumerator TraverseNavLinkCoroutine(NavLinkContext context)
    {
        NPCBase npc = context.NPC;
        if (npc == null || npc.Agent == null)
        {
            context.ActiveCoroutine = null;
            context.IsCompleted = true;
            yield break;
        }

        OffMeshLinkData data = npc.Agent.currentOffMeshLinkData;
        Vector3 startPos = npc.transform.position;
        Vector3 endPos = data.endPos;

        Vector3 lookTarget = new Vector3(endPos.x, npc.transform.position.y, endPos.z);
        npc.transform.LookAt(lookTarget);

        float duration = Mathf.Max(0.01f, jumpDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (npc == null) yield break;

            elapsed += Time.deltaTime;
            float normalizedTime = Mathf.Clamp01(elapsed / duration);

            Vector3 currentPos = Vector3.Lerp(startPos, endPos, normalizedTime);
            currentPos.y += Mathf.Sin(normalizedTime * Mathf.PI) * jumpHeight;

            npc.transform.position = currentPos;
            yield return null;
        }

        if (npc != null)
        {
            npc.transform.position = endPos;
            if (npc.Agent != null && npc.Agent.enabled && npc.Agent.isOnNavMesh)
            {
                npc.Agent.CompleteOffMeshLink();
            }
        }

        context.ActiveCoroutine = null;
        context.IsCompleted = true;
    }
}