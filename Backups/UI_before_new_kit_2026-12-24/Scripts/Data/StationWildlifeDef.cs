using System.Collections.Generic;
using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// Birds that sit on the station building and fly off when the train rolls in (it's loud), then drift back while
    /// the train waits, and scatter again when it leaves. Which animals, how many, where they sit (perches) and how
    /// skittish they are. A station can use its own perches / settings (StationDef ▸ Wildlife).
    /// Edit in TrainIdle ▸ Art ▸ Wildlife Editor (click on the building to place perches, preview an arrival).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Wildlife/Station Wildlife", fileName = "StationWildlife")]
    public sealed class StationWildlifeDef : ScriptableObject
    {
        [Header("Who")]
        public List<CritterDef> species = new List<CritterDef>();
        [Tooltip("Chance of each species (same order). Missing = 1.")]
        public List<float> weights = new List<float>();
        [Tooltip("Mix species in one group (off = every bird at a visit is the same kind).")]
        public bool mixSpecies;

        [Header("How many")]
        [Tooltip("Chance that there are birds at all when the train comes to a station.")]
        [Range(0f, 1f)] public float presence = 0.85f;
        [Tooltip("Birds per visit (random between the two; never more than there are perches).")]
        [Min(0)] public int birdsMin = 1;
        [Min(0)] public int birdsMax = 4;

        [Header("Where (default building)")]
        [Tooltip("Perch spots on the building, 0..1 across its width and height (0,0 = bottom-left). Used by stations without their own perches.")]
        public List<Vector2> perches = new List<Vector2>(DefaultPerches);

        [Header("Skittishness")]
        [Tooltip("A bird flies off when the front of the train is this close (strip pixels). Each bird reacts on its own, so the near ones go first.")]
        [Min(0f)] public float startleDistance = 260f;
        [Tooltip("± random change of that distance per bird.")]
        [Min(0f)] public float startleJitter = 50f;
        [Tooltip("They fly off again when the train leaves.")]
        public bool fleeOnDeparture = true;

        [Header("Coming back while the train waits")]
        [Tooltip("Chance that birds come back to land during a stop.")]
        [Range(0f, 1f)] public float returnChance = 0.6f;
        [Tooltip("Seconds after the train has stopped before the first one lands (random).")]
        [Min(0f)] public float returnDelayMin = 5f;
        [Min(0f)] public float returnDelayMax = 14f;
        [Tooltip("Most birds that come back during one stop.")]
        [Min(0)] public int returnMax = 3;
        [Tooltip("Seconds between birds landing one after another.")]
        [Min(0f)] public float returnSpacing = 1.2f;

        [Header("Flight area")]
        [Tooltip("A fleeing bird is gone once it's this far above the building's bottom (pixels): a little above the strip.")]
        [Min(50f)] public float goneHeight = 240f;

        /// <summary>Roof spots of the default depot (Spr_Station_Depot): the two lower eaves and the raised ridge.</summary>
        public static readonly Vector2[] DefaultPerches =
        {
            new Vector2(0.09f, 0.82f), new Vector2(0.15f, 0.82f), new Vector2(0.28f, 0.965f), new Vector2(0.42f, 0.965f),
            new Vector2(0.58f, 0.965f), new Vector2(0.72f, 0.965f), new Vector2(0.87f, 0.82f),
        };

        public float Weight(int i) => weights == null || i >= weights.Count ? 1f : Mathf.Max(0f, weights[i]);
    }
}
