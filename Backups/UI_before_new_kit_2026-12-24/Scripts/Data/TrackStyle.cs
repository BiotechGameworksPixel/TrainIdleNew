using UnityEngine;

namespace TrainIdle.Data
{
    /// <summary>
    /// How a map track looks: one pattern tile repeated along the curve. Every map track that points at this asset
    /// changes as soon as you edit it (or the PNG behind its sprite), in Edit mode too.
    /// The pixel renderer draws the tile at the map's own pixel size, 1 sprite pixel = 1 map pixel:
    /// the sprite's height is the track's width, its width is one repeat along the track.
    /// Assets: Assets/_Project/Data/MapTrackStyles/. Art: Assets/_Project/Art/UI/MapTracks/ (Read/Write is turned on there).
    /// </summary>
    [CreateAssetMenu(menuName = "TrainIdle/Map Track Style", fileName = "TrackStyle")]
    public sealed class TrackStyle : ScriptableObject
    {
        [Tooltip("One tile of the pattern; left→right runs along the track, bottom→top across it.")]
        public Sprite pattern;
        [Tooltip("Multiplies the pattern's colours.")]
        public Color tint = Color.white;
        [Tooltip("Stretch the repeat a little so a whole number of tiles fits between two stations.")]
        public bool fitWholeTiles = true;
        [Tooltip("Optional: extra pixels of solid colour under the pattern on both sides (0 = none), e.g. a ballast edge.")]
        [Min(0)] public int underlayPixels;
        public Color underlayColor = new Color(0.36f, 0.32f, 0.26f, 0.55f);
    }
}
