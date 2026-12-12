using System;
using System.Collections.Generic;
using UnityEngine;

namespace TeamDefence.Appearance
{
    /// <summary>
    /// Runtime NPC appearance randomizer.
    /// Runs at DefaultExecutionOrder(-100) so it executes before NPCBase.Awake() (caches active Animator)
    /// and XRHoverOutlineProxy.Awake() (collects child Renderers), preventing references to discarded rigs or hidden meshes.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public class NPCAppearanceRandomizer : MonoBehaviour
    {
        /// <summary>
        /// Binds a logical pool name from the profile to a concrete visual rig root and its Animator.
        /// </summary>
        [Serializable]
        public class VisualGroupBinding
        {
            [Tooltip("Must match a poolName entry in the assigned NPCAppearanceProfile.")]
            public string poolName;
            [Tooltip("Root GameObject of this Synty visual rig (e.g. Visual_City or Visual_Generic).")]
            public GameObject visualRoot;
            [Tooltip("Animator for this rig. Used to locate the Humanoid RightHand bone for hold-point sync.")]
            public Animator animator;
        }

        [Header("Profile & Seed")]
        [Tooltip("Shared appearance configuration asset defining allowed bodies, materials, and attachments.")]
        [SerializeField] private NPCAppearanceProfile profile;
        [Tooltip("If enabled, automatically applies a randomized appearance during Awake() before NPCBase and XRHoverOutlineProxy run.")]
        [SerializeField] private bool randomizeOnAwake = true;
        [Tooltip("If enabled, generates a fresh seed on Awake(). Disable to reproduce the fixed Appearance Seed below.")]
        [SerializeField] private bool useRandomSeedOnAwake = true;
        [Tooltip("Deterministic seed driving all appearance choices. Same seed always produces the exact same look (used for future NGO sync).")]
        [SerializeField] private int appearanceSeed;

        [Header("Visual Groups")]
        [Tooltip("Available visual rig bindings (each pack keeps its own skeleton and Avatar).")]
        [SerializeField] private List<VisualGroupBinding> visualGroups = new List<VisualGroupBinding>();
        [Tooltip("At runtime, detaches and destroys unselected visual roots and disabled leaf meshes to save memory and prevent OutlineRenderPass from drawing hidden meshes.")]
        [SerializeField] private bool destroyUnusedVisualRootsAtRuntime = true;

        [Header("Hold Point Sync")]
        [Tooltip("Optional weaponHoldPoint or itemHoldPoint Transform reparented to the active rig's RightHand bone.")]
        [SerializeField] private Transform holdPointTransform;
        [Tooltip("Local position relative to the RightHand bone restored after reparenting.")]
        [SerializeField] private Vector3 holdPointLocalPosition;
        [Tooltip("Local Euler rotation relative to the RightHand bone restored after reparenting.")]
        [SerializeField] private Vector3 holdPointLocalEulerAngles;
        [Tooltip("Local scale relative to the RightHand bone restored after reparenting.")]
        [SerializeField] private Vector3 holdPointLocalScale = Vector3.one;

        public NPCAppearanceProfile Profile => profile;
        public int AppearanceSeed => appearanceSeed;
        public AppearanceSelectionResult LastResult { get; private set; }

        private bool hasAppliedRuntimeCleanup;

        private void Awake()
        {
            if (!randomizeOnAwake || profile == null)
            {
                return;
            }

            if (useRandomSeedOnAwake)
            {
                appearanceSeed = GenerateRandomSeed();
            }

            ApplyAppearance(appearanceSeed);
        }

        /// <summary>
        /// Assigns the profile, visual group bindings, and baseline hold-point transform (used by editor setup tools).
        /// </summary>
        public void Configure(
            NPCAppearanceProfile targetProfile,
            List<VisualGroupBinding> bindings,
            Transform holdPoint = null,
            bool preserveHoldTransform = true)
        {
            profile = targetProfile;
            visualGroups = bindings ?? new List<VisualGroupBinding>();
            holdPointTransform = holdPoint;

            if (preserveHoldTransform && holdPointTransform != null)
            {
                holdPointLocalPosition = holdPointTransform.localPosition;
                holdPointLocalEulerAngles = holdPointTransform.localEulerAngles;
                holdPointLocalScale = holdPointTransform.localScale;
            }
        }

        /// <summary>
        /// Applies a complete appearance (visual rig, body, material, attachments, and hold point) for the given seed.
        /// </summary>
        public AppearanceSelectionResult ApplyAppearance(int seed)
        {
            appearanceSeed = seed;
            if (profile == null || profile.Pools == null || profile.Pools.Count == 0 || visualGroups == null || visualGroups.Count == 0)
            {
                return null;
            }

            List<AppearanceVariantPool> activePools = CollectAvailablePools(out List<VisualGroupBinding> matchedBindings);
            if (activePools.Count == 0)
            {
                return null;
            }

            AppearanceSelectionResult result = NPCAppearanceSelector.SelectAppearance(activePools, seed);
            LastResult = result;
            if (result.SelectedPoolIndex < 0 || result.SelectedPoolIndex >= activePools.Count)
            {
                return result;
            }

            AppearanceVariantPool chosenPool = activePools[result.SelectedPoolIndex];
            VisualGroupBinding chosenBinding = matchedBindings[result.SelectedPoolIndex];

            ApplyGroupVisibility(chosenBinding);
            ApplyPartsAndMaterials(chosenBinding.visualRoot, chosenPool, result, Application.isPlaying && destroyUnusedVisualRootsAtRuntime);
            SyncHoldPoint(chosenBinding);

            return result;
        }

        [ContextMenu("Randomize Preview")]
        private void RandomizePreviewInEditor()
        {
            int previewSeed = GenerateRandomSeed();
            ApplyAppearance(previewSeed);
        }

        private List<AppearanceVariantPool> CollectAvailablePools(out List<VisualGroupBinding> matchedBindings)
        {
            var activePools = new List<AppearanceVariantPool>(visualGroups.Count);
            matchedBindings = new List<VisualGroupBinding>(visualGroups.Count);

            for (int i = 0; i < visualGroups.Count; i++)
            {
                VisualGroupBinding binding = visualGroups[i];
                if (binding == null || binding.visualRoot == null)
                {
                    continue;
                }

                AppearanceVariantPool pool = FindPoolByName(binding.poolName);
                if (pool != null)
                {
                    activePools.Add(pool);
                    matchedBindings.Add(binding);
                }
            }

            return activePools;
        }

        private AppearanceVariantPool FindPoolByName(string poolName)
        {
            for (int i = 0; i < profile.Pools.Count; i++)
            {
                AppearanceVariantPool pool = profile.Pools[i];
                if (pool != null && string.Equals(pool.poolName, poolName, StringComparison.Ordinal))
                {
                    return pool;
                }
            }
            return null;
        }

        private void ApplyGroupVisibility(VisualGroupBinding chosenBinding)
        {
            for (int i = 0; i < visualGroups.Count; i++)
            {
                VisualGroupBinding binding = visualGroups[i];
                if (binding == null || binding.visualRoot == null)
                {
                    continue;
                }

                bool isChosen = ReferenceEquals(binding, chosenBinding);
                if (isChosen)
                {
                    binding.visualRoot.SetActive(true);
                }
                else if (Application.isPlaying && destroyUnusedVisualRootsAtRuntime && !hasAppliedRuntimeCleanup)
                {
                    // Destroy is deferred until end of frame; detach first so XRHoverOutlineProxy.Awake
                    // and NPCBase.Awake running in the same frame cannot collect the discarded rig.
                    binding.visualRoot.SetActive(false);
                    binding.visualRoot.transform.SetParent(null, false);
                    Destroy(binding.visualRoot);
                    binding.visualRoot = null;
                }
                else
                {
                    // Keep inactive in EditMode so preview seeds can be re-rolled nondestructively.
                    binding.visualRoot.SetActive(false);
                }
            }

            if (Application.isPlaying && destroyUnusedVisualRootsAtRuntime)
            {
                hasAppliedRuntimeCleanup = true;
            }
        }

        private static void ApplyPartsAndMaterials(
            GameObject visualRoot,
            AppearanceVariantPool pool,
            AppearanceSelectionResult result,
            bool destroyDisabledParts)
        {
            if (visualRoot == null)
            {
                return;
            }

            var managedBodyNames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pool.bodies.Count; i++)
            {
                if (pool.bodies[i] != null && !string.IsNullOrEmpty(pool.bodies[i].partName))
                {
                    managedBodyNames.Add(pool.bodies[i].partName);
                }
            }

            var managedAttachmentNames = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < pool.attachments.Count; i++)
            {
                if (pool.attachments[i] != null && !string.IsNullOrEmpty(pool.attachments[i].partName))
                {
                    managedAttachmentNames.Add(pool.attachments[i].partName);
                }
            }

