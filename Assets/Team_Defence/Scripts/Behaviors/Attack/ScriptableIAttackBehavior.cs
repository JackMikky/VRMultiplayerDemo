public abstract class ScriptableAttackBehavior : ScriptableBehaviorBase
{
    public virtual AttackContext CreateContext(NPCBase npc) => new AttackContext(npc);

    public virtual void Enter(AttackContext context)
    {
        if (context != null) Enter(context.NPC);
    }

    public virtual void Tick(AttackContext context)
    {
        if (context != null) UpdateBehavior(context.NPC);
    }

    public virtual void Exit(AttackContext context)
    {
        if (context != null) Exit(context.NPC);
    }
}