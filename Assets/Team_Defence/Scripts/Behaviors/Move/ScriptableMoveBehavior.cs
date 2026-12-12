public abstract class ScriptableMoveBehavior : ScriptableBehaviorBase
{
    public virtual MoveContext CreateContext(NPCBase npc) => new MoveContext(npc);

    public virtual void Enter(MoveContext context)
    {
        if (context != null) Enter(context.NPC);
    }

    public virtual void Tick(MoveContext context)
    {
        if (context != null) UpdateBehavior(context.NPC);
    }

    public virtual void Exit(MoveContext context)
    {
        if (context != null) Exit(context.NPC);
    }
}