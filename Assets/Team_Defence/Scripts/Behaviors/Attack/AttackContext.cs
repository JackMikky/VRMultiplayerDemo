using System;

/// <summary>
/// Per-instance runtime state for attack behaviors.
/// NOTE (Extensibility): When additional behaviors require runtime context, extract a shared
/// BehaviorContext base class (holding NPC and timeProvider/CurrentTime) alongside a generic
/// ScriptableBehaviorBase&lt;TContext&gt;, and migrate AttackContext, MoveContext, and NavLinkContext to inherit from it.
/// </summary>
public class AttackContext
{
    private readonly Func<float> timeProvider;

    public NPCBase NPC { get; }
    public int ShotsFired { get; set; }
    public float NextShotTime { get; set; }
    public bool MeleeStrikePending { get; set; }
    public float MeleeHitTime { get; set; }
    public bool IsFinished { get; set; }
    public float CurrentTime => timeProvider != null ? timeProvider() : UnityEngine.Time.time;

    public AttackContext(NPCBase npc, Func<float> timeProvider = null)
    {
        NPC = npc;
        this.timeProvider = timeProvider;
    }
}