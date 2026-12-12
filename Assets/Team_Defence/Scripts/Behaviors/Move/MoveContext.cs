public class MoveContext
{
    public NPCBase NPC { get; }
    public float NextPathUpdateTime { get; set; }
    public bool ReachedWaypoint { get; set; }

    public MoveContext(NPCBase npc)
    {
        NPC = npc;
    }
}

