using System;
using UnityEngine;

/// <summary>
/// Single entry point for "an NPC was hit by a taser". Decides arrest vs. penalty.
/// Currently local (host = server). For netcode, convert to NetworkBehaviour and make
/// ReportTaserHit a ServerRpc that calls ResolveHit on the server only.
///
/// ===== Taser developer =====
/// - When the taser hits an NPC, call ONLY:
///       NPCJudgmentManager.Instance.ReportTaserHit(npc, attackerClientId);
///   (get npc via collider.GetComponentInParent&lt;NPCBase&gt;(); attackerClientId = the shooter's
///   NetworkManager.LocalClientId, or 0 in single player.)
/// - Do NOT decide whether the NPC is a criminal, change NPC state, or touch score in the taser.
///   This manager does all of that.
/// - Call it once per hit; duplicates on an already arrested/dead NPC are ignored.
///
/// ===== Score developer =====
/// - Do NOT modify NPC or taser code. Subscribe to the events below (e.g. in OnEnable,
///   unsubscribe in OnDisable) and call your score API from the handlers:
///       SuspectArrested -> add score to the player with attackerClientId
///       InnocentHit     -> deduct score from the player with attackerClientId
///   The NPC argument can be used to read NpcType or position if the score rules need it.
/// - Win/end-of-game logic should subscribe to VictoryConditionMet.
/// - Events are raised on the server/host only; sync the resulting score to clients yourself.
/// </summary>
public class NPCJudgmentManager : MonoBehaviour
{
    public static NPCJudgmentManager Instance { get; private set; }

    /// <summary>Criminal arrested. Hook score "add" API here.</summary>
    public event Action<NPCBase, ulong> SuspectArrested;

    /// <summary>Non-criminal hit. Hook score "penalty" API here.</summary>
    public event Action<NPCBase, ulong> InnocentHit;

    /// <summary>Raised after a criminal is arrested; hook win condition here.</summary>
    public event Action<NPCBase, ulong> VictoryConditionMet;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Called by the taser when it hits an NPC.</summary>
    public void ReportTaserHit(NPCBase npc, ulong attackerClientId)
    {
        // Netcode: client -> ServerRpc; only the server continues below.
        ResolveHit(npc, attackerClientId);
    }

    private void ResolveHit(NPCBase npc, ulong attackerClientId)
    {
        if (npc == null || npc.IsDead || npc.IsArrested) return;

        if (npc.NpcType == NPCType.Assassin)
        {
            npc.OnArrested();
            SuspectArrested?.Invoke(npc, attackerClientId);
            // NOTE (Test Only): Triggering victory immediately upon arresting a suspect is for testing; in final gameplay, results are settled after the countdown ends.
            VictoryConditionMet?.Invoke(npc, attackerClientId);
        }
        else
        {
            InnocentHit?.Invoke(npc, attackerClientId);
        }
    }
}