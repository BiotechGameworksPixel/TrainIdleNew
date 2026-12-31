using TrainIdle.Data;

namespace TrainIdle.Game.UI
{
    /// <summary>Copies a TrackDef's Map Maker shape (curve mode, tension, bend, handles, style) onto its map curve.</summary>
    public static class MapTrackShape
    {
        public static void Apply(TrackDef track, CurvedTrackGraphic curve)
        {
            if (track == null || curve == null || !track.UseMapShape) return;
            curve.Mode = (CurvedTrackGraphic.CurveMode)(int)track.CurveMode;
            curve.Tension = track.CurveTension;
            curve.Bend = track.CurveBend;
            curve.HandleA = track.HandleA;
            curve.HandleB = track.HandleB;
            if (track.MapStyle != null) curve.Style = track.MapStyle;
        }
    }
}
