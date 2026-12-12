public class AssassinAttackState : IState
{
    private readonly AssassinNPC npc;
    private ScriptableAttackBehavior activeBehavior;
    private AttackContext context;

    public AssassinAttackState(AssassinNPC npc)
    {
        this.npc = npc;
    }

    public void Enter()
    {
        activeBehavior = npc.AttackBehavior;
        if (activeBehavior == null) return;

        context = activeBehavior.CreateContext(npc);
        activeBehavior.Enter(context);
    }

    public void Update()
    {
        if (context == null) return;
        activeBehavior?.Tick(context);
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