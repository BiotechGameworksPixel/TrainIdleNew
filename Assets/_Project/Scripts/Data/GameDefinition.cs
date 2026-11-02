using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Base class for every authored game definition (locomotives, wagons, regions, ...).
    /// The <see cref="Id"/> is the stable key used by save files: never change it after release.
    /// </summary>
    public abstract class GameDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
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
