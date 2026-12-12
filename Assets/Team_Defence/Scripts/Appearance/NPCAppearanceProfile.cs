using System.Collections.Generic;
using UnityEngine;

namespace TeamDefence.Appearance
{
    /// <summary>
    /// Shared NPC appearance configuration asset (e.g. Citizen and Assassin share Profile_Civilian).
    /// </summary>
    [CreateAssetMenu(fileName = "NPCAppearanceProfile", menuName = "Team_Defence/NPC Appearance Profile")]
    public class NPCAppearanceProfile : ScriptableObject
    {
        [Tooltip("List of independent Synty visual pools (e.g. PolygonCity, PolygonGeneric) available to this profile.")]
        [SerializeField] private List<AppearanceVariantPool> pools = new List<AppearanceVariantPool>();

        /// <summary>Visual appearance pools configured on this profile.</summary>
        public List<AppearanceVariantPool> Pools => pools;
    }
}
