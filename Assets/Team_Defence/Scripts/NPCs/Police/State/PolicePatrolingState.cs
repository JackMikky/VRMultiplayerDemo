public class PolicePatrolingState : IState
{
    private readonly PoliceNPC npc;
    private ScriptableMoveBehavior activeBehavior;
    private MoveContext context;

    public PolicePatrolingState(PoliceNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        activeBehavior = npc.PatrolingBehavior;
        if (activeBehavior == null) return;

        context = activeBehavior.CreateContext(npc);
        activeBehavior.Enter(context);
    }

    public void Update()
    {
        if (context == null) return;

        activeBehavior?.Tick(context);

        if (context != null && context.ReachedWaypoint)
        {
            npc.ChangeToState(npc.StayingState, PoliceState.Staying);
        }
    }

    public void Exit()
    {
        if (context != null)
        {
            activeBehavior?.Exit(context);
        }
        activeBehavior = null;
        context = null;
    }

    public void Dispose()
    {
    }
}