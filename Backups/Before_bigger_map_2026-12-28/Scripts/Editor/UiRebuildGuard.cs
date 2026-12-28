using UnityEditor;

namespace TrainIdle.EditorTools
{
    /// <summary>
    /// The UI and train prefabs are yours to edit by hand. The old generators can still rebuild them from code, but
    /// that throws your edits away, so every rebuild asks first. (Use TrainIdle ▸ Scene ▸ Sync Scene With Game for
    /// the safe, add-only fixes.)
    /// </summary>
    public static class UiRebuildGuard
    {
        public static bool Confirm(string what)
        {
            if (UnityEngine.Application.isBatchMode) return true;
            return EditorUtility.DisplayDialog(what,
                "This rebuilds the widget / train prefabs and the HUD in the scene from code.\n\n" +
                "Anything you changed by hand in those prefabs or objects (positions, sprites, texts, colours, added objects) " +
                "will be replaced.\n\nFor safe, add-only fixes use TrainIdle ▸ Scene ▸ Sync Scene With Game instead.",
                "Rebuild anyway", "Cancel");
        }
    }
}
