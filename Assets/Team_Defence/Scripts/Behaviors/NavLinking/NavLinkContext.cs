using UnityEngine;

public sealed class NavLinkContext
{
    public NPCBase NPC { get; }
    public Coroutine ActiveCoroutine { get; set; }
    public bool IsCompleted { get; set; }

    public NavLinkContext(NPCBase npc)
    {
        NPC = npc;
    }
}

