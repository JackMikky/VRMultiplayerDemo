using System;
using System.Collections.Generic;
using UnityEngine;

namespace TeamDefence.Appearance
{
    /// <summary>
    /// Gender tag used to filter gender-restricted attachments (such as facial hair or specific hairstyles).
    /// </summary>
    public enum NPCGender
    {
        Any = 0,
        Male = 1,
        Female = 2
    }

    /// <summary>
    /// Mutually exclusive slot categories for head and face attachments.
    /// At most one attachment is enabled per slot in a single roll.
    /// </summary>
    public enum AppearanceAttachmentSlot
    {
        Hair = 0,
        Headwear = 1,
        Facewear = 2,
        FacialHair = 3
    }

    /// <summary>
    /// Whitelist entry for a selectable body mesh (SkinnedMeshRenderer node).
    /// </summary>
    [Serializable]
    public class AppearanceBodyEntry
    {
        /// <summary>Exact child GameObject name of the body inside the Synty visual prefab.</summary>
        [Tooltip("Exact child GameObject name of the body SkinnedMeshRenderer inside the visual prefab.")]
        public string partName;

        /// <summary>Gender of this body model, used to filter subsequent facial hair or hairstyles.</summary>
        [Tooltip("Body gender used to filter gender-restricted attachments such as facial hair.")]
        public NPCGender gender = NPCGender.Any;

        /// <summary>Relative selection weight within this pool.</summary>
        [Tooltip("Relative selection weight within this pool.")]
        [Min(0.01f)] public float weight = 1f;
    }

    /// <summary>
    /// Configuration entry for a selectable attachment (built-in SkinnedMeshRenderer or Head-bone MeshRenderer).
    /// </summary>
    [Serializable]
    public class AppearanceAttachmentEntry
    {
        /// <summary>Exact child GameObject name of the attachment (e.g. SM_Gen_Chr_Attach_Hat_01).</summary>
        [Tooltip("Exact child GameObject name of the attachment (e.g. SM_Gen_Chr_Attach_Hat_01).")]
        public string partName;

        /// <summary>Mutually exclusive attachment slot.</summary>
        [Tooltip("Mutually exclusive attachment slot. At most one item per slot is enabled.")]
        public AppearanceAttachmentSlot slot = AppearanceAttachmentSlot.Hair;

        /// <summary>Allowed body gender for this attachment. Female bodies never equip Male-only items.</summary>
        [Tooltip("Allowed body gender for this attachment. Female bodies never equip Male-only items.")]
        public NPCGender allowedGender = NPCGender.Any;

        /// <summary>When true, skips the Hair slot if this headwear (hat/hood/beanie) is selected to prevent clipping.</summary>
        [Tooltip("If enabled, skips the Hair slot when this headwear is selected to prevent clipping.")]
        public bool hidesHair;

        /// <summary>Relative selection weight among compatible attachments in the same slot.</summary>
        [Tooltip("Relative selection weight among compatible attachments in the same slot.")]
        [Min(0.01f)] public float weight = 1f;
    }

    /// <summary>
    /// Appearance pool configuration for an independent Synty asset pack (e.g. PolygonCity or PolygonGeneric).
    /// Because bone names and texture UVs are not compatible across packs, bodies and materials are paired per pool.
    /// </summary>
    [Serializable]
    public class AppearanceVariantPool
    {
        /// <summary>Pool identifier matching VisualGroupBinding.poolName on NPCAppearanceRandomizer.</summary>
        [Tooltip("Identifier matching VisualGroupBinding.poolName on NPCAppearanceRandomizer.")]
        public string poolName = "Default";

        /// <summary>Relative weight when choosing between multiple visual packs mounted on an NPC.</summary>
        [Tooltip("Relative weight when choosing between multiple visual packs (e.g. PolygonCity vs PolygonGeneric).")]
        [Min(0.01f)] public float poolWeight = 1f;

        /// <summary>Whitelist of allowed body parts; unlisted character meshes are disabled or destroyed.</summary>
        [Tooltip("Whitelist of allowed body parts. Any character mesh not listed here is disabled or destroyed.")]
        public List<AppearanceBodyEntry> bodies = new List<AppearanceBodyEntry>();

        /// <summary>Alt materials belonging to this pack only; leave empty to keep default node materials.</summary>
        [Tooltip("Alt materials belonging to this pack only (UVs are not compatible across packs). Leave empty to keep default material.")]
        public List<Material> materials = new List<Material>();

        /// <summary>Equivalent material count used only by unit tests without Material asset instances.</summary>
        [Tooltip("Fallback material count used only by unit tests when Materials is empty.")]
        [Min(0)] public int materialVariantCount;

        [Header("Attachment Probabilities")]
        [Tooltip("Chance to equip a Hair attachment (skipped if selected Headwear has Hides Hair enabled).")]
        [Range(0f, 1f)] public float hairChance = 0.85f;
        [Tooltip("Chance to equip a Headwear attachment (hat, beanie, hood).")]
        [Range(0f, 1f)] public float headwearChance = 0.35f;
        [Tooltip("Chance to equip a Facewear attachment (sunglasses, headset).")]
        [Range(0f, 1f)] public float facewearChance = 0.25f;
        [Tooltip("Chance to equip a Facial Hair attachment (applied to Male/Any bodies only).")]
        [Range(0f, 1f)] public float facialHairChance = 0.35f;

        /// <summary>List of headwear, hairstyles, facewear, and facial hair available in this pool.</summary>
        public List<AppearanceAttachmentEntry> attachments = new List<AppearanceAttachmentEntry>();

        /// <summary>Returns the configured material list count, or falls back to the test-only count field.</summary>
        public int EffectiveMaterialCount => materials != null && materials.Count > 0
            ? materials.Count
            : Mathf.Max(0, materialVariantCount);
    }

    /// <summary>
    /// Pure-data result of a single deterministic appearance selection for runtime application and unit testing.
    /// </summary>
    public sealed class AppearanceSelectionResult
    {
        public int SelectedPoolIndex { get; set; } = -1;
        public string SelectedBodyName { get; set; }
        public NPCGender SelectedGender { get; set; } = NPCGender.Any;
        public int SelectedMaterialIndex { get; set; } = -1;
        public List<string> EnabledAttachmentNames { get; } = new List<string>();
    }
}
