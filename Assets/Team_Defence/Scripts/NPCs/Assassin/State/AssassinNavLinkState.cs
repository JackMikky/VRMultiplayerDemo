public class AssassinNavLinkState : IState
{
    private readonly AssassinNPC npc;
    private ScriptableNavLinkBehavior activeBehavior;
    private NavLinkContext context;

    public AssassinNavLinkState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        activeBehavior = npc.NavLinkingBehavior;
        if (activeBehavior == null)
        {
            npc.TargetDistanceCheckAndTransition();
            return;
        }

        context = activeBehavior.CreateContext(npc);
        activeBehavior.Enter(context);
    }

    public void Update()
    {
        if (context == null) return;

        activeBehavior?.Tick(context);

        if (context != null && context.IsCompleted)
        {
            npc.TargetDistanceCheckAndTransition();
        }
    }

    public void Exit()
    {
        if (context == null) return;

        activeBehavior?.Exit(context);
        activeBehavior = null;
        context = null;
    }

    public void Dispose()
    {
    }
}