using UnityEngine;

namespace TeamDefence.Appearance
{
    /// <summary>
    /// Classifies a tagged visual part so NPCAppearanceRandomizer can manage bodies and attachments
    /// without relying on hardcoded GameObject name prefixes.
    /// </summary>
    public enum AppearancePartKind
    {
        Body = 0,
        Attachment = 1
    }

    /// <summary>
    /// Lightweight marker component attached to each switchable body or attachment mesh node.
    /// Matching uses <see cref="partId"/> instead of GameObject.name, so renaming hierarchy nodes
    /// or adding third-party packs with arbitrary naming stays fully supported.
    /// </summary>
    [DisallowMultipleComponent]
    public class AppearancePartTag : MonoBehaviour
    {
        [Tooltip("Stable logical identifier matched against partName entries in NPCAppearanceProfile. Renaming this GameObject will not break matching.")]
        [SerializeField] private string partId;

        [Tooltip("Whether this node is a mutually exclusive Body mesh or an optional Head/Face Attachment.")]
        [SerializeField] private AppearancePartKind kind = AppearancePartKind.Body;

        [Tooltip("Renderer controlled by this tag. If empty, defaults to the Renderer on this GameObject.")]
        [SerializeField] private Renderer targetRenderer;

        public string PartId => !string.IsNullOrEmpty(partId) ? partId : gameObject.name;
        public AppearancePartKind Kind => kind;
        public Renderer TargetRenderer => targetRenderer != null ? targetRenderer : GetComponent<Renderer>();

        /// <summary>
        /// Assigns the tag metadata (used by editor setup tools and unit tests).
        /// </summary>
        public void Configure(string id, AppearancePartKind partKind, Renderer renderer = null)
        {
            partId = id;
            kind = partKind;
            targetRenderer = renderer != null ? renderer : GetComponent<Renderer>();
        }
    }
}

