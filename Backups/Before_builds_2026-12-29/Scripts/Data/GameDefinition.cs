using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Base class for every authored game definition (locomotives, wagons, regions, ...).
    /// The <see cref="Id"/> is the stable key used by save files: never change it after release.
    /// </summary>
    public abstract class GameDefinition : ScriptableObject
    {
        [Header("Identity & UI Icon")]
        [Tooltip("Stable unique ID saved in player save files. Avoid changing after release.")]
        [SerializeField] private string id;
        [Tooltip("Player-facing name shown in UI, signs, and maps.")]
        [SerializeField] private string displayName;
        [Tooltip("Player-facing description or tooltip summary.")]
        [SerializeField, TextArea] private string description;
        [Tooltip("Small UI icon sprite (shop buttons, inventory, tooltips).")]
        [SerializeField] private Sprite icon;

        public string Id => id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public Sprite Icon => icon;

#if UNITY_EDITOR
        protected virtual void OnValidate()
        {
            // Auto-fill once; afterwards the id stays fixed even if the asset is renamed.
            if (string.IsNullOrWhiteSpace(id))
                id = name.Trim().ToLowerInvariant().Replace(' ', '_');
        }
#endif
    }
}