            var enabledAttachments = new HashSet<string>(result.EnabledAttachmentNames, StringComparer.Ordinal);
            Material selectedMaterial = GetSelectedMaterial(pool, result.SelectedMaterialIndex);

            // Process bodies and built-in skinned attachments (e.g. Hair_01..03, Hood_01).
            SkinnedMeshRenderer[] allSkinned = visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < allSkinned.Length; i++)
            {
                SkinnedMeshRenderer smr = allSkinned[i];
                string nodeName = smr.gameObject.name;

                if (managedAttachmentNames.Contains(nodeName))
                {
                    ApplyNodeState(smr, enabledAttachments.Contains(nodeName), selectedMaterial, destroyDisabledParts);
                    continue;
                }

                // Only enable SelectedBodyName; disable or destroy disallowed/unlisted character meshes.
                if (managedBodyNames.Contains(nodeName) || IsCharacterBodyOrBuiltInAttach(nodeName))
                {
                    bool enable = string.Equals(nodeName, result.SelectedBodyName, StringComparison.Ordinal);
                    ApplyNodeState(smr, enable, selectedMaterial, destroyDisabledParts);
                }
            }

            // Process static mesh attachments parented under the Head bone (hats, sunglasses, beards).
            MeshRenderer[] allMeshes = visualRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < allMeshes.Length; i++)
            {
                MeshRenderer mr = allMeshes[i];
                string nodeName = mr.gameObject.name;
                if (managedAttachmentNames.Contains(nodeName) || IsAttachmentNode(nodeName))
                {
                    ApplyNodeState(mr, enabledAttachments.Contains(nodeName), selectedMaterial, destroyDisabledParts);
                }
            }
        }

        private static void ApplyNodeState(Renderer renderer, bool enable, Material selectedMaterial, bool destroyDisabled)
        {
            GameObject go = renderer.gameObject;
            if (enable)
            {
                go.SetActive(true);
                if (selectedMaterial != null)
                {
                    renderer.sharedMaterial = selectedMaterial;
                }
                return;
            }

            go.SetActive(false);
            // XRHoverOutlineProxy.Awake uses GetComponentsInChildren(true) and OutlineRenderPass draws
            // every Renderer in the list without checking activeInHierarchy. Detach and destroy unused
            // leaf mesh nodes at runtime to prevent hidden-mesh outlines and save skinning overhead.
            if (destroyDisabled && go.transform.childCount == 0)
            {
                go.transform.SetParent(null, false);
                Destroy(go);
            }
        }

        private static bool IsCharacterBodyOrBuiltInAttach(string name)
        {
            return name.StartsWith("SM_Gen_Chr_", StringComparison.Ordinal) ||
                   name.StartsWith("Character_", StringComparison.Ordinal);
        }

        private static bool IsAttachmentNode(string name)
        {
            return name.StartsWith("SM_Gen_Chr_Attach_", StringComparison.Ordinal);
        }

        private static Material GetSelectedMaterial(AppearanceVariantPool pool, int index)
        {
            if (pool.materials == null || pool.materials.Count == 0 || index < 0 || index >= pool.materials.Count)
            {
                return null;
            }

            return pool.materials[index];
        }

        private void SyncHoldPoint(VisualGroupBinding chosenBinding)
        {
            if (holdPointTransform == null || chosenBinding == null || chosenBinding.visualRoot == null)
            {
                return;
            }

            Animator anim = chosenBinding.animator != null
                ? chosenBinding.animator
                : chosenBinding.visualRoot.GetComponentInChildren<Animator>(true);

            // Prefer Humanoid Avatar bone lookup; fall back to name lookup if uninitialized in EditMode.
            Transform rightHand = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            if (rightHand == null)
            {
                rightHand = FindDeepChild(chosenBinding.visualRoot.transform, "Hand_R");
            }

            if (rightHand == null)
            {
                return;
            }

            if (holdPointTransform.parent != rightHand)
            {
                holdPointTransform.SetParent(rightHand, false);
            }

            // PolygonCity and PolygonGeneric share matching Hand_R local coordinates, so restoring the saved offset aligns items/weapons.
            holdPointTransform.localPosition = holdPointLocalPosition;
            holdPointTransform.localEulerAngles = holdPointLocalEulerAngles;
            holdPointTransform.localScale = holdPointLocalScale;
        }

        private static Transform FindDeepChild(Transform parent, string childName)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (string.Equals(child.name, childName, StringComparison.Ordinal))
                {
                    return child;
                }

                Transform found = FindDeepChild(child, childName);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        private static int GenerateRandomSeed()
        {
            int seed = Guid.NewGuid().GetHashCode();
            return seed == 0 ? 1 : seed;
        }
    }
}
