using System.Collections.Generic;
using System.Linq;
using TrainIdle.Data;
using TrainIdle.Game.UI;
using UnityEditor;
using UnityEngine;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// Repaint a PNG and the open map shows it at once. The map keeps the pixels of every picture it drew, and Unity
    /// doesn't say that a picture has new ones after an import, so this forgets them and redraws.
    /// </summary>
    public sealed class MapArtWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            HashSet<string> pictures = new HashSet<string>(imported.Where(p => AssetDatabase.GetMainAssetTypeAtPath(p) == typeof(Texture2D)));
            if (pictures.Count == 0) return;
            MapTextureSource.Shared.Clear();
            foreach (MapDef map in MapContent.LoadAll<MapDef>())
                if (map.props.Any(p => p != null && p.sprite != null && pictures.Contains(AssetDatabase.GetAssetPath(p.sprite))) ||
                    map.areas.Any(a => a != null && a.pattern != null && pictures.Contains(AssetDatabase.GetAssetPath(a.pattern))) ||
                    (map.backgroundPattern != null && pictures.Contains(AssetDatabase.GetAssetPath(map.backgroundPattern))))
                    map.MarkChanged(); // the scene's map and the Map Maker redraw on their next update
            if (pictures.Any(p => p.StartsWith(MapTrackTools.Folder)))
                foreach (PixelTrackRenderer tracks in Object.FindObjectsByType<PixelTrackRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    tracks.ForgetPatterns();
            EditorApplication.QueuePlayerLoopUpdate();
        }
    }
}
