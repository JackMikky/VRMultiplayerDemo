public abstract class ScriptableNavLinkBehavior : ScriptableBehaviorBase
{
    public virtual NavLinkContext CreateContext(NPCBase npc) => new NavLinkContext(npc);

    public virtual void Enter(NavLinkContext context)
    {
        if (context != null) Enter(context.NPC);
    }

    public virtual void Tick(NavLinkContext context)
    {
        if (context != null) UpdateBehavior(context.NPC);
    }

    public virtual void Exit(NavLinkContext context)
    {
        if (context != null) Exit(context.NPC);
    }
}